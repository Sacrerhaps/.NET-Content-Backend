using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure.Localization;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

/// <summary>
/// The photographs inside the fixed pages. The list of slots comes from
/// <see cref="SectionSlots"/>, so this screen can only ever offer what the pages
/// themselves declare: an editor changes a picture, never the layout.
/// </summary>
public sealed class ContentModel(ApplicationDbContext db, MediaLibraryService library, MediaService media) : PageModel
{
    private static string BuiltIn(SectionSlot slot, string culture) => slot.DefaultFor(culture);

    // Browsers send a textarea's line breaks as CRLF; stored and generated text use LF.
    private static string Normalize(string value) => value.Replace("\r\n", "\n").Trim();

    /// <summary>
    /// One row per slot. A list rather than a dictionary keyed by "page|slot": the model
    /// binder reads a dot inside a dictionary key as a nested property path, so
    /// Values[home|hero.title] would silently bind nothing and every save would look like a
    /// save that cleared everything.
    /// </summary>
    [BindProperty]
    public List<SlotInput> Rows { get; set; } = [];

    public sealed class SlotInput
    {
        public string Page { get; set; } = string.Empty;
        public string Slot { get; set; } = string.Empty;

        /// <summary>
        /// Empty for an image (one value for every language), a supported culture for text.
        ///
        /// Normalised on the way in because model binding turns an empty form value into
        /// null, and an image slot posts exactly that: the form always carries
        /// Rows[n].Culture="" for it. Left as null the row would match no slot, and every
        /// image save would be a silent no-op while the screen still said "Saved".
        /// </summary>
        public string Culture
        {
            get;
            set => field = value ?? string.Empty;
        } = string.Empty;

        public string? Value { get; set; }
    }

    /// <summary>Every language with text slots, with its label in the panel. The first is
    /// the default language, which the site is written in.</summary>
    public static readonly (string Code, string Label)[] TextCultures =
    [
        ("en", "English"),
        ("es", "Spanish"),
        ("tr", "Turkish"),
        ("ar", "Arabic"),
    ];

    public IReadOnlyList<MediaFile> Library { get; private set; } = [];

    public IReadOnlyList<SectionPage> Pages => SectionSlots.Pages;

    /// <summary>The tab for the page's photographs, next to the language tabs.</summary>
    public const string ImagesTab = "img";

    /// <summary>
    /// The page on screen. The screen shows one page in one language at a time: every page
    /// in every language on one long form would be hard to work in, and each text field
    /// would carry one box per language.
    /// </summary>
    public SectionPage Current { get; private set; } = SectionSlots.Pages[0];

    /// <summary>A culture code from <see cref="TextCultures"/>, or <see cref="ImagesTab"/>.</summary>
    public string Tab { get; private set; } = SupportedCultures.Default;

    /// <summary>The language tabs, in the site's order.</summary>
    public static readonly (string Code, string Label)[] TabOrder = TextCultures;

    /// <summary>The default-language text of each slot on screen, shown beside the field as
    /// the source when another language is being written.</summary>
    public Dictionary<string, string> Source { get; } = [];

    public bool HasImages => Current.Slots.Any(s => !s.IsText);

    /// <summary>The address of the page in the tab's language, for the "open page" link.</summary>
    public string PublicUrl => ContentBackend.Web.Infrastructure.Localization.SupportedCultures.BuildPath(Tab == ImagesTab ? SupportedCultures.Default : Tab, Current.Url);

    private void Select(string? key, string? lang)
    {
        Current = SectionSlots.Pages.FirstOrDefault(p => p.Key == key) ?? SectionSlots.Pages[0];
        Tab = lang == ImagesTab && HasImages ? ImagesTab
            : TextCultures.Any(c => c.Code == lang) ? lang!
            : SupportedCultures.Default;
    }

    [TempData]
    public bool Saved { get; set; }

    /// <summary>
    /// What the save actually did. Printing "Saved" unconditionally would confirm a save
    /// even when the request wrote nothing at all, and hide a bug of that kind.
    /// </summary>
    [TempData]
    public string? SavedDetail { get; set; }

    /// <summary>The page whose form was saved, so the confirmation shows next to it.</summary>
    [TempData]
    public string? SavedPage { get; set; }

    public static string FieldName(int index) => $"Rows[{index}].Value";

