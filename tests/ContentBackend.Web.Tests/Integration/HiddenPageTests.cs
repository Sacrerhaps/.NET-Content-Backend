using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>
/// The site's own pages cannot be deleted, but the panel can hide one: visitors get a 404
/// and every link to it disappears, while a logged-in admin can still open it. A link left
/// behind would send a visitor to that 404, so the links are checked as much as the page.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class HiddenPageTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task A_hidden_page_is_a_404_for_visitors_in_every_language_and_loses_its_links()
    {
        await Factory.SetSettingAsync(SettingKeys.PageHidden("about"), "on");
        try
        {
            using var client = CreateClient();
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/about")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/es/about")).StatusCode);

            var home = await client.GetStringAsync("/");
            Assert.DoesNotContain("href=\"/about\"", home, StringComparison.Ordinal);
            Assert.Contains("href=\"/products\"", home, StringComparison.Ordinal);

            var sitemap = await client.GetStringAsync("/sitemap.xml");
            Assert.DoesNotContain("/about<", sitemap, StringComparison.Ordinal);
            Assert.Contains("/products<", sitemap, StringComparison.Ordinal);
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.PageHidden("about"), "off");
        }

        using var after = CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await after.GetAsync("/about")).StatusCode);
    }

    [Fact]
    public async Task Hiding_products_hides_the_product_pages_and_every_link_to_them()
    {
        await Factory.SetSettingAsync(SettingKeys.PageHidden("products"), "on");
        await Factory.SetSettingAsync(SettingKeys.PageHidden("contact"), "on");
        try
        {
            using var client = CreateClient();
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/products")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/products/stoneware-mug")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/contact")).StatusCode);

            var home = await client.GetStringAsync("/");
            Assert.DoesNotContain("href=\"/products\"", home, StringComparison.Ordinal);
            Assert.DoesNotContain("href=\"/contact\"", home, StringComparison.Ordinal);

            // The 404 page itself must not offer the hidden contact page as a way out.
            var missing = await client.GetAsync("/no-such-page");
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            Assert.DoesNotContain("href=\"/contact\"", await missing.Content.ReadAsStringAsync(), StringComparison.Ordinal);

            var sitemap = await client.GetStringAsync("/sitemap.xml");
            Assert.DoesNotContain("/products", sitemap, StringComparison.Ordinal);
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.PageHidden("products"), "off");
            await Factory.SetSettingAsync(SettingKeys.PageHidden("contact"), "off");
        }
    }

    [Fact]
    public async Task An_admin_still_opens_a_hidden_page_and_the_panel_toggles_only_hideable_pages()
    {
        // The status tag itself, not the word alone, which could match other text.
        const string hiddenTag = "<span class=\"tag tag--dealer\">Hidden</span>";

        using var admin = CreateClient();
        await admin.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        try
        {
            Assert.DoesNotContain(hiddenTag, await admin.GetStringAsync("/admin/pages"), StringComparison.Ordinal);

            var token = await admin.GetAntiforgeryTokenAsync("/admin/pages");
            var hide = await admin.PostFormAsync("/admin/pages?handler=ToggleSitePage", token, [new("key", "about")]);
            Assert.Equal(HttpStatusCode.Redirect, hide.StatusCode);

            using var visitor = CreateClient();
            Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync("/about")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/about")).StatusCode);
            Assert.Contains(hiddenTag, await admin.GetStringAsync("/admin/pages"), StringComparison.Ordinal);

            // The home page is not hideable; a forged key changes nothing.
            token = await admin.GetAntiforgeryTokenAsync("/admin/pages");
            var forged = await admin.PostFormAsync("/admin/pages?handler=ToggleSitePage", token, [new("key", "home")]);
            Assert.Equal(HttpStatusCode.Redirect, forged.StatusCode);
            await Factory.RunDbAsync(async db => Assert.Null(await db.SiteSettings.FindAsync(SettingKeys.PageHidden("home"))));
            Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/")).StatusCode);

            // A second press brings the page back.
            token = await admin.GetAntiforgeryTokenAsync("/admin/pages");
            await admin.PostFormAsync("/admin/pages?handler=ToggleSitePage", token, [new("key", "about")]);
            Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/about")).StatusCode);
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.PageHidden("about"), "off");
        }
    }
}
