using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class MediaModel(ApplicationDbContext db, MediaService media, MediaLibraryService library, SiteSettingsService settings) : PageModel
{
    /// <summary>Files uploaded from the panel: these can be deleted.</summary>
    public IReadOnlyList<MediaFile> Items { get; private set; } = [];

    /// <summary>
    /// The photographs that ship with the site (wwwroot/img): the ones the products and
    /// fixed pages use out of the box. Listed so the editor sees every picture on
    /// the site in one place, with where it is used; they cannot be deleted from here.
    /// </summary>
    public IReadOnlyList<MediaFile> SiteImages { get; private set; } = [];

    /// <summary>Where each media URL is still referenced, keyed by URL.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Usage { get; private set; } =
        new Dictionary<string, IReadOnlyList<string>>();

    [BindProperty]
    public IFormFile? Upload { get; set; }

    public string? Error { get; private set; }

    [TempData]
    public string? Notice { get; set; }

    /// <summary>
    /// The file whose delete was just refused, carried across the redirect. Only the id
    /// travels: the name and the usage list are read again on the next GET, so the warning
    /// can never show a list that has since changed.
    /// </summary>
    [TempData]
    public int? PendingDeleteId { get; set; }

    public MediaFile? PendingDelete { get; private set; }

    public IReadOnlyList<string> PendingDeleteUsage { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Items = await db.Media.OrderByDescending(m => m.CreatedAt).ToListAsync(cancellationToken);
        SiteImages = [.. (await library.ListAsync(cancellationToken)).Where(m => m.Id < 0)];
        Usage = await BuildUsageAsync([.. Items.Select(m => m.Url), .. SiteImages.Select(m => m.Url)], cancellationToken);
        ResolvePendingDelete();
    }

    /// <summary>
    /// The warning only stands while the file is still in use. If the references were removed
    /// meanwhile, the next "Delete" is an ordinary one-click delete and there is nothing to warn
    /// about, so the block disappears instead of offering a force that is no longer needed.
    /// </summary>
    private void ResolvePendingDelete()
    {
        if (PendingDeleteId is not int id)
        {
            return;
        }

        var file = Items.FirstOrDefault(m => m.Id == id);
        if (file is null || !Usage.TryGetValue(file.Url, out var where) || where.Count == 0)
        {
            return;
        }

        PendingDelete = file;
        PendingDeleteUsage = where;
    }

    /// <summary>
    /// Every place a media URL can still be pointed at, so deleting the file cannot quietly
    /// blank a published page.
    ///
    /// The references are plain strings, not foreign keys: a cover is a path column and a
    /// body carries "[image: /media/x.jpg]" inside free text, so nothing in the schema
    /// stops a delete.
    /// </summary>
    private async Task<Dictionary<string, IReadOnlyList<string>>> BuildUsageAsync(
        List<string> urls, CancellationToken cancellationToken)
    {
        var usage = urls.ToDictionary(u => u, _ => new List<string>(), StringComparer.Ordinal);
        if (urls.Count == 0)
        {
            return usage.ToDictionary(k => k.Key, k => (IReadOnlyList<string>)k.Value, StringComparer.Ordinal);
        }

        void Note(string? haystack, string where)
        {
            if (string.IsNullOrEmpty(haystack))
            {
                return;
            }

            foreach (var url in urls)
            {
                if (haystack.Contains(url, StringComparison.Ordinal) && !usage[url].Contains(where))
                {
                    usage[url].Add(where);
                }
            }
        }

        foreach (var x in await db.Products.Select(p => new { p.Name, p.Image, p.Banner, p.Description }).ToListAsync(cancellationToken))
        {
            Note(x.Image, $"Product: {x.Name}");
            Note(x.Banner, $"Product: {x.Name}");
            Note(x.Description, $"Product: {x.Name}");
        }

        foreach (var x in await db.ContentPages.Select(p => new { p.Title, p.Image, p.Banner, p.Body }).ToListAsync(cancellationToken))
        {
            Note(x.Image, $"Page: {x.Title}");
            Note(x.Banner, $"Page: {x.Title}");
            Note(x.Body, $"Page: {x.Title}");
        }

        // Fixed-page pictures: the saved value where the editor changed one, otherwise the
        // default the page is built with. Counting only saved rows called every default
        // photograph "unused" while the home page was showing it.
        var saved = await db.SectionContents.Select(s => new { s.PageKey, s.SlotKey, s.Culture, s.Value }).ToListAsync(cancellationToken);
        foreach (var page in SectionSlots.Pages)
        {
            foreach (var slot in page.Slots)
            {
                if (slot.Kind != SlotKind.Image)
                {
                    continue;
                }

                var row = saved.FirstOrDefault(s => s.PageKey == page.Key && s.SlotKey == slot.Key && string.IsNullOrEmpty(s.Culture));
                Note(row?.Value ?? slot.DefaultFor(string.Empty), $"Page content: {page.Title} · {slot.Label}");
            }
        }

        var brand = await settings.GetBrandAsync(cancellationToken);
        Note(brand.LogoLight, "Settings: logo for dark backgrounds");
        Note(brand.LogoDark, "Settings: logo for light backgrounds");

        foreach (var x in await db.Translations.Select(t => new { t.EntityType, t.EntityId, t.Culture, t.Value }).ToListAsync(cancellationToken))
        {
            Note(x.Value, $"Translation: {x.EntityType} #{x.EntityId} ({x.Culture})");
        }

        return usage.ToDictionary(k => k.Key, k => (IReadOnlyList<string>)k.Value, StringComparer.Ordinal);
    }

    public async Task<IActionResult> OnPostUploadAsync(CancellationToken cancellationToken)
    {
        var (ok, error, _) = await media.SaveAsync(Upload, cancellationToken);
        if (!ok)
        {
            Error = error;
            await OnGetAsync(cancellationToken);
            return Page();
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id, bool force, CancellationToken cancellationToken)
    {
        var file = await db.Media.FindAsync([id], cancellationToken);
        if (file is null)
        {
            return RedirectToPage();
        }

        // Deleting a file that a page still points at leaves a published image answering
        // 404, and nothing on the site says so. The delete is still available, but only
        // after the panel has named what would break, so the force lives inside that
        // warning instead of sitting next to the plain "Delete" button.
        if (!force)
        {
            var usage = await BuildUsageAsync([file.Url], cancellationToken);
            if (usage[file.Url].Count > 0)
            {
                PendingDeleteId = file.Id;

                // The grid can be long, so send the browser to the warning itself.
                return RedirectToPage(pageName: null, pageHandler: null, routeValues: null, fragment: "delete-warning");
            }
        }

        await media.DeleteAsync(id, cancellationToken);
        if (force)
        {
            Notice = $"\"{file.OriginalName}\" was deleted. You need to update the places that used it by hand.";
        }

        return RedirectToPage();
    }
}