    /// <summary>
    /// ?key=about&amp;lang=tr. Not "page": Razor Pages keeps that route value for itself, so a
    /// parameter of that name receives "/Admin/Content" and the screen would fall back to
    /// the first page whatever the link said.
    /// </summary>
    public async Task OnGetAsync(string? key, string? lang, CancellationToken cancellationToken)
    {
        Select(key, lang);
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        var rows = await db.SectionContents.ToListAsync(cancellationToken);

        foreach (var page in SectionSlots.Pages)
        {
            foreach (var slot in page.Slots)
            {
                // Only slots the code declares are read, and the posted page/slot names are
                // matched against that list: a crafted form cannot invent a slot.
                foreach (var culture in slot.IsText ? TextCultures.Select(c => c.Code) : [string.Empty])
                {
                    SaveOne(page, slot, culture, rows);
                }
            }
        }

        var written = await db.SaveChangesAsync(cancellationToken);
        Saved = true;
        SavedDetail = written == 0
            ? "Nothing had changed, so no field was updated."
            : $"{written} field(s) updated.";

        // Back to the page and tab that were saved; the posted keys are only trusted once they
        // match a declared page and a known language.
        var savedKey = Rows.Select(r => r.Page).FirstOrDefault(k => SectionSlots.Pages.Any(p => p.Key == k));
        var savedCulture = Rows.Select(r => r.Culture).FirstOrDefault(c => TextCultures.Any(t => t.Code == c));
        SavedPage = savedKey;
        return RedirectToPage(new { key = savedKey, lang = savedCulture ?? (savedKey is null ? null : ImagesTab) });
    }

    private void SaveOne(SectionPage page, SectionSlot slot, string culture, List<SectionContent> rows)
    {
        {
            {
                var posted = Rows.FirstOrDefault(r =>
                    r.Page == page.Key && r.Slot == slot.Key && r.Culture == culture);
                if (posted is null)
                {
                    return;
                }

                var value = string.IsNullOrWhiteSpace(posted.Value) ? null : Normalize(posted.Value);
                var builtIn = Normalize(BuiltIn(slot, culture));

                var row = rows.FirstOrDefault(r =>
                    r.PageKey == page.Key && r.SlotKey == slot.Key && r.Culture == culture);

                // A value that is empty or back to the built-in default is stored as nothing
                // at all. That keeps the table to real changes and makes "reset this one"
                // fall out for free: clear the field and the page returns to its own photo.
                if (value is null || string.Equals(value, builtIn, StringComparison.Ordinal))
                {
                    if (row is not null)
                    {
                        db.SectionContents.Remove(row);
                    }

                    return;
                }

                if (row is null)
                {
                    db.SectionContents.Add(new SectionContent
                    {
                        PageKey = page.Key,
                        SlotKey = slot.Key,
                        Culture = culture,
                        Value = value,
                    });
                }
                else if (!string.Equals(row.Value, value, StringComparison.Ordinal))
                {
                    row.Value = value;
                    row.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }
        }
    }

    /// <summary>What the page was written with, for this slot in this language.</summary>
    public static string DefaultFor(SectionSlot slot, string culture) =>
        slot.DefaultFor(culture);

    /// <summary>The inline uploader every image field uses; admin.js posts to this handler.</summary>
    public async Task<IActionResult> OnPostUploadImageAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        var (ok, error, saved) = await media.SaveAsync(file, cancellationToken);
        if (!ok || saved is null)
        {
            return new JsonResult(new { ok = false, error = error ?? "Upload failed." }) { StatusCode = 400 };
        }

        // Same shape as the other upload handlers: admin.js reads "ok" and treats a shorter
        // {url} reply as a failure.
        return new JsonResult(new { ok = true, url = saved.Url, name = saved.OriginalName });
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Library = await library.ListAsync(cancellationToken);
        var rows = await db.SectionContents.ToListAsync(cancellationToken);

        string ValueOf(SectionSlot slot, string culture) =>
            rows.FirstOrDefault(r => r.PageKey == Current.Key && r.SlotKey == slot.Key && r.Culture == culture)?.Value
            ?? BuiltIn(slot, culture);

        // What the field holds in a translation tab: the saved text, or a wording written in
        // code for exactly this language. Nothing else: filling the field with the default
        // language would open a translation tab full of English that the translator has to
        // clear (the default text stands beside the field as the source instead).
        string TranslationOf(SectionSlot slot, string culture)
        {
            var saved = rows.FirstOrDefault(r => r.PageKey == Current.Key && r.SlotKey == slot.Key && r.Culture == culture)?.Value;
            if (!string.IsNullOrWhiteSpace(saved))
            {
                return saved;
            }

            return slot.TranslationFor(culture) ?? string.Empty;
        }

        // Only the page and tab on screen: text slots in the tab's language, or the photographs.
        Rows = [];
        foreach (var slot in Current.Slots.Where(s => s.IsText == (Tab != ImagesTab)))
        {
            var culture = slot.IsText ? Tab : string.Empty;
            var value = slot.IsText && culture != SupportedCultures.Default ? TranslationOf(slot, culture) : ValueOf(slot, culture);
            Rows.Add(new SlotInput { Page = Current.Key, Slot = slot.Key, Culture = culture, Value = value });
            if (slot.IsText && Tab != SupportedCultures.Default)
            {
                Source[slot.Key] = ValueOf(slot, SupportedCultures.Default);
            }
        }
    }
}
