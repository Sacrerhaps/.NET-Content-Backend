using System.Globalization;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>
/// Boots the real application against a throwaway database. Seeding runs on startup exactly
/// as in production, so tests exercise the true wiring (middleware order, Identity, EF,
/// forms, rate limiting) rather than a stubbed pipeline. The email sender is replaced with a
/// recording double.
/// </summary>
public sealed class ContentBackendAppFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@example.test";
    public const string AdminPassword = "Test-Passw0rd-123!";

    /// <summary>Extra letters allowed in login names, so a test can use an accented address.</summary>
    public const string ExtraUserNameCharacters = "éë";

    /// <summary>The recording email sender wired in place of the SMTP sender.</summary>
    public RecordingEmailSender Email { get; } = new();

    public ContentBackendAppFactory(TestDatabase database, int loginPermitLimit = 100_000, int formPermitLimit = 100_000)
    {
        // Program reads the connection string and the rate-limit budgets from
        // configuration BEFORE the host is built, which is before WebApplicationFactory
        // gets a chance to run ConfigureAppConfiguration. Environment variables are part
        // of the default configuration that WebApplication.CreateBuilder reads, so they
        // are the only sink that overrides those early reads. "__" maps to the ":" separator.
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", database.ConnectionString);
        Environment.SetEnvironmentVariable("Database__Provider", database.Provider);
        Environment.SetEnvironmentVariable("Admin__Email", AdminEmail);
        Environment.SetEnvironmentVariable("Admin__Password", AdminPassword);
        Environment.SetEnvironmentVariable("Identity__ExtraUserNameCharacters", ExtraUserNameCharacters);
        Environment.SetEnvironmentVariable("RateLimiting__LoginPermitLimit", loginPermitLimit.ToString(CultureInfo.InvariantCulture));
        Environment.SetEnvironmentVariable("RateLimiting__FormPermitLimit", formPermitLimit.ToString(CultureInfo.InvariantCulture));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Production so the real error/HSTS pipeline runs instead of the developer
        // exception page, closer to what actually ships.
        builder.UseEnvironment("Production");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Email);

            // Lets rate-limit tests simulate distinct client IPs (TestServer has none).
            services.AddSingleton<IStartupFilter, TestClientIpStartupFilter>();
        });
    }
}
