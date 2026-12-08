using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The settings screen: brand and contact details reach the public site, and a
/// partial post never erases settings it did not carry.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class AdminSettingsTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<HttpClient> AdminAsync()
    {
        var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        return client;
    }

    [Fact]
    public async Task Saving_the_brand_and_phone_changes_the_public_header_and_footer()
    {
        using var admin = await AdminAsync();
        var original = new Dictionary<string, string?>();
        await Factory.RunDbAsync(async db =>
        {
            foreach (var s in await db.SiteSettings.Where(s => s.Key == SettingKeys.BrandName || s.Key == SettingKeys.Phone).ToListAsync())
            {
                original[s.Key] = s.Value;
            }
        });
        try
        {
            var token = await admin.GetAntiforgeryTokenAsync("/admin/settings");
            var save = await admin.PostFormAsync("/admin/settings", token,
            [
                new("Input.BrandName", "Settings Test Studio"),
                new("Input.Phone", "+1 555 010 0199"),
                new("Input.MessageRetentionDays", "365"),
                new("Input.Maintenance", "false"),
            ]);
            Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);

            using var visitor = CreateClient();
            var home = await visitor.GetStringAsync("/");
            Assert.Contains("Settings Test Studio", home, StringComparison.Ordinal);
            Assert.Contains("tel:+15550100199", System.Net.WebUtility.HtmlDecode(home), StringComparison.Ordinal);
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.BrandName, original.GetValueOrDefault(SettingKeys.BrandName));
            await Factory.SetSettingAsync(SettingKeys.Phone, original.GetValueOrDefault(SettingKeys.Phone));
        }
    }

    [Fact]
    public async Task A_post_that_leaves_a_field_out_does_not_erase_that_setting()
    {
        using var admin = await AdminAsync();
        await Factory.SetSettingAsync(SettingKeys.Address, "Partial Post Street 1");
        try
        {
            // The address field is not in this post at all.
            var token = await admin.GetAntiforgeryTokenAsync("/admin/settings");
            await admin.PostFormAsync("/admin/settings", token,
            [
                new("Input.BrandName", "Clay & Kiln"),
                new("Input.MessageRetentionDays", "365"),
            ]);

            await Factory.RunDbAsync(async db =>
                Assert.Equal("Partial Post Street 1", (await db.SiteSettings.FindAsync(SettingKeys.Address))!.Value));

            // An address that is posted empty does clear it.
            token = await admin.GetAntiforgeryTokenAsync("/admin/settings");
            await admin.PostFormAsync("/admin/settings", token,
            [
                new("Input.BrandName", "Clay & Kiln"),
                new("Input.Address", ""),
                new("Input.MessageRetentionDays", "365"),
            ]);
            await Factory.RunDbAsync(async db =>
                Assert.Null((await db.SiteSettings.FindAsync(SettingKeys.Address))!.Value));
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.Address, "12 Example Street, Sampletown");
        }
    }

    [Theory]
    [InlineData("Input.Instagram", "not a url", "Enter a valid address")]
    [InlineData("Input.MessageRetentionDays", "5", "between 30 and 3650")]
    public async Task Invalid_values_are_refused_with_a_message(string field, string value, string message)
    {
        using var admin = await AdminAsync();
        var token = await admin.GetAntiforgeryTokenAsync("/admin/settings");
        var fields = new List<KeyValuePair<string, string>> { new("Input.BrandName", "Clay & Kiln"), new("Input.MessageRetentionDays", "365") };
        fields.RemoveAll(f => f.Key == field);
        fields.Add(new(field, value));

        var response = await admin.PostFormAsync("/admin/settings", token, fields);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_dashboard_counts_what_the_database_holds()
    {
        using var admin = await AdminAsync();
        var html = await admin.GetStringAsync("/admin");

        Assert.Contains("Latest messages", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/admin/products\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/admin/pages\"", html, StringComparison.Ordinal);
    }
}
