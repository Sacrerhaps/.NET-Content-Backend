using System.Security;
using System.Text;
using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using ContentBackend.Web.Infrastructure.Localization;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Infrastructure;

/// <summary>robots.txt and a multilingual sitemap (every published culture: the default one, and any other once its copy is in).</summary>
public static class SeoEndpoints
{
    private static readonly string[] StaticPaths =
        ["/", "/about", "/products", "/contact"];

    public static void MapSeo(this WebApplication app)
    {
        app.MapGet("/robots.txt", (HttpContext ctx) =>
            Results.Text($"User-agent: *\nAllow: /\nDisallow: /admin\n\nSitemap: {BaseUrl(ctx)}/sitemap.xml\n", "text/plain"));

        app.MapGet("/sitemap.xml", async (ApplicationDbContext db, SiteSettingsService settings, HttpContext ctx, CancellationToken ct) =>
        {
            var baseUrl = BaseUrl(ctx);
            // A language is left out until its copy is complete (LanguageCoverage).
            var cultures = await settings.PublishedCulturesAsync(ct);
            // A page the panel has hidden is a 404 to crawlers; it, and with the range its
            // products, stay out of the sitemap.
            var hidden = await settings.HiddenPagesAsync(ct);
            var paths = StaticPaths.Where(p => SitePageVisibility.PageForPath(p) is not { } page || !hidden.Contains(page)).ToList();
            if (!hidden.Contains("products"))
            {
                paths.AddRange((await db.Products.Where(p => p.IsPublished).Select(p => p.Slug).ToListAsync(ct)).Select(s => $"/products/{s}"));
            }
            paths.AddRange((await db.ContentPages.Where(p => p.IsPublished).Select(p => p.Slug).ToListAsync(ct)).Select(s => $"/p/{s}"));

            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\" xmlns:xhtml=\"http://www.w3.org/1999/xhtml\">\n");
            foreach (var path in paths)
            {
                foreach (var culture in cultures)
                {
                    sb.Append("<url><loc>").Append(Esc(baseUrl + SupportedCultures.BuildPath(culture, path))).Append("</loc>");
                    foreach (var alt in cultures)
                    {
                        sb.Append("<xhtml:link rel=\"alternate\" hreflang=\"").Append(alt)
                          .Append("\" href=\"").Append(Esc(baseUrl + SupportedCultures.BuildPath(alt, path))).Append("\"/>");
                    }

                    // The same x-default the layout's <head> declares: the default language, the root.
                    sb.Append("<xhtml:link rel=\"alternate\" hreflang=\"x-default\" href=\"")
                      .Append(Esc(baseUrl + SupportedCultures.BuildPath(SupportedCultures.Default, path))).Append("\"/>");

                    sb.Append("</url>\n");
                }
            }

            sb.Append("</urlset>");
            return Results.Text(sb.ToString(), "application/xml");
        });
    }

    private static string BaseUrl(HttpContext ctx) => $"{ctx.Request.Scheme}://{ctx.Request.Host}";

    private static string Esc(string? value) => SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;
}
