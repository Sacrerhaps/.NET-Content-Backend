using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages;

public sealed class IndexModel(ApplicationDbContext db, SiteSettingsService settings) : PageModel
{
    public IReadOnlyList<Product> Featured { get; private set; } = [];

    /// <summary>True when the Products page is hidden in the panel, so the home page stops
    /// linking to it and stops listing its products.</summary>
    public bool ProductsHidden { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        ProductsHidden = (await settings.HiddenPagesAsync(cancellationToken)).Contains("products");
        if (ProductsHidden)
        {
            return;
        }

        Featured = await db.Products.AsNoTracking()
            .Where(p => p.IsPublished)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Take(3)
            .ToListAsync(cancellationToken);
    }
}
