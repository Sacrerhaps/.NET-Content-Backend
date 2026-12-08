using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The message retention promise must match real behaviour, and the panel must
/// expose the settings behind it.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class RetentionTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Admin_exposes_the_retention_setting_and_every_language_tab()
    {
        using var client = CreateClient();
        var login = await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        Assert.Equal(System.Net.HttpStatusCode.Found, login.StatusCode);

        var settings = await client.GetStringAsync("/admin/settings");
        Assert.Contains("name=\"Input.MessageRetentionDays\"", settings, StringComparison.Ordinal);

        var content = await client.GetStringAsync("/admin/content");
        foreach (var language in new[] { "English", "Spanish", "Turkish", "Arabic" })
        {
            Assert.Contains(language, content, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Retention_service_deletes_only_expired_messages()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var oldEmail = $"old-{suffix}@example.test";
        var currentEmail = $"current-{suffix}@example.test";

        await Factory.RunDbAsync(async db =>
        {
            db.FormSubmissions.AddRange(
                new FormSubmission { Email = oldEmail, Message = "expired", CreatedAt = DateTimeOffset.UtcNow.AddDays(-366) },
                new FormSubmission { Email = currentEmail, Message = "current", CreatedAt = DateTimeOffset.UtcNow.AddDays(-364) });
            await db.SaveChangesAsync();
        });

        var retention = Factory.Services.GetServices<IHostedService>()
            .OfType<MessageRetentionService>()
            .Single();
        var deleted = await retention.DeleteExpiredAsync();

        Assert.True(deleted >= 1);
        await Factory.RunDbAsync(async db =>
        {
            Assert.False(await db.FormSubmissions.AnyAsync(message => message.Email == oldEmail));
            Assert.True(await db.FormSubmissions.AnyAsync(message => message.Email == currentEmail));
            await db.FormSubmissions.Where(message => message.Email == currentEmail).ExecuteDeleteAsync();
        });
    }

    [Fact]
    public async Task A_shorter_retention_setting_is_honoured()
    {
        var email = $"short-{Guid.NewGuid():N}@example.test";
        await Factory.SetSettingAsync(SettingKeys.MessageRetentionDays, "30");
        try
        {
            await Factory.RunDbAsync(async db =>
            {
                db.FormSubmissions.Add(new FormSubmission { Email = email, Message = "forty days old", CreatedAt = DateTimeOffset.UtcNow.AddDays(-40) });
                await db.SaveChangesAsync();
            });

            var retention = Factory.Services.GetServices<IHostedService>().OfType<MessageRetentionService>().Single();
            await retention.DeleteExpiredAsync();

            await Factory.RunDbAsync(async db => Assert.False(await db.FormSubmissions.AnyAsync(m => m.Email == email)));
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.MessageRetentionDays, "365");
        }
    }

    [Fact]
    public async Task A_saved_slot_text_is_rendered_from_its_backend_row()
    {
        const string marker = "HERO SLOT TEST";

        await Factory.RunDbAsync(async db =>
        {
            var existing = await db.SectionContents.SingleOrDefaultAsync(row =>
                row.PageKey == "home" && row.SlotKey == "hero.title" && row.Culture == "en");
            if (existing is null)
            {
                db.SectionContents.Add(new SectionContent
                {
                    PageKey = "home",
                    SlotKey = "hero.title",
                    Culture = "en",
                    Value = marker,
                });
            }
            else
            {
                existing.Value = marker;
            }

            await db.SaveChangesAsync();
        });

        try
        {
            using var client = CreateClient();
            var html = await client.GetStringAsync("/");
            Assert.Contains(marker, html, StringComparison.Ordinal);
        }
        finally
        {
            await Factory.RunDbAsync(db => db.SectionContents
                .Where(row => row.PageKey == "home" && row.SlotKey == "hero.title" && row.Culture == "en")
                .ExecuteDeleteAsync());
        }
    }
}
