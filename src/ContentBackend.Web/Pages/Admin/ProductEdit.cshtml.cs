using System.ComponentModel.DataAnnotations;
using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class ProductEditModel(ApplicationDbContext db, MediaService media, MediaLibraryService library) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool IsNew => Input.Id == 0;

    /// <summary>Recent uploads, shown as a pick-from-library grid on the image field.</summary>
    public IReadOnlyList<MediaFile> MediaLibrary { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(int? id, CancellationToken cancellationToken)
    {
        await LoadLibraryAsync(cancellationToken);

        if (id is int productId)
        {
            var product = await db.Products.FindAsync([productId], cancellationToken);
            if (product is null)
            {
                return NotFound();
            }

            Input = new InputModel
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug,
                Category = product.Category,
                Tagline = product.Tagline,
                Description = product.Description,
                Image = product.Image,
                Banner = product.Banner,
                DetailImage = product.DetailImage,
                Facts = product.Facts,
                SortOrder = product.SortOrder,
                IsPublished = product.IsPublished,
            };
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await LoadLibraryAsync(cancellationToken);

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var slug = Slug.From(string.IsNullOrWhiteSpace(Input.Slug) ? Input.Name! : Input.Slug);
        if (await db.Products.AnyAsync(p => p.Slug == slug && p.Id != Input.Id, cancellationToken))
        {
            ModelState.AddModelError("Input.Slug", "This slug is already in use.");
            return Page();
        }

        Product product;
        if (Input.Id == 0)
        {
            product = new Product();
            db.Products.Add(product);
        }
        else
        {
            var existing = await db.Products.FindAsync([Input.Id], cancellationToken);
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
                    "This product no longer exists, someone else may have deleted it. What you "
                    + "typed is still here: if you press Save again, the same text is added as "
                    + "a new product and nothing is lost.");
                Input.Id = 0;
                ModelState.Remove($"{nameof(Input)}.{nameof(InputModel.Id)}");
                return Page();
            }

            product = existing;
        }

        product.Name = Input.Name!.Trim();
        product.Slug = slug;
        product.Category = Input.Category?.Trim() ?? string.Empty;
        product.Tagline = Input.Tagline?.Trim() ?? string.Empty;
        product.Description = Input.Description?.Trim() ?? string.Empty;
        product.Image = string.IsNullOrWhiteSpace(Input.Image) ? null : Input.Image.Trim();
        product.Banner = string.IsNullOrWhiteSpace(Input.Banner) ? null : Input.Banner.Trim();
        product.DetailImage = string.IsNullOrWhiteSpace(Input.DetailImage) ? null : Input.DetailImage.Trim();
        product.Facts = Input.Facts?.Trim() ?? string.Empty;
        product.SortOrder = Input.SortOrder;
        product.IsPublished = Input.IsPublished;

        await db.SaveChangesAsync(cancellationToken);
        return RedirectToPage("/Admin/Products");
    }

    /// <summary>Inline upload from the editor: stores the file via the media library
    /// and returns its URL as JSON so the image field can fill itself without a full
    /// page reload. Antiforgery is enforced (token sent in the form body).</summary>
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

        [Required(ErrorMessage = "The name is required.")]
        [Display(Name = "Name")]
        public string? Name { get; set; }

        [Display(Name = "Slug")]
        public string? Slug { get; set; }

        [Display(Name = "Category")]
        public string? Category { get; set; }

        [Display(Name = "Tagline")]
        public string? Tagline { get; set; }

        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Display(Name = "Image")]
        public string? Image { get; set; }

        [Display(Name = "Banner image")]
        public string? Banner { get; set; }

        [Display(Name = "Product page image")]
        public string? DetailImage { get; set; }

        [Display(Name = "Facts (one per line: Label: Value)")]
        public string? Facts { get; set; }

        [Display(Name = "Order")]
        [Required(ErrorMessage = "The order must be a number and cannot be empty.")]
        public int SortOrder { get; set; }

        [Display(Name = "Published")]
        public bool IsPublished { get; set; } = true;
    }
}
