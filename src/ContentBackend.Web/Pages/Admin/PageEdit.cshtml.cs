using System.ComponentModel.DataAnnotations;
using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class PageEditModel(ApplicationDbContext db, MediaService media, MediaLibraryService library) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsNew => Input.Id == 0;

    public IReadOnlyList<MediaFile> MediaLibrary { get; private set; } = [];

    /// <summary>
    /// The slug and publish state as they are SAVED, for the "open the page" link.
    ///
    /// Reading the posted form instead would make a form that came back with a validation
    /// error point at whatever the editor had just typed: an address that does not exist
    /// yet, or one that answers 404 because the record still carries the old slug. Null
    /// means there is nothing safe to link to and the link is not shown.
    /// </summary>
    public string? SavedSlug { get; private set; }

    public bool SavedIsPublished { get; private set; }

    private async Task LoadSavedAsync(int id, CancellationToken cancellationToken)
    {
        var saved = await db.ContentPages.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new { p.Slug, p.IsPublished })
            .FirstOrDefaultAsync(cancellationToken);
        SavedSlug = saved?.Slug;
        SavedIsPublished = saved?.IsPublished ?? false;
    }

    public async Task<IActionResult> OnGetAsync(int? id, CancellationToken cancellationToken)
    {
        await LoadLibraryAsync(cancellationToken);
        if (id is > 0) { await LoadSavedAsync(id.Value, cancellationToken); }

        if (id is int pageId)
        {
            var page = await db.ContentPages.FindAsync([pageId], cancellationToken);
            if (page is null)
            {
                return NotFound();
            }

            Input = new InputModel
            {
                Id = page.Id, Title = page.Title, Slug = page.Slug,
                Lead = page.Lead, Body = page.Body, Image = page.Image, IsPublished = page.IsPublished,
                Template = page.Template,
                // Normalised on the way in, not just on the way out: a row holding "" matches
                // no <option>, so the select would fall back to its first entry and an
                // untouched save would quietly move the page to the menu.
                Placement = PagePlacements.Normalize(page.Placement), NavOrder = page.NavOrder,
                Eyebrow = page.Eyebrow, Specs = page.Specs, Banner = page.Banner,
                ImageAlt = page.ImageAlt, BannerAlt = page.BannerAlt,
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await LoadLibraryAsync(cancellationToken);
        if (Input.Id > 0) { await LoadSavedAsync(Input.Id, cancellationToken); }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var template = PageTemplates.Of(Input.Template);

        // Hiding a field with CSS does not stop it being posted, and an empty image is not
        // a quiet failure here: an empty wide band is a large void, an empty split figure
        // leaves half the page blank, and an empty comparison draws a handle that drags
        // nothing. So the layout's own requirement is checked on the server.
        if (template.CoverRequired && string.IsNullOrWhiteSpace(Input.Image))
        {
            ModelState.AddModelError("Input.Image",
                "This layout requires a cover image; without it part of the page stays empty.");
        }

        if (template.BannerRequired && string.IsNullOrWhiteSpace(Input.Banner))
        {
            ModelState.AddModelError("Input.Banner",
                "This layout requires a second image; the comparison needs two.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var slug = Slug.From(string.IsNullOrWhiteSpace(Input.Slug) ? Input.Title! : Input.Slug);
        if (await db.ContentPages.AnyAsync(p => p.Slug == slug && p.Id != Input.Id, cancellationToken))
        {
            ModelState.AddModelError("Input.Slug", "This slug is already in use.");
            return Page();
        }

        ContentBackend.Web.Data.Page page;
        if (Input.Id == 0)
        {
            page = new ContentBackend.Web.Data.Page { CreatedAt = DateTimeOffset.UtcNow };
            db.ContentPages.Add(page);
        }
        else
        {
            var existing = await db.ContentPages.FindAsync([Input.Id], cancellationToken);
            if (existing is null)
            {
                // Someone deleted this row while the form was open. Throwing here would give a
                // 500 and lose everything the editor had typed. The page comes back with their
                // text intact instead, as a new record, so nothing written is thrown away.
                // Clearing Input.Id is not enough on its own: the tag helper behind
                // <input type="hidden" asp-for="Input.Id" /> reads ModelState before the
                // model, so the posted id would be rendered back into the hidden field and
                // the next save would land in this same branch forever. Removing the entry
                // makes the helper fall back to the model and emit 0, so the second save
                // really does insert a new record.
                ModelState.AddModelError(string.Empty,
                    "This page no longer exists, someone else may have deleted it. What you "
                    + "typed is still here: if you press Save again, the same text is added as "
                    + "a new page and nothing is lost.");
                Input.Id = 0;
                ModelState.Remove($"{nameof(Input)}.{nameof(InputModel.Id)}");
                return Page();
            }

            page = existing;
        }

        page.Title = Input.Title!.Trim();
        page.Slug = slug;
        page.Lead = Input.Lead?.Trim() ?? string.Empty;
        page.Body = Input.Body?.Trim() ?? string.Empty;
        page.Image = string.IsNullOrWhiteSpace(Input.Image) ? null : Input.Image.Trim();
        page.Eyebrow = Input.Eyebrow?.Trim() ?? string.Empty;
        page.Specs = Input.Specs?.Trim() ?? string.Empty;
        page.ImageAlt = Input.ImageAlt?.Trim() ?? string.Empty;
        page.BannerAlt = Input.BannerAlt?.Trim() ?? string.Empty;
        page.Banner = string.IsNullOrWhiteSpace(Input.Banner) ? null : Input.Banner.Trim();
        page.Template = template.Value;
        page.Placement = PagePlacements.Normalize(Input.Placement);
        page.NavOrder = Input.NavOrder;
        page.IsPublished = Input.IsPublished;
        page.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage("/Admin/Pages");
    }

    public async Task<IActionResult> OnPostUploadImageAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        var (ok, error, saved) = await media.SaveAsync(file, cancellationToken);
        if (!ok || saved is null)
        {
            return new JsonResult(new { ok = false, error }) { StatusCode = 400 };
        }

        return new JsonResult(new { ok = true, url = saved.Url, name = saved.OriginalName });
    }

    private async Task LoadLibraryAsync(CancellationToken cancellationToken)
        // Uploads AND the images that ship with the site, so the site's own pictures can be
        // picked and not just typed by hand.
        => MediaLibrary = await library.ListAsync(cancellationToken);

    public sealed class InputModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "The title is required.")]
        [Display(Name = "Title")]
        public string? Title { get; set; }

        [Display(Name = "Slug")]
        public string? Slug { get; set; }

        [Display(Name = "Lead")]
        public string? Lead { get; set; }

        [Display(Name = "Body")]
        public string? Body { get; set; }

        [Display(Name = "Cover image")]
        public string? Image { get; set; }

        [Display(Name = "Page template")]
        public string Template { get; set; } = PageTemplates.Standard;

        [Display(Name = "Eyebrow")]
        public string? Eyebrow { get; set; }

        [Display(Name = "Facts lines")]
        public string? Specs { get; set; }

        [Display(Name = "Second image")]
        public string? Banner { get; set; }

        [Display(Name = "Cover image alt text")]
        public string? ImageAlt { get; set; }

        [Display(Name = "Second image alt text")]
        public string? BannerAlt { get; set; }

        /// <summary>Where the published page is linked from. See <see cref="PagePlacements"/>.</summary>
        [Display(Name = "Where it appears on the site")]
        public string Placement { get; set; } = PagePlacements.Footer;

        [Display(Name = "Menu order")]
        [Range(0, 999, ErrorMessage = "The order must be between 0 and 999.")]
        public int NavOrder { get; set; }

        [Display(Name = "Published")]
        public bool IsPublished { get; set; }
    }
}
