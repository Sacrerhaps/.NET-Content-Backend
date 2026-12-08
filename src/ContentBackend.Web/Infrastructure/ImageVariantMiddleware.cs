using System.Globalization;
using Microsoft.Net.Http.Headers;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// Answers "/img/x.jpg?w=800" with the light AVIF copy of x.jpg when the browser accepts
/// AVIF, and with the original otherwise, by pointing the request at the copy before the
/// static files handler sees it. A plain "/img/x.jpg" (backgrounds, share cards, the
/// panel) is never touched: full-size AVIF measured no smaller than the JPEG.
/// </summary>
public sealed class ImageVariantMiddleware(RequestDelegate next, ImageVariants variants)
{
    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var path = request.Path.Value;
        if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
            && request.Query.ContainsKey("w")
            && variants.TryGet(path, out _))
        {
            // One URL, two possible bodies: caches must keep them apart by Accept.
            context.Response.Headers.Append(HeaderNames.Vary, HeaderNames.Accept);
            if (int.TryParse(request.Query["w"], NumberStyles.None, CultureInfo.InvariantCulture, out var width)
                && request.Headers.Accept.ToString().Contains("image/avif", StringComparison.OrdinalIgnoreCase)
                && variants.CopyFor(path!, width) is { } copy)
            {
                request.Path = copy;
                request.QueryString = QueryString.Empty;
            }
        }

        return next(context);
    }
}
