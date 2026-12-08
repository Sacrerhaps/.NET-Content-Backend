using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>
/// The Page content screen shows one page in one language at a time. These pin what the
/// links ask for: the page and the language in the address are the ones on screen, the other
/// pages are not, another language shows the default text as a reference, and a save comes
/// back to the same page and language.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class ContentScreenTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task The_address_picks_one_page_and_one_language()
    {
        using var admin = CreateClient();
        await admin.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);

        var en = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/content?key=products"));
        Assert.Contains("value=\"Range\"", en, StringComparison.Ordinal);
        Assert.DoesNotContain("Hero: title", en, StringComparison.Ordinal);   // the home page's field

        var es = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/content?key=products&lang=es"));
        Assert.Contains("value=\"Gama\"", es, StringComparison.Ordinal);
        // The default text stands beside the field as the translator's reference.
        Assert.Contains("<div class=\"content-source\" lang=\"en\">Range</div>", es, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"Range\"", es, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_save_comes_back_to_the_same_page_and_language()
    {
        using var admin = CreateClient();
        await admin.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        try
        {
            var token = await admin.GetAntiforgeryTokenAsync("/admin/content?key=products&lang=es");
            var save = await admin.PostFormAsync("/admin/content", token,
            [
                new("Rows[0].Page", "products"), new("Rows[0].Slot", "hero.eyebrow"),
                new("Rows[0].Culture", "es"), new("Rows[0].Value", "Gama de PRUEBA"),
            ]);
            Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);
            Assert.Contains("key=products", save.Headers.Location!.ToString(), StringComparison.Ordinal);
            Assert.Contains("lang=es", save.Headers.Location!.ToString(), StringComparison.Ordinal);

            using var visitor = CreateClient();
            Assert.Contains("Gama de PRUEBA", await visitor.GetStringAsync("/es/products"), StringComparison.Ordinal);
        }
        finally
        {
            // An empty field returns the slot to its default.
            var token = await admin.GetAntiforgeryTokenAsync("/admin/content?key=products&lang=es");
            await admin.PostFormAsync("/admin/content", token,
            [
                new("Rows[0].Page", "products"), new("Rows[0].Slot", "hero.eyebrow"),
                new("Rows[0].Culture", "es"), new("Rows[0].Value", ""),
            ]);
        }

        using var after = CreateClient();
        Assert.DoesNotContain("Gama de PRUEBA", await after.GetStringAsync("/es/products"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_section_can_be_switched_off_and_keeps_its_content()
    {
        using var admin = CreateClient();
        await admin.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        using var visitor = CreateClient();
        Assert.Contains("class=\"cards\"", await visitor.GetStringAsync("/"), StringComparison.Ordinal);

        var screen = WebUtility.HtmlDecode(await admin.GetStringAsync("/admin/content?key=home&lang=img"));
        Assert.Contains("Images and settings", screen, StringComparison.Ordinal);
        Assert.Contains("<option value=\"1\" selected=\"selected\">Show</option>", screen, StringComparison.Ordinal);
        try
        {
            var token = await admin.GetAntiforgeryTokenAsync("/admin/content?key=home&lang=img");
            await admin.PostFormAsync("/admin/content", token,
            [
                new("Rows[0].Page", "home"), new("Rows[0].Slot", "featured.show"),
                new("Rows[0].Culture", ""), new("Rows[0].Value", "0"),
            ]);
            Assert.DoesNotContain("class=\"cards\"", await visitor.GetStringAsync("/"), StringComparison.Ordinal);
        }
        finally
        {
            var token = await admin.GetAntiforgeryTokenAsync("/admin/content?key=home&lang=img");
            await admin.PostFormAsync("/admin/content", token,
            [
                new("Rows[0].Page", "home"), new("Rows[0].Slot", "featured.show"),
                new("Rows[0].Culture", ""), new("Rows[0].Value", "1"),
            ]);
        }

        Assert.Contains("class=\"cards\"", await visitor.GetStringAsync("/"), StringComparison.Ordinal);
    }
}
