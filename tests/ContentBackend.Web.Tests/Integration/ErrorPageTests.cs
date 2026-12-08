using System.Net;
using System.Text.Encodings.Web;
using ContentBackend.Web.Infrastructure;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>
/// The 404 critical path. Without the status-code pages middleware an unknown URL answers
/// 404 with a zero-byte body: status assertions pass while visitors get a blank screen.
/// These assert the part that would be missing: that something is actually rendered, that
/// it is the site's own page, that the status code survives, and that it is in the
/// visitor's language.
/// </summary>
[Collection(IntegrationCollection.Name)]
public sealed class ErrorPageTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Theory]
    [InlineData("/no-such-page")]           // no route at all
    [InlineData("/products/does-not-exist")] // route matches, slug does not
    [InlineData("/p/does-not-exist")]        // admin-created page slug
    public async Task Unknown_urls_render_the_error_page_and_keep_the_404(string url)
    {
        using var client = CreateClient();
        var response = await client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEmpty(html);
        Assert.Contains("error-page__title", html, StringComparison.Ordinal);
        Assert.Contains("404", html, StringComparison.Ordinal);

        // The site's shell, not a bare framework page.
        Assert.Contains(HtmlEncoder.Default.Encode("Ceramics made by hand"), html, StringComparison.Ordinal);

        // An error page must never be indexed.
        Assert.Contains("noindex", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/no-such-page", "en")]
    [InlineData("/es/no-such-page", "es")]
    [InlineData("/tr/no-such-page", "tr")]
    [InlineData("/ar/no-such-page", "ar")]
    public async Task The_page_stays_in_the_visitors_language(string url, string culture)
    {
        var expected = ErrorText.For(culture, notFound: true);

        using var client = CreateClient();
        var response = await client.GetAsync(url);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains($"<html lang=\"{culture}\"", html, StringComparison.Ordinal);

        // Razor HTML-encodes model values, so compare against the encoded form the page
        // actually emits (accents and Arabic letters become numeric entities).
        Assert.Contains(HtmlEncoder.Default.Encode(expected.Heading), html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Links_on_a_prefixed_404_keep_the_prefix()
    {
        // The re-executed request has had its /tr prefix stripped onto PathBase; if the
        // culture were re-resolved from the rewritten /error path, these would drop back to
        // the default root and strand the visitor.
        using var client = CreateClient();
        var response = await client.GetAsync("/tr/no-such-page");
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("href=\"/tr/contact\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_direct_visit_to_the_error_route_is_not_a_soft_200()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/error");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_status_code_from_the_query_cannot_be_spoofed_out_of_range()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/error?code=999");

        // Out-of-range codes fall back to 404 rather than being echoed onto the response.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Static_and_health_responses_are_untouched_by_the_error_pages()
    {
        // The middleware only fills in empty error responses; the health check writes its
        // own body, so it must keep it (monitors parse that, not HTML).
        using var client = CreateClient();

        var health = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.DoesNotContain("error-page__title", await health.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var css = await client.GetAsync("/css/site.css");
        Assert.Equal(HttpStatusCode.OK, css.StatusCode);
    }
}
