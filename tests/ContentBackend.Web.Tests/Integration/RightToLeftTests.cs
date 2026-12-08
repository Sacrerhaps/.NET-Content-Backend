using System.Net;
using System.Text.RegularExpressions;
using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>
/// Arabic (/ar) is served right to left: every page declares lang="ar" dir="rtl", and the
/// other cultures declare dir="ltr". Arabic ships without copy, so it is hidden from
/// visitors (404, no switcher link, no hreflang, no sitemap entry) until its texts are
/// complete, while a logged-in admin can preview it.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed partial class RightToLeftTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Theory]
    [InlineData("/ar")]
    [InlineData("/ar/about")]
    [InlineData("/ar/products")]
    [InlineData("/ar/contact")]
    [InlineData("/ar/products/stoneware-mug")]
    [InlineData("/ar/p/shipping-and-care")]
    public async Task Arabic_pages_render_right_to_left(string url)
    {
        await Factory.OpenLanguageAsync("ar");
        using var client = CreateClient();
        HttpResponseMessage response;
        string html;
        try
        {
            response = await client.GetAsync(url);
            html = await response.Content.ReadAsStringAsync();
        }
        finally
        {
            await Factory.CloseLanguageAsync("ar");
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<html lang=\"ar\" dir=\"rtl\"", html, StringComparison.Ordinal);
        Assert.Contains("<meta property=\"og:locale\" content=\"ar_AR\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/", "en")]
    [InlineData("/es", "es")]
    [InlineData("/tr", "tr")]
    [InlineData("/es/products", "es")]
    [InlineData("/tr/contact", "tr")]
    public async Task Other_cultures_render_left_to_right(string url, string culture)
    {
        using var client = CreateClient();
        var html = await client.GetStringAsync(url);

        Assert.Contains($"<html lang=\"{culture}\" dir=\"ltr\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unpublished_arabic_is_hidden_from_visitors()
    {
        using var client = CreateClient();

        foreach (var url in new[] { "/ar", "/ar/products", "/ar/products/stoneware-mug" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(url)).StatusCode);
        }

        foreach (var url in new[] { "/", "/es/about", "/tr/products" })
        {
            var html = await client.GetStringAsync(url);
            Assert.DoesNotContain("hreflang=\"ar\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("ar_AR", html, StringComparison.Ordinal);
            Assert.DoesNotContain(">AR</a>", html, StringComparison.Ordinal);
            Assert.Contains("<link rel=\"alternate\" hreflang=\"es\"", html, StringComparison.Ordinal);
        }

        var sitemap = await client.GetStringAsync("/sitemap.xml");
        Assert.DoesNotContain("/ar", sitemap, StringComparison.Ordinal);
        Assert.DoesNotContain("hreflang=\"ar\"", sitemap, StringComparison.Ordinal);
        Assert.Contains("/es/products/stoneware-mug</loc>", sitemap, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_admin_previews_unpublished_arabic()
    {
        using var client = CreateClient();
        var login = await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

        var response = await client.GetAsync("/ar/about");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("<html lang=\"ar\" dir=\"rtl\"", html, StringComparison.Ordinal);

        // The switcher marks the language being previewed (its chip leads back to the
        // default), but search engines are still told nothing about it: hreflang lists only
        // the published cultures.
        Assert.Contains(SwitcherLink().Matches(html).Select(m => m.Value), a => a.Contains("is-active", StringComparison.Ordinal) && a.EndsWith(">AR</a>", StringComparison.Ordinal));
        Assert.DoesNotContain("<link rel=\"alternate\" hreflang=\"ar\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_panel_offers_arabic_fields_and_arabic_opens_with_its_texts()
    {
        using var client = CreateClient();
        var login = await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);

        // The fixed-page editor has an Arabic tab whose fields are written right to left.
        var content = await client.GetStringAsync("/admin/content?lang=ar");
        Assert.Contains("Arabic", content, StringComparison.Ordinal);
        Assert.Contains("lang=\"ar\" dir=\"rtl\"", content, StringComparison.Ordinal);

        // There is no publish switch: Arabic opens on its own once its texts are in.
        try
        {
            await Factory.OpenLanguageAsync("ar");
            using var visitor = CreateClient();
            Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/ar")).StatusCode);
        }
        finally
        {
            await Factory.CloseLanguageAsync("ar");
        }

        using var later = CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await later.GetAsync("/ar")).StatusCode);
    }

    [Fact]
    public async Task Published_arabic_joins_the_hreflang_set_the_switcher_and_the_sitemap()
    {
        await Factory.OpenLanguageAsync("ar");
        try
        {
            using var client = CreateClient();
            foreach (var url in new[] { "/", "/es/about", "/ar/about" })
            {
                var html = await client.GetStringAsync(url);

                Assert.Contains("<link rel=\"alternate\" hreflang=\"ar\"", html, StringComparison.Ordinal);
                Assert.Contains("<link rel=\"alternate\" hreflang=\"x-default\"", html, StringComparison.Ordinal);

                // Arabic is a two-letter code like the others, so the header stays
                // symmetrical. English is the site itself and has no chip; the chip of the
                // language being read leads back to it.
                var links = SwitcherLink().Matches(html).Select(m => m.Value).ToList();
                var arabicLink = Assert.Single(links, a => a.EndsWith(">AR</a>", StringComparison.Ordinal));
                Assert.Contains(url.StartsWith("/ar", StringComparison.Ordinal) ? "href=\"/about\"" : "hreflang=\"ar\"", arabicLink, StringComparison.Ordinal);
                Assert.Contains(">ES</a>", html, StringComparison.Ordinal);
                Assert.DoesNotContain(links, a => a.EndsWith(">EN</a>", StringComparison.Ordinal));
            }

            // The switcher keeps the visitor on the same page.
            var about = await client.GetStringAsync("/es/about");
            Assert.Contains("href=\"/ar/about\"", about, StringComparison.Ordinal);

            var sitemap = await client.GetStringAsync("/sitemap.xml");
            Assert.Contains("/ar/products/stoneware-mug</loc>", sitemap, StringComparison.Ordinal);
            Assert.Contains("/ar</loc>", sitemap, StringComparison.Ordinal);
            Assert.Contains("hreflang=\"ar\"", sitemap, StringComparison.Ordinal);
            Assert.Contains("hreflang=\"x-default\"", sitemap, StringComparison.Ordinal);
        }
        finally
        {
            await Factory.CloseLanguageAsync("ar");
        }
    }

    [Fact]
    public async Task The_maintenance_page_speaks_arabic_right_to_left()
    {
        await Factory.SetSettingAsync(SettingKeys.Maintenance, "on");
        try
        {
            using var client = CreateClient();

            var arabic = await client.GetAsync("/ar");
            var html = await arabic.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.ServiceUnavailable, arabic.StatusCode);
            Assert.Contains("<html lang=\"ar\" dir=\"rtl\">", html, StringComparison.Ordinal);
            Assert.Contains("Ceramics made by hand", html, StringComparison.Ordinal);
            Assert.Contains("نعمل على تحديث موقعنا", html, StringComparison.Ordinal);

            var english = await client.GetAsync("/");
            var englishHtml = await english.Content.ReadAsStringAsync();
            Assert.Contains("<html lang=\"en\" dir=\"ltr\">", englishHtml, StringComparison.Ordinal);
            Assert.Contains("We are updating our website", englishHtml, StringComparison.Ordinal);
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.Maintenance, "off");
        }
    }

    [GeneratedRegex("<a class=\"lang-switch__link[^>]*>.*?</a>", RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex SwitcherLink();
}
