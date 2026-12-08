using Microsoft.AspNetCore.Mvc.Testing;

namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>
/// Shared conveniences for integration tests. Concrete classes still carry the
/// <c>[Collection]</c> attribute themselves so xunit's discovery is unambiguous.
/// </summary>
public abstract class IntegrationTestBase(IntegrationFixture fixture)
{
    protected IntegrationFixture Fixture { get; } = fixture;

    protected ContentBackendAppFactory Factory => Fixture.Factory;

    protected RecordingEmailSender Email => Fixture.Factory.Email;

    /// <summary>
    /// A client that does not follow redirects, so 302s can be asserted directly.
    ///
    /// It carries a browser User-Agent because these tests stand in for a visitor.
    /// </summary>
    protected HttpClient CreateClient(bool followRedirects = false)
    {
        var client = Fixture.Factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = followRedirects });
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15");
        return client;
    }
}
