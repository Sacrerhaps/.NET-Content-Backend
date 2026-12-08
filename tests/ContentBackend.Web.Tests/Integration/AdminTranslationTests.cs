using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The translation screens: progress per language, saving, and what the public page
/// does with the result.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class AdminTranslationTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<HttpClient> AdminAsync()
    {
        var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        return client;
    }

    private async Task<int> ProductIdAsync(string slug)
    {
        var id = 0;
        await Factory.RunDbAsync(async db => id = (await db.Products.SingleAsync(p => p.Slug == slug)).Id);
        return id;
    }

    [Fact]
    public async Task A_saved_translation_shows_on_the_public_page_and_an_emptied_one_falls_back()
    {
        using var admin = await AdminAsync();
        var id = await ProductIdAsync("serving-bowl");
        var url = $"/admin/translations/edit?type={ContentTypes.Product}&id={id}&culture=es";
        try
        {
            var token = await admin.GetAntiforgeryTokenAsync(url);
            var save = await admin.PostFormAsync(url, token,
            [
                new("Values[Name]", "Cuenco para servir"),
                new("Values[Category]", ""),
                new("Values[Tagline]", ""),
                new("Values[Description]", ""),
                new("Values[Facts]", ""),
            ]);
            Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);
            Assert.Contains("culture=es", save.Headers.Location!.ToString(), StringComparison.Ordinal);

            using var visitor = CreateClient();
            Assert.Contains("Cuenco para servir", await visitor.GetStringAsync("/es/products"), StringComparison.Ordinal);
            Assert.Contains("Serving bowl", await visitor.GetStringAsync("/products"), StringComparison.Ordinal);
        }
        finally
        {
            var token = await admin.GetAntiforgeryTokenAsync(url);
            await admin.PostFormAsync(url, token,
            [
                new("Values[Name]", ""), new("Values[Category]", ""), new("Values[Tagline]", ""),
                new("Values[Description]", ""), new("Values[Facts]", ""),
            ]);
        }

        using var after = CreateClient();
        Assert.DoesNotContain("Cuenco para servir", await after.GetStringAsync("/es/products"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_list_shows_progress_and_the_missing_filter_hides_finished_items()
    {
        using var admin = await AdminAsync();

        var all = await admin.GetStringAsync("/admin/translations");
        Assert.Contains("Stoneware mug", all, StringComparison.Ordinal);
        // The seeded mug has two translated fields (name, tagline) out of five in Spanish.
        Assert.Contains("2/5", all, StringComparison.Ordinal);

        var missing = await admin.GetStringAsync("/admin/translations?missingOnly=true");
        Assert.Contains("Stoneware mug", missing, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_page_offers_the_fields_of_its_layout_only()
    {
        using var admin = await AdminAsync();
        var plain = 0;
        var steps = 0;
        await Factory.RunDbAsync(async db =>
        {
            plain = (await db.ContentPages.SingleAsync(p => p.Slug == "shipping-and-care")).Id;
            steps = (await db.ContentPages.SingleAsync(p => p.Slug == "how-we-fire")).Id;
        });

        var plainHtml = await admin.GetStringAsync($"/admin/translations/edit?type={ContentTypes.Page}&id={plain}&culture=es");
        var stepsHtml = await admin.GetStringAsync($"/admin/translations/edit?type={ContentTypes.Page}&id={steps}&culture=es");

        Assert.DoesNotContain("name=\"Values[Specs]\"", plainHtml, StringComparison.Ordinal);
        Assert.Contains("name=\"Values[Specs]\"", stepsHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_content_type_or_language_is_refused()
    {
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/admin/translations/edit?type=nothing&id=1&culture=es")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/admin/translations/edit?type=product&id=1&culture=en")).StatusCode);
    }
}
