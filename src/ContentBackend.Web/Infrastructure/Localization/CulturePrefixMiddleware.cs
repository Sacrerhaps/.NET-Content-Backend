using System.Globalization;

namespace ContentBackend.Web.Infrastructure.Localization;

/// <summary>
/// Resolves the active culture from the first path segment. A recognised prefix
/// (/es, /tr, /ar) is moved onto <see cref="HttpRequest.PathBase"/> and stripped
/// from the path, so endpoint routing only ever sees culture-agnostic paths and
/// generated links automatically keep the visitor's culture. The default
/// language (English) has no prefix, so the root path is served as-is.
/// </summary>
public sealed class CulturePrefixMiddleware(RequestDelegate next)
{
    public const string CultureItemKey = "content-backend.culture";

    public async Task InvokeAsync(HttpContext context)
    {
        var culture = ResolveCulture(context);

        var cultureInfo = SupportedCultures.GetCultureInfo(culture);
        CultureInfo.CurrentCulture = cultureInfo;
        CultureInfo.CurrentUICulture = cultureInfo;
        context.Items[CultureItemKey] = culture;

        await next(context);
    }

    /// <summary>
    /// The culture for this request, moving a recognised prefix onto PathBase as a
    /// side effect.
    /// </summary>
    private static string ResolveCulture(HttpContext context)
    {
        // Both error handlers rewrite the path to /error and re-run the pipeline from
        // above this middleware, so by the second pass the prefix that carried the
        // culture is gone and re-reading the path would resolve the default: a Turkish
        // visitor's 404 would come back in English. Reuse what the first pass resolved
        // instead. PathBase already holds the prefix, so it must not be added again
        // either, which is the other reason this returns early.
        if (context.Items.TryGetValue(CultureItemKey, out var resolved) && resolved is string firstPass)
        {
            return firstPass;
        }

        var path = context.Request.Path;
        if (path.HasValue && TryTakeCulturePrefix(path.Value, out var prefixed, out var remainder))
        {
            context.Request.PathBase = context.Request.PathBase.Add("/" + prefixed);
            context.Request.Path = remainder;
            return prefixed;
        }

        return SupportedCultures.Default;
    }

    private static bool TryTakeCulturePrefix(string path, out string culture, out string remainder)
    {
        culture = SupportedCultures.Default;
        remainder = path;

        var segmentEnd = path.IndexOf('/', 1);
        var firstSegment = segmentEnd < 0 ? path[1..] : path[1..segmentEnd];

        if (!SupportedCultures.IsPrefixed(firstSegment))
        {
            return false;
        }

        culture = firstSegment.ToLowerInvariant();
        remainder = segmentEnd < 0 ? "/" : path[segmentEnd..];
        return true;
    }
}

/// <summary>Reads the culture resolved by <see cref="CulturePrefixMiddleware"/> for the current request.</summary>
public static class CultureContext
{
    public static string Current(HttpContext context) =>
        context.Items.TryGetValue(CulturePrefixMiddleware.CultureItemKey, out var value) && value is string culture
            ? culture
            : SupportedCultures.Default;
}
