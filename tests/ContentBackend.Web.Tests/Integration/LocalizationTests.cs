using System.Globalization;
using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure.Localization;
using ContentBackend.Web.Services;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The "i18n fallback" critical path: the culture prefix drives the rendered
/// culture, and content fields fall back to the default-language value when a translation
/// is missing.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class LocalizationTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Theory]
    [InlineData("/", "en")]
    [InlineData("/es", "es")]
    [InlineData("/tr", "tr")]
    public async Task Culture_prefix_sets_the_html_lang(string url, string lang)
    {
        using var client = CreateClient();
        var html = await client.GetStringAsync(url);
        Assert.Contains($"<html lang=\"{lang}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_prefix_is_not_a_culture()
    {
        using var client = CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/fr")).StatusCode);
        var html = await client.GetStringAsync("/");
        Assert.DoesNotContain("hreflang=\"fr\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Home_content_follows_the_culture()
    {
        using var client = CreateClient();

        var english = await client.GetStringAsync("/");
        Assert.Contains("See the products", english, StringComparison.Ordinal);
        Assert.DoesNotContain("Ver los productos", english, StringComparison.Ordinal);

        var spanish = await client.GetStringAsync("/es");
        Assert.Contains("Ver los productos", spanish, StringComparison.Ordinal);
        Assert.DoesNotContain("See the products", spanish, StringComparison.Ordinal);

        var turkish = WebUtility.HtmlDecode(await client.GetStringAsync("/tr"));
        Assert.Contains("Ürünleri gör", turkish, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Seeded_product_translations_show_on_the_translated_page_and_fall_back_otherwise()
    {
        using var client = CreateClient();

        var spanish = await client.GetStringAsync("/es/products");
        Assert.Contains("Taza de gres", spanish, StringComparison.Ordinal);   // translated name
        Assert.Contains("Serving bowl", spanish, StringComparison.Ordinal);   // no translation: default text
    }

    [Fact]
    public async Task The_language_switcher_lists_only_published_languages()
    {
        using var client = CreateClient();
        var html = await client.GetStringAsync("/");

        Assert.Contains("hreflang=\"es\"", html, StringComparison.Ordinal);
        Assert.Contains("hreflang=\"tr\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("hreflang=\"ar\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ContentLocalizer_translates_when_present_and_falls_back_to_the_default_otherwise()
    {
        const string type = "localizer-test";
        const int id = 1;
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        db.Translations.AddRange(
            new Translation { EntityType = type, EntityId = id, Field = "Title", Culture = "es", Value = "Taza grande" },
            new Translation { EntityType = type, EntityId = id, Field = "Lead", Culture = "es", Value = "   " }); // whitespace = absent
        await db.SaveChangesAsync();

        var original = CultureInfo.CurrentUICulture;
        try
        {
            // Spanish: the stored translation wins; a whitespace or missing field falls back.
            CultureInfo.CurrentUICulture = SupportedCultures.GetCultureInfo("es");
            var es = new ContentLocalizer(db);
            Assert.Equal("Taza grande", es.T(type, id, "Title", "Large mug"));
            Assert.Equal("Large mug", es.T(type, id, "Lead", "Large mug")); // whitespace -> fallback
            Assert.Equal("Handle", es.T(type, id, "Missing", "Handle"));          // no row -> fallback

            // Turkish: no translations at all -> default value throughout.
            CultureInfo.CurrentUICulture = SupportedCultures.GetCultureInfo("tr");
            var tr = new ContentLocalizer(db);
            Assert.Equal("Large mug", tr.T(type, id, "Title", "Large mug"));

            // English: the default culture returns the fallback directly (no lookup needed).
            CultureInfo.CurrentUICulture = SupportedCultures.GetCultureInfo("en");
            var en = new ContentLocalizer(db);
            Assert.Equal("Large mug", en.T(type, id, "Title", "Large mug"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }
}
