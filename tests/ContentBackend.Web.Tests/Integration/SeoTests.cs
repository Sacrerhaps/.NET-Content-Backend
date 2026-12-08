using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>SEO endpoints: robots.txt and the multilingual sitemap serve the expected
/// shape.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class SeoTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Robots_disallows_admin_and_points_to_the_sitemap()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/robots.txt");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Disallow: /admin", body, StringComparison.Ordinal);
        Assert.Contains("Sitemap:", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sitemap_lists_localized_urls_with_hreflang_alternates()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/sitemap.xml");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("xml", response.Content.Headers.ContentType?.MediaType ?? "", StringComparison.Ordinal);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Contains("<urlset", body, StringComparison.Ordinal);
        Assert.Contains("hreflang=\"tr\"", body, StringComparison.Ordinal);
        Assert.Contains("/products/stoneware-mug<", body, StringComparison.Ordinal);       // seeded product
        Assert.Contains("/es/products/stoneware-mug<", body, StringComparison.Ordinal);    // localized alternate
        Assert.Contains("/p/shipping-and-care<", body, StringComparison.Ordinal);          // seeded page
        Assert.Contains("hreflang=\"x-default\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sitemap_leaves_out_a_language_until_its_copy_is_complete()
    {
        using var client = CreateClient();
        var body = await client.GetStringAsync("/sitemap.xml");

        // Arabic has no copy, so it is closed to visitors and absent from the sitemap.
        Assert.DoesNotContain("hreflang=\"ar\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("/ar/", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sitemap_excludes_unpublished_content()
    {
        await Factory.CreateProductAsync("draft-seo-product", "Draft SEO", published: false);

        using var client = CreateClient();
        var sitemap = await client.GetStringAsync("/sitemap.xml");
        Assert.DoesNotContain("draft-seo-product", sitemap, StringComparison.Ordinal);
    }
}
