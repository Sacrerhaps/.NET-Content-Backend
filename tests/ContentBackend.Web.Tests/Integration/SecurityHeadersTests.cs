using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>Security headers: applied to every response, with a script-src that carries no
/// 'unsafe-inline'.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class SecurityHeadersTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private static string? Header(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values))
        {
            return string.Join(",", values);
        }

        return response.Content.Headers.TryGetValues(name, out var contentValues)
            ? string.Join(",", contentValues)
            : null;
    }

    [Theory]
    [InlineData("/")]             // a rendered page
    [InlineData("/no-such-page")] // a 404
    [InlineData("/health")]       // the health endpoint
    public async Task Core_security_headers_are_present_on_every_response(string url)
    {
        using var client = CreateClient();
        var response = await client.GetAsync(url);

        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("strict-origin-when-cross-origin", Header(response, "Referrer-Policy"));
        Assert.Equal("same-origin", Header(response, "Cross-Origin-Opener-Policy"));
        Assert.Equal("0", Header(response, "X-XSS-Protection"));
        Assert.Contains("camera=()", Header(response, "Permissions-Policy") ?? "", StringComparison.Ordinal);
        Assert.NotNull(Header(response, "Content-Security-Policy"));
    }

    [Fact]
    public async Task Csp_locks_down_scripts_without_unsafe_inline()
    {
        using var client = CreateClient();
        var response = await client.GetAsync("/");
        var csp = Header(response, "Content-Security-Policy")!;

        Assert.Contains("default-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("object-src 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("script-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("font-src 'self'", csp, StringComparison.Ordinal);

        // The dangerous vector stays closed: no inline script is allowed.
        var scriptSrc = csp[csp.IndexOf("script-src", StringComparison.Ordinal)..];
        Assert.DoesNotContain("'unsafe-inline'", scriptSrc);
        Assert.DoesNotContain("'unsafe-eval'", scriptSrc);
        Assert.DoesNotContain("wasm-unsafe-eval", scriptSrc);

        // Over plain HTTP (as in tests) the HTTPS-only upgrade directive is omitted.
        Assert.DoesNotContain("upgrade-insecure-requests", csp);
    }

    [Fact]
    public async Task Https_requests_get_the_upgrade_directive_and_hsts()
    {
        // Behind a reverse proxy the app sees HTTPS via X-Forwarded-Proto (trusted:
        // KnownProxies are cleared). A non-localhost Host is needed because HSTS excludes
        // localhost.
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Host = "site.example.test";
        var response = await client.SendAsync(request);

        var csp = Header(response, "Content-Security-Policy")!;
        Assert.Contains("upgrade-insecure-requests", csp, StringComparison.Ordinal);

        var hsts = Header(response, "Strict-Transport-Security");
        Assert.NotNull(hsts);
        Assert.Contains("max-age=31536000", hsts!, StringComparison.Ordinal); // one year
        Assert.Contains("includeSubDomains", hsts, StringComparison.Ordinal);
    }
}
