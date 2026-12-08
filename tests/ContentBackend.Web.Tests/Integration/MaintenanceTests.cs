using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>Maintenance mode: public visitors get a 503 holding page while the admin area
/// and authenticated admins keep working. Self-contained: it always turns the setting back
/// off.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class MaintenanceTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Maintenance_mode_holds_the_public_site_but_not_the_admin()
    {
        // Authenticate an admin first (while the site is up) so its bypass can be checked.
        using var adminClient = CreateClient();
        Assert.Equal(HttpStatusCode.Found,
            (await adminClient.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword)).StatusCode);

        await Factory.SetSettingAsync(SettingKeys.Maintenance, "on");
        try
        {
            using var publicClient = CreateClient();

            var home = await publicClient.GetAsync("/");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, home.StatusCode);
            Assert.True(home.Headers.TryGetValues("Retry-After", out var v));
            Assert.Equal("3600", string.Join(",", v!));

            // The holding page speaks the visitor's language.
            var spanish = await publicClient.GetAsync("/es");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, spanish.StatusCode);
            Assert.Contains("lang=\"es\"", await spanish.Content.ReadAsStringAsync(), StringComparison.Ordinal);

            // The admin sign-in stays reachable (bypass prefix).
            Assert.Equal(HttpStatusCode.OK, (await publicClient.GetAsync("/admin/login")).StatusCode);

            // An authenticated admin bypasses the holding page.
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/")).StatusCode);
        }
        finally
        {
            await Factory.SetSettingAsync(SettingKeys.Maintenance, "off");
        }

        // Back to normal.
        using var recovered = CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await recovered.GetAsync("/")).StatusCode);
    }
}
