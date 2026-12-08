using ContentBackend.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class IndexModel(ApplicationDbContext db) : PageModel
{
    public int TotalMessages { get; private set; }
    public int UnreadMessages { get; private set; }
    public int ProductCount { get; private set; }
    public int PageCount { get; private set; }
    public IReadOnlyList<FormSubmission> RecentMessages { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        TotalMessages = await db.FormSubmissions.CountAsync(cancellationToken);
        UnreadMessages = await db.FormSubmissions.CountAsync(s => !s.IsRead, cancellationToken);
        ProductCount = await db.Products.CountAsync(cancellationToken);
        PageCount = await db.ContentPages.CountAsync(cancellationToken);
        RecentMessages = await db.FormSubmissions
            .OrderByDescending(s => s.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);
    }
}
