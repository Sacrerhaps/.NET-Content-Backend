using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>Startup seeding across restarts: the sample content is written once, on a fresh
/// database, and never comes back after the editor deletes it; a database restored from a
/// backup is marked and left alone; and the configured admin is created only while no admin
/// exists, so changing the login e-mail does not spawn a second admin.
///
/// These cases empty tables and rename the admin, which the rest of the suite must never
/// see, so each one runs on its own database. A "restart" is a new app booted on the same
/// database: Program prepares the schema and runs the seeder again.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class SeederTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private const int SampleProducts = 4;
    private const int SamplePages = 2;
    private const int SampleSettings = 6;

    private static ContentBackendAppFactory Boot(TestDatabase database)
    {
        var factory = new ContentBackendAppFactory(database);
        _ = factory.Services; // build and start the host: schema and seeding run here
        return factory;
    }

    private static async Task<(int Products, int Pages, int Settings, string? Marker)> CountAsync(ContentBackendAppFactory factory)
    {
        (int, int, int, string?) result = default;
        await factory.RunDbAsync(async db =>
        {
            var marker = await db.SiteSettings.AsNoTracking()
                .Where(s => s.Key == DbSeeder.SampleContentMarker)
                .Select(s => s.Value)
                .FirstOrDefaultAsync();
            result = (await db.Products.CountAsync(), await db.ContentPages.CountAsync(),
                await db.SiteSettings.CountAsync(s => s.Key != DbSeeder.SampleContentMarker), marker);
        });
        return result;
    }

    private static async Task<IList<ApplicationUser>> AdminsAsync(ContentBackendAppFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await users.GetUsersInRoleAsync(Roles.Admin);
    }

    [Fact]
    public async Task Fresh_database_gets_the_samples_once()
    {
        using var database = Fixture.Database.CreateAnother();

        string? firstMarker;
        using (var first = Boot(database))
        {
            var (products, pages, settings, marker) = await CountAsync(first);
            Assert.Equal(SampleProducts, products);
            Assert.Equal(SamplePages, pages);
            Assert.Equal(SampleSettings, settings);
            Assert.False(string.IsNullOrEmpty(marker));
            firstMarker = marker;

            var admin = Assert.Single(await AdminsAsync(first));
            Assert.Equal(ContentBackendAppFactory.AdminEmail, admin.Email);

            // The sample translations arrive with the content.
            await first.RunDbAsync(async db =>
                Assert.True(await db.Translations.CountAsync(t => t.Culture == "es") >= 2));
        }

        using var second = Boot(database);
        var after = await CountAsync(second);
        Assert.Equal((SampleProducts, SamplePages, SampleSettings, firstMarker), after);
        Assert.Single(await AdminsAsync(second));
    }

    [Fact]
    public async Task Deleted_samples_stay_deleted_after_a_restart()
    {
        using var database = Fixture.Database.CreateAnother();
        using (var first = Boot(database))
        {
            await first.RunDbAsync(async db =>
            {
                await db.Products.ExecuteDeleteAsync();
                await db.ContentPages.ExecuteDeleteAsync();
            });
        }

        using var second = Boot(database);
        var (products, pages, settings, marker) = await CountAsync(second);
        Assert.Equal(0, products);
        Assert.Equal(0, pages);
        Assert.Equal(SampleSettings, settings);
        Assert.NotNull(marker);
    }

    // A backup taken before the marker existed: content, no marker. Whichever table still
    // holds rows, the database is an existing install and gets the marker and nothing else.
    // A rule that refilled every empty table on its own would bring deleted samples back.
    [Theory]
    [InlineData("products")]
    [InlineData("pages")]
    [InlineData("settings")]
    public async Task Content_without_the_marker_is_marked_and_nothing_is_added(string kept)
    {
        using var database = Fixture.Database.CreateAnother();
        using (var first = Boot(database))
        {
            await first.RunDbAsync(async db =>
            {
                await db.SiteSettings.Where(s => s.Key == DbSeeder.SampleContentMarker).ExecuteDeleteAsync();

                if (kept != "products")
                {
                    await db.Products.ExecuteDeleteAsync();
                }

                if (kept != "pages")
                {
                    await db.ContentPages.ExecuteDeleteAsync();
                }

                if (kept != "settings")
                {
                    await db.SiteSettings.ExecuteDeleteAsync();
                }
            });
        }

        using var second = Boot(database);
        var (products, pages, settings, marker) = await CountAsync(second);
        Assert.Equal(kept == "products" ? SampleProducts : 0, products);
        Assert.Equal(kept == "pages" ? SamplePages : 0, pages);
        Assert.Equal(kept == "settings" ? SampleSettings : 0, settings);
        Assert.False(string.IsNullOrEmpty(marker));
    }

    [Fact]
    public async Task Restored_backup_shape_keeps_its_content_and_gains_the_marker()
    {
        // Every table filled and no marker, as in a restored backup: a product the editor
        // renamed must not be joined by a fresh copy of the samples.
        using var database = Fixture.Database.CreateAnother();
        using (var first = Boot(database))
        {
            await first.RunDbAsync(async db =>
            {
                await db.SiteSettings.Where(s => s.Key == DbSeeder.SampleContentMarker).ExecuteDeleteAsync();
                await db.Products.Where(p => p.Slug != "stoneware-mug").ExecuteDeleteAsync();
                await db.Products.ExecuteUpdateAsync(p => p.SetProperty(x => x.Slug, "mug-renamed"));
            });
        }

        using var second = Boot(database);
        var (products, pages, settings, marker) = await CountAsync(second);
        Assert.Equal(1, products);
        Assert.Equal(SamplePages, pages);
        Assert.Equal(SampleSettings, settings);
        Assert.False(string.IsNullOrEmpty(marker));
        await second.RunDbAsync(async db =>
            Assert.Equal("mug-renamed", await db.Products.Select(p => p.Slug).SingleAsync()));
    }

    [Fact]
    public async Task Admin_who_changed_the_login_email_is_not_duplicated_on_restart()
    {
        using var database = Fixture.Database.CreateAnother();
        var renamed = $"owner-{Guid.NewGuid():N}@example.test";
        using (var first = Boot(database))
        {
            // The same two calls the Account screen makes when the admin changes the login e-mail.
            await using var scope = first.Services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var admin = await users.FindByEmailAsync(ContentBackendAppFactory.AdminEmail);
            Assert.NotNull(admin);
            Assert.True((await users.SetEmailAsync(admin!, renamed)).Succeeded);
            Assert.True((await users.SetUserNameAsync(admin!, renamed)).Succeeded);
        }

        // Admin:Email still names the old address; the seeder must not create it again.
        using var second = Boot(database);
        var admins = await AdminsAsync(second);
        var only = Assert.Single(admins);
        Assert.Equal(renamed, only.Email);

        await using var check = second.Services.CreateAsyncScope();
        var userManager = check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Null(await userManager.FindByEmailAsync(ContentBackendAppFactory.AdminEmail));
        Assert.Equal(1, await userManager.Users.CountAsync());
    }
}
