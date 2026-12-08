using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>
/// Test-only: lets a request declare the client IP the rate limiter should partition
/// on, via the <c>X-Test-Client-Ip</c> header. Prepended ahead of the app pipeline so
/// it runs before UseRateLimiter, which keys on <c>Connection.RemoteIpAddress</c>
/// (null under TestServer). Inert when the header is absent, so it is harmless to
/// register on every test factory.
/// </summary>
public sealed class TestClientIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(Header, out var value) &&
                IPAddress.TryParse(value.ToString(), out var ip))
            {
                context.Connection.RemoteIpAddress = ip;
            }

            await nextMiddleware();
        });

        next(app);
    };
}
