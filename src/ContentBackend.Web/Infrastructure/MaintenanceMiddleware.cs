using ContentBackend.Web.Services;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// When maintenance mode is on, public visitors get a holding page while
/// authenticated admins and the admin area keep working, so content can still be
/// prepared. Runs after authentication so the admin bypass is reliable.
/// </summary>
public sealed class MaintenanceMiddleware(RequestDelegate next)
{
    private static readonly string[] BypassPrefixes =
        ["/admin", "/css", "/js", "/img", "/media", "/lib", "/health", "/favicon"];

    public async Task InvokeAsync(HttpContext context)
    {
        if (!IsBypassed(context))
        {
            var settings = context.RequestServices.GetRequiredService<SiteSettingsService>();
            if (await settings.IsMaintenanceAsync(context.RequestAborted))
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.Headers["Retry-After"] = "3600";
                await context.Response.WriteAsync(await HtmlForAsync(context), context.RequestAborted);
                return;
            }
        }

        await next(context);
    }

    private static bool IsBypassed(HttpContext context)
    {
        // The admin role only, not "anyone signed in": maintenance mode exists to take the
        // site off the air, and a valid but unauthorised cookie must not get around it.
        if (context.User.IsInRole(Data.Roles.Admin))
        {
            return true;
        }

        var path = context.Request.Path.Value ?? "/";
        foreach (var prefix in BypassPrefixes)
        {
            if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The maintenance page in the visitor's language. The culture middleware runs
    /// before this one, so the language is already known here.</summary>
    private static async Task<string> HtmlForAsync(HttpContext context)
    {
        var settings = context.RequestServices.GetRequiredService<SiteSettingsService>();
        var brand = await settings.GetBrandAsync(context.RequestAborted);
        var culture = System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
        var (lang, line) = culture switch
        {
            "es" => ("es", "Estamos renovando nuestra web. Volvemos enseguida."),
            "tr" => ("tr", "Sitemizi yeniliyoruz. Birazdan buradayız."),
            "ar" => ("ar", "نعمل على تحديث موقعنا، وسنعود قريبًا."),
            _ => ("en", "We are updating our website. Back shortly."),
        };

        var rtl = Localization.SupportedCultures.IsRightToLeft(lang);
        var dir = rtl ? "rtl" : "ltr";
        var name = System.Net.WebUtility.HtmlEncode(brand.Name);
        var tagline = System.Net.WebUtility.HtmlEncode(brand.Tagline);

        // Arabic has no italic: a slanted tagline would be the browser faking it.
        var rtlCss = rtl ? ".tag{font-style:normal;} p{line-height:1.8;}" : string.Empty;

        return $$"""
            <!doctype html>
            <html lang="{{lang}}" dir="{{dir}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{name}}</title>
            <style>
            body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;text-align:center;
            background:#26292b;color:#eeeae2;font-family:Georgia,'Times New Roman',serif;padding:2rem;}
            h1{font-size:2.4rem;font-weight:500;margin:0 0 .6rem;}
            .tag{color:#c9a46a;font-style:italic;font-size:1.1rem;margin:0 0 1.6rem;}
            p{font-family:system-ui,-apple-system,sans-serif;color:rgba(238,234,226,.8);max-width:34ch;margin:0 auto;line-height:1.6;}
            {{rtlCss}}
            </style></head>
            <body><div><h1>{{name}}</h1><p class="tag">{{tagline}}</p>
            <p>{{line}}</p></div></body></html>
            """;
    }
}
