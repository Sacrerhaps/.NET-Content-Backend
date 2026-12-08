using ContentBackend.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class PagesModel(ApplicationDbContext db, Services.SiteSettingsService settings) : PageModel
{
    /// <summary>
    /// Scheme and host of this request, for printing a page's real public address.
    ///
    /// Built here rather than in the view: in an @page view Context is not in scope
    /// (CS0103).
    /// </summary>
    public string BaseUrl => $"{Request.Scheme}://{Request.Host}";

    /// <summary>
    /// How many published pages the site footer lists (_Layout.cshtml). Kept here so the
    /// list can tell the editor when a published page is past the cap instead of leaving it
    /// linked from nowhere, and so the two places cannot drift apart.
    /// </summary>
    public const int FooterLinkLimit = 24;

    /// <summary>One row of the list. The full entity carries Body, which this screen never
    /// prints, so the list reads only what it shows.</summary>
    public sealed record Row(int Id, string Slug, string Title, bool IsPublished, string Placement);

    public IReadOnlyList<Row> Pages { get; private set; } = [];

    /// <summary>The site's own pages that are hidden from visitors (Infrastructure.SitePageVisibility).</summary>
    public IReadOnlySet<string> HiddenSitePages { get; private set; } = new HashSet<string>();

    /// <summary>Published pages that fall outside <see cref="FooterLinkLimit"/>, i.e. the
    /// ones the footer will not link. Zero in practice; shown so it is never a surprise.</summary>
    public int BeyondFooterLimit { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Pages = await db.ContentPages
            .AsNoTracking()
            .OrderBy(p => p.Title)
            .Select(p => new Row(p.Id, p.Slug, p.Title, p.IsPublished, p.Placement))
            .ToListAsync(cancellationToken);

        BeyondFooterLimit = Math.Max(0, Pages.Count(p => p.IsPublished) - FooterLinkLimit);
        HiddenSitePages = await settings.HiddenPagesAsync(cancellationToken);
    }

    /// <summary>
    /// Hides one of the site's own pages from visitors, or brings it back. Only the pages
    /// <see cref="Infrastructure.SitePageVisibility.Hideable"/> lists; anything else (the home
    /// page, a forged key) is ignored.
    /// </summary>
    public async Task<IActionResult> OnPostToggleSitePageAsync(string key, CancellationToken cancellationToken)
    {
        if (Infrastructure.SitePageVisibility.CanHide(key))
        {
            var settingKey = SettingKeys.PageHidden(key);
            var setting = await db.SiteSettings.FindAsync([settingKey], cancellationToken);
            var hidden = string.Equals(setting?.Value, "on", StringComparison.OrdinalIgnoreCase);
            if (setting is null)
            {
                db.SiteSettings.Add(new SiteSetting { Key = settingKey, Value = "on" });
            }
            else
            {
                setting.Value = hidden ? "off" : "on";
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostTogglePublishAsync(int id, CancellationToken cancellationToken)
    {
        var page = await db.ContentPages.FindAsync([id], cancellationToken);
        if (page is not null)
        {
            page.IsPublished = !page.IsPublished;
            page.UpdatedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, CancellationToken cancellationToken)
    {
        var page = await db.ContentPages.FindAsync([id], cancellationToken);
        if (page is not null)
        {
            db.ContentPages.Remove(page);
            await db.SaveChangesAsync(cancellationToken);
        }

        return RedirectToPage();
    }
}
