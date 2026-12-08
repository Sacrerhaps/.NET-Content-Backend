using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>Rate limiting the abuse-prone POST endpoints (public forms and
/// admin login) are throttled per the configured per-minute budget, GET page views are
/// never limited, and the budget is partitioned per client (IPv6 masked to its /64).
/// Each case uses its own factory with a low limit so a fresh limiter budget makes the
/// throttling deterministic and fast.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class RateLimitTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private const int Limit = 3;

    private static readonly WebApplicationFactoryClientOptions NoRedirect = new() { AllowAutoRedirect = false };

    // Honeypot-filled posts consume the limiter budget but write nothing to the DB.
    private static IEnumerable<KeyValuePair<string, string>> Bot() =>
    [
        new("Contact.Name", "Bot"),
        new("Contact.Email", "bot@example.test"),
        new("Contact.Message", "spam"),
        new("Contact.Website", "http://spam.example"),
    ];

    private static IEnumerable<KeyValuePair<string, string>> WrongLogin() =>
    [
        new("Input.Email", ContentBackendAppFactory.AdminEmail),
        new("Input.Password", "definitely-wrong-000"),
        new("Input.RememberMe", "false"),
    ];

    [Fact]
    public async Task Form_post_is_throttled_after_the_limit()
    {
        using var factory = new ContentBackendAppFactory(Fixture.Database, formPermitLimit: Limit);
        using var client = factory.CreateClient(NoRedirect);
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        for (var i = 0; i < Limit; i++)
        {
            var ok = await client.PostFormAsync("/contact?handler=Contact", token, Bot());
            Assert.NotEqual(HttpStatusCode.TooManyRequests, ok.StatusCode);
        }

        var throttled = await client.PostFormAsync("/contact?handler=Contact", token, Bot());
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.True(throttled.Headers.TryGetValues("Retry-After", out var values));
        Assert.Equal("60", string.Join(",", values!));
    }

    [Fact]
    public async Task Login_post_is_throttled_after_the_limit()
    {
        using var factory = new ContentBackendAppFactory(Fixture.Database, loginPermitLimit: Limit);
        using var client = factory.CreateClient(NoRedirect);
        var token = await client.GetAntiforgeryTokenAsync("/admin/login");

        for (var i = 0; i < Limit; i++)
        {
            var attempt = await client.PostFormAsync("/admin/login", token, WrongLogin());
            Assert.NotEqual(HttpStatusCode.TooManyRequests, attempt.StatusCode);
        }

        var throttled = await client.PostFormAsync("/admin/login", token, WrongLogin());
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }

    [Fact]
    public async Task Get_page_views_are_never_throttled()
    {
        using var factory = new ContentBackendAppFactory(Fixture.Database, formPermitLimit: Limit);
        using var client = factory.CreateClient();

        for (var i = 0; i < Limit + 5; i++)
        {
            var response = await client.GetAsync("/contact");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Budget_is_partitioned_per_client_ip()
    {
        using var factory = new ContentBackendAppFactory(Fixture.Database, formPermitLimit: Limit);
        using var client = factory.CreateClient(NoRedirect);
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        // Exhaust one client's budget.
        for (var i = 0; i < Limit; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests,
                (await client.PostFormFromIpAsync("/contact?handler=Contact", token, "203.0.113.10", Bot())).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await client.PostFormFromIpAsync("/contact?handler=Contact", token, "203.0.113.10", Bot())).StatusCode);

        // A different client IP still has its own full budget: the limiter is not global.
        Assert.NotEqual(HttpStatusCode.TooManyRequests,
            (await client.PostFormFromIpAsync("/contact?handler=Contact", token, "203.0.113.20", Bot())).StatusCode);
    }

    [Fact]
    public async Task Ipv6_clients_share_a_budget_across_their_64_block()
    {
        using var factory = new ContentBackendAppFactory(Fixture.Database, formPermitLimit: Limit);
        using var client = factory.CreateClient(NoRedirect);
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        // Exhaust the budget from one address in a /64.
        for (var i = 0; i < Limit; i++)
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests,
                (await client.PostFormFromIpAsync("/contact?handler=Contact", token, "2001:db8:abcd:1::1", Bot())).StatusCode);
        }

        // A different address in the SAME /64 is throttled (masking defeats address rotation).
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await client.PostFormFromIpAsync("/contact?handler=Contact", token, "2001:db8:abcd:1::2", Bot())).StatusCode);

        // A different /64 keeps its own budget.
        Assert.NotEqual(HttpStatusCode.TooManyRequests,
            (await client.PostFormFromIpAsync("/contact?handler=Contact", token, "2001:db8:abcd:2::1", Bot())).StatusCode);
    }
}
