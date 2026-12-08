using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The "render" critical path: every public route serves, detail routes 404
/// on unknown slugs, and static assets and the health check respond.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class RenderTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/about")]
    [InlineData("/products")]
    [InlineData("/contact")]
    public async Task Public_pages_return_200(string url)
    {
        using var client = CreateClient();
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/es")]
    [InlineData("/tr")]
    [InlineData("/es/products")]
    [InlineData("/tr/contact")]
    [InlineData("/es/about")]
    public async Task Culture_prefixed_pages_return_200(string url)
    {
        using var client = CreateClient();
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/products/stoneware-mug")]      // seeded product
    [InlineData("/products/custom-dinner-set")]  // seeded product
    [InlineData("/p/shipping-and-care")]         // seeded page, plain layout
    [InlineData("/p/how-we-fire")]               // seeded page, steps layout
    public async Task Seeded_detail_pages_return_200(string url)
    {
        using var client = CreateClient();
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/products/does-not-exist")]
    [InlineData("/p/does-not-exist")]
    [InlineData("/no-such-page")]
    public async Task Unknown_routes_and_slugs_return_404(string url)
    {
        using var client = CreateClient();
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_products_page_prints_each_published_product_once()
    {
        using var client = CreateClient();
        var html = await client.GetStringAsync("/products");
        var published = 0;
        await Factory.RunDbAsync(async db => published = await db.Products.CountAsync(p => p.IsPublished));

        Assert.Equal(published, html.Split("class=\"card\"").Length - 1);
    }

    [Fact]
    public async Task Health_check_is_ok()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Static_assets_are_served()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/css/site.css");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Detail_pages_render_their_entity()
    {
        using var client = CreateClient();
        var product = await client.GetStringAsync("/products/tall-vase");
        Assert.Contains("Tall vase", WebUtility.HtmlDecode(product), StringComparison.Ordinal);
        Assert.Contains("Ash green", product, StringComparison.Ordinal); // a fact row

        var page = await client.GetStringAsync("/p/how-we-fire");
        Assert.Contains("Bisque firing", page, StringComparison.Ordinal);  // a step heading
    }

    [Fact]
    public async Task Unpublished_content_is_not_publicly_reachable()
    {
        // A draft that exists must 404 exactly like a nonexistent slug: the IsPublished
        // filter, not mere slug existence, is what hides it.
        await Factory.CreateProductAsync("draft-product", "Draft Product", published: false);

        using var client = CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/products/draft-product")).StatusCode);
    }
}
