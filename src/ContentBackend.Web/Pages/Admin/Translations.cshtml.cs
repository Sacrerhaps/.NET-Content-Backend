using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class TranslationsModel(ApplicationDbContext db) : PageModel
{
    // Translatable field count per content type, so each row can show x/y progress.
    //
    // A page is not in this table: how many fields it offers depends on the layout it was
    // given, so the number comes from PageTemplates instead. A fixed 3 here would have read
    // "3/3, done" on a layout that offers seven.
    private static readonly Dictionary<string, int> FieldCount = new()
    {
        [ContentTypes.Product] = 5,  // Name, Category, Tagline, Description, Facts
    };

    public sealed record CultureStatus(string Culture, int Filled, int Total);
    public sealed record Item(string Type, int Id, string Label, IReadOnlyList<CultureStatus> Cultures);

    public IReadOnlyList<(string Title, string Empty, IReadOnlyList<Item> Items)> Groups { get; private set; } = [];

    public IReadOnlyList<string> Cultures { get; } = SupportedCultures.All
        .Where(c => !string.Equals(c, SupportedCultures.Default, StringComparison.OrdinalIgnoreCase))
        .ToList();

    /// <summary>When true, only show items that still have at least one untranslated field.</summary>
    [BindProperty(SupportsGet = true)]
    public bool MissingOnly { get; set; }

    public bool AllEmpty { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        // One grouped query: how many non-blank translated fields each (type, id, culture) has.
        var filled = (await db.Translations
            .Where(t => t.Value != null && t.Value != "")
            .GroupBy(t => new { t.EntityType, t.EntityId, t.Culture })
            .Select(g => new { g.Key.EntityType, g.Key.EntityId, g.Key.Culture, Count = g.Count() })
            .ToListAsync(cancellationToken))
            .ToDictionary(x => (x.EntityType, x.EntityId, x.Culture), x => x.Count);

        // Only what is on the site: an unpublished product needs no translation, and listing
        // it would read as work left.
        var products = (await db.Products.Where(p => p.IsPublished).OrderBy(p => p.SortOrder).Select(p => new { p.Id, p.Name }).ToListAsync(cancellationToken))
            .Select(x => BuildItem(ContentTypes.Product, x.Id, x.Name, filled)).ToList();
        // A page is counted against the fields ITS layout offers, and only rows for those
        // field names count as filled. Counting raw rows instead would let a page that
        // changed layout keep credit for a field it no longer has, and read as finished.
        var pageFields = (await db.Translations
            .Where(t => t.EntityType == ContentTypes.Page && t.Value != null && t.Value != "")
            .Select(t => new { t.EntityId, t.Culture, t.Field })
            .ToListAsync(cancellationToken))
            .GroupBy(x => (x.EntityId, x.Culture))
            .ToDictionary(g => g.Key, g => g.Select(x => x.Field).ToHashSet(StringComparer.Ordinal));

        var pages = (await db.ContentPages.Where(p => p.IsPublished).OrderBy(p => p.Title)
                .Select(p => new { p.Id, p.Title, p.Template }).ToListAsync(cancellationToken))
            .Select(x =>
            {
                var wanted = PageTemplates.TranslatableFields(x.Template);
                var cultures = Cultures
                    .Select(c => new CultureStatus(
                        c,
                        pageFields.TryGetValue((x.Id, c), out var have) ? wanted.Count(f => have.Contains(f)) : 0,
                        wanted.Count))
                    .ToList();
                return new Item(ContentTypes.Page, x.Id, x.Title, cultures);
            })
            .ToList();

        AllEmpty = products.Count == 0 && pages.Count == 0;

        if (MissingOnly)
        {
            products = products.Where(HasMissing).ToList();
            pages = pages.Where(HasMissing).ToList();
        }

        Groups =
        [
            ("Products", "No published products. The products you publish can be translated here.", products),
            ("Pages", "No published pages. The pages you publish can be translated here.", pages),
        ];
    }

    private Item BuildItem(string type, int id, string label, Dictionary<(string, int, string), int> filled)
    {
        var total = FieldCount.TryGetValue(type, out var t) ? t : 0;
        var cultures = Cultures
            .Select(c => new CultureStatus(c, filled.GetValueOrDefault((type, id, c)), total))
            .ToList();
        return new Item(type, id, label, cultures);
    }

    private static bool HasMissing(Item item) => item.Cultures.Any(c => c.Filled < c.Total);
}
