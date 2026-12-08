using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>
/// Library images reach the browser in the size it draws them: pages offer the light AVIF
/// copies in a srcset, a "?w=" request gets the copy when the browser takes AVIF and the
/// original otherwise, and the plain URL (backgrounds, share cards, the panel) is never
/// changed. The copies are committed files (tools/make_image_variants.py).
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class ImageVariantTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private const string Photo = "/img/hero.png";

    private async Task<HttpResponseMessage> GetAsync(string url, string accept)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd(accept);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task A_browser_that_takes_avif_gets_the_light_copy()
    {
        var original = await GetAsync(Photo, "image/avif,image/webp,*/*");
        var copy = await GetAsync(Photo + "?w=800", "image/avif,image/webp,*/*");

        Assert.Equal(HttpStatusCode.OK, copy.StatusCode);
        Assert.Equal("image/avif", copy.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Accept", copy.Headers.Vary);
        Assert.True((await copy.Content.ReadAsByteArrayAsync()).Length < (await original.Content.ReadAsByteArrayAsync()).Length);

        // The plain URL is the original, whatever the browser accepts.
        Assert.Equal("image/png", original.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Any_other_browser_gets_the_original_from_the_same_url()
    {
        var response = await GetAsync(Photo + "?w=800", "image/webp,image/*");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Accept", response.Headers.Vary);
    }

    [Fact]
    public async Task A_width_larger_than_every_copy_gets_the_original()
    {
        var response = await GetAsync(Photo + "?w=1500", "image/avif,*/*");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Pages_offer_the_copies_with_the_width_they_draw()
    {
        using var client = CreateClient();
        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/products"));

        Assert.Contains("/img/products/mug.png?w=400 400w, /img/products/mug.png 800w", html, StringComparison.Ordinal);
        Assert.Contains("sizes=\"100vw\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_admin_panel_gets_no_srcset()
    {
        using var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        var html = await client.GetStringAsync("/admin/media");

        Assert.DoesNotContain("srcset=", html, StringComparison.Ordinal);
    }
}
