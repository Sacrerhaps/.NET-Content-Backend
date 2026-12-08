using ContentBackend.Web.Data;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// Which of the site's own pages an editor may take offline, and which page a request
/// belongs to. The site's pages cannot be deleted (their structure is code, see
/// <see cref="SectionSlots"/>), but an owner may not want one of them shown yet. Hiding is
/// the reversible answer: visitors get a 404 and every link to the page disappears (menu,
/// footer, buttons, sitemap); a logged-in admin can still open it to prepare it.
/// </summary>
public static class SitePageVisibility
{
    /// <summary>
    /// The pages that may be hidden, in menu order. The home page is the site's front door
    /// and always stays up.
    /// </summary>
    public static readonly IReadOnlyList<string> Hideable = ["products", "about", "contact"];

    public static bool CanHide(string pageKey) => Hideable.Contains(pageKey, StringComparer.Ordinal);

    /// <summary>The public path of a page, "/about" for "about".</summary>
    public static string PathOf(string pageKey) => SectionSlots.Pages.First(p => p.Key == pageKey).Url;

    /// <summary>
    /// The hideable page a culture-agnostic path belongs to, or null. Product pages
    /// (/products/stoneware-mug) belong to the products page: hiding it hides them too, or
    /// they would be reachable from nowhere but search results.
    /// </summary>
    public static string? PageForPath(string path)
    {
        var trimmed = path.Length > 1 ? path.TrimEnd('/') : path;
        foreach (var key in Hideable)
        {
            var url = PathOf(key);
            if (string.Equals(trimmed, url, StringComparison.OrdinalIgnoreCase)
                || (key == "products" && trimmed.StartsWith(url + "/", StringComparison.OrdinalIgnoreCase)))
            {
                return key;
            }
        }

        return null;
    }
}
