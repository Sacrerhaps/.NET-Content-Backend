using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The Media screen shows every picture the site uses, not only uploads: on a fresh
/// install nothing is uploaded, and an empty screen would hide the images the site shows.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class MediaPageTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Site_images_are_listed_with_where_they_are_used()
    {
        using var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);

        var response = await client.GetAsync("/admin/media");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Razor encodes non-ASCII letters, so compare decoded text.
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Contains("Site images", html, StringComparison.Ordinal);
        Assert.Contains("/img/hero.png", html, StringComparison.Ordinal);
        // A default fixed-page picture counts as used, by its page and slot name.
        Assert.Contains("Page content: Home", html, StringComparison.Ordinal);
        // A product image counts as used by its product.
        Assert.Contains("Product: Stoneware mug", html, StringComparison.Ordinal);
        // The logo is used through the settings, even when nobody has saved them.
        Assert.Contains("Settings: logo for dark backgrounds", html, StringComparison.Ordinal);
    }
}
