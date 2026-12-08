using ContentBackend.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages;

/// <summary>A page created in the panel, served at /p/{slug} while it is published.</summary>
public sealed class ContentPageModel(ApplicationDbContext db) : PageModel
{
    public ContentBackend.Web.Data.Page ContentPage { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        var page = await db.ContentPages.FirstOrDefaultAsync(p => p.Slug == slug && p.IsPublished, cancellationToken);
        if (page is null)
        {
            return NotFound();
        }

        ContentPage = page;
        return Page();
    }
}
