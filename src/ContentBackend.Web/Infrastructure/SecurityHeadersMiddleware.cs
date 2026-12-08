namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// Emits the site's security response headers on every response. Registered before
/// the static-file, page and maintenance middleware so it also covers static assets,
/// the health check, the 503 holding page and error pages. The headers are applied
/// from <see cref="HttpResponse.OnStarting(Func{object, Task}, object)"/> so they
/// survive the exception handler clearing and re-executing the response.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    // All executable assets are same-origin. style-src keeps 'unsafe-inline' because
    // data-driven background-image attributes cannot be hashed; script injection, the
    // dangerous vector, stays blocked.
    private const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "base-uri 'self'; " +
        "object-src 'none'; " +
        "frame-ancestors 'none'; " +
        "frame-src 'none'; " +
        "form-action 'self'; " +
        "connect-src 'self'; " +
        "img-src 'self' data:; " +
        "font-src 'self'; " +
        "style-src 'self' 'unsafe-inline'; " +
        "script-src 'self'";

    private const string PermissionsPolicy =
        "accelerometer=(), autoplay=(), camera=(), display-capture=(), " +
        "encrypted-media=(), fullscreen=(self), geolocation=(), gyroscope=(), " +
        "magnetometer=(), microphone=(), midi=(), payment=(), usb=()";

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            ApplyHeaders((HttpContext)state);
            return Task.CompletedTask;
        }, context);

        return next(context);
    }

    private static void ApplyHeaders(HttpContext context)
    {
        var headers = context.Response.Headers;

        // Only send upgrade-insecure-requests over HTTPS (production, behind a reverse proxy):
        // on local plain HTTP it would upgrade same-origin assets to https and break dev.
        headers["Content-Security-Policy"] = context.Request.IsHttps
            ? ContentSecurityPolicy + "; upgrade-insecure-requests"
            : ContentSecurityPolicy;

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Permissions-Policy"] = PermissionsPolicy;

        // Turn the legacy XSS auditor off: the CSP replaces it, and the auditor has
        // known bypasses and can itself introduce vulnerabilities.
        headers["X-XSS-Protection"] = "0";
    }
}
