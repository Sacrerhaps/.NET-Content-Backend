using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages;

public sealed class ProductDetailModel(ApplicationDbContext db, SectionContentService slots) : PageModel
{
    public Product Product { get; private set; } = null!;

    /// <summary>The label of the link to the contact page, from the contact page's own slots.</summary>
    public string AskLabel { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(string slug, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Slug == slug && p.IsPublished, cancellationToken);
        if (product is null)
        {
            return NotFound();
        }

        Product = product;
        AskLabel = await slots.TextAsync("contact", "form.quote.title", cancellationToken);
        return Page();
    }
}
