using Microsoft.AspNetCore.Mvc.Rendering;

namespace ContentBackend.Web.Infrastructure.Localization;

/// <summary>
/// Builds internal links that preserve the visitor's culture. Views call
/// <c>Html.Local("/products")</c>; on the default root it returns "/products",
/// under Spanish it returns "/es/products". Static assets keep using plain
/// root-relative paths so they are never duplicated per culture.
/// </summary>
public static class CultureUrl
{
    public static string Local(this IHtmlHelper html, string path) =>
        SupportedCultures.BuildPath(CultureContext.Current(html.ViewContext.HttpContext), path);
}
