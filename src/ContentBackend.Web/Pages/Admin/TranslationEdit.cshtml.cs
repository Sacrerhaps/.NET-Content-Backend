using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure;
using ContentBackend.Web.Infrastructure.Localization;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class TranslationEditModel(ApplicationDbContext db, MediaService media, MediaLibraryService library) : PageModel
{
    public string Type { get; private set; } = string.Empty;
    public int Id { get; private set; }
    public string Culture { get; private set; } = string.Empty;
    public string Heading { get; private set; } = string.Empty;
    public IReadOnlyList<FieldRow> Fields { get; private set; } = [];

    /// <summary>Uploads and packaged images, for the insert-into-body tools. Without a
    /// library here the translator could only retype image markers by hand, and a translated
    /// page would quietly lose every image the source text carried.</summary>
    public IReadOnlyList<MediaFile> MediaLibrary { get; private set; } = [];

    [BindProperty]
    public Dictionary<string, string?> Values { get; set; } = new();

    /// <summary>
    /// Every language this content can be translated into, with how many of its fields are
    /// done, for the tabs at the top: the translator moves between languages without going
    /// back to the list.
    /// </summary>
    public IReadOnlyList<(string Culture, int Filled, int Total)> Languages { get; private set; } = [];

    /// <summary>Set for one render after a save; the editor stays on the same content.</summary>
    [TempData]
    public bool Saved { get; set; }

    public async Task<IActionResult> OnGetAsync(string type, int id, string culture, CancellationToken cancellationToken)
    {
        if (!SupportedCultures.IsPrefixed(culture))
        {
            return BadRequest();
        }

        var definition = await LoadAsync(type, id, cancellationToken);
        if (definition is null)
        {
            return NotFound();
        }

        Type = type;
        Id = id;
        Culture = culture.ToLowerInvariant();
        Heading = definition.Value.Heading;

        var existing = await db.Translations
            .Where(t => t.EntityType == type && t.EntityId == id && t.Culture == Culture)
            .ToDictionaryAsync(t => t.Field, t => t.Value, cancellationToken);

        Fields = definition.Value.Fields
            .Select(f => new FieldRow(f.Name, f.Label, f.Base, existing.GetValueOrDefault(f.Name), f.IsBody))
            .ToList();
        Values = Fields.ToDictionary(f => f.Name, f => f.Current);
        MediaLibrary = await library.ListAsync(cancellationToken);

        var fieldNames = definition.Value.Fields.Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        var filled = (await db.Translations
                .Where(t => t.EntityType == type && t.EntityId == id && t.Value != null && t.Value != "")
                .Select(t => new { t.Culture, t.Field })
                .ToListAsync(cancellationToken))
            .Where(t => fieldNames.Contains(t.Field))
            .GroupBy(t => t.Culture)
            .ToDictionary(g => g.Key, g => g.Count());
        Languages = SupportedCultures.All
            .Where(SupportedCultures.IsGated)
            .Select(c => (c, filled.GetValueOrDefault(c), fieldNames.Count))
            .ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string type, int id, string culture, CancellationToken cancellationToken)
    {
        if (!SupportedCultures.IsPrefixed(culture))
        {
            return BadRequest();
        }

        var definition = await LoadAsync(type, id, cancellationToken);
        if (definition is null)
        {
            return NotFound();
        }

        var normalizedCulture = culture.ToLowerInvariant();
        foreach (var field in definition.Value.Fields)
        {
            var value = Values.GetValueOrDefault(field.Name);
            var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            var existing = await db.Translations.FirstOrDefaultAsync(
                t => t.EntityType == type && t.EntityId == id && t.Field == field.Name && t.Culture == normalizedCulture,
                cancellationToken);

            if (trimmed is null)
            {
                if (existing is not null)
                {
                    db.Translations.Remove(existing);
                }
            }
            else if (existing is null)
            {
                db.Translations.Add(new Translation
                {
                    EntityType = type, EntityId = id, Field = field.Name, Culture = normalizedCulture, Value = trimmed,
                });
            }
            else
            {
                existing.Value = trimmed;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        // Back to the same content and language: the list used to come back after every save,
        // and the next language of the same product was three clicks away again.
        Saved = true;
        return RedirectToPage(new { type, id, culture = normalizedCulture });
    }

    /// <summary>Inline upload from the insert-into-body tool. Same JSON shape as the other
    /// upload handlers: admin.js reads "ok" and treats a reply without it as a failure.</summary>
    public async Task<IActionResult> OnPostUploadImageAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        var (ok, error, saved) = await media.SaveAsync(file, cancellationToken);
        if (!ok || saved is null)
        {
            return new JsonResult(new { ok = false, error = error ?? "Upload failed." }) { StatusCode = 400 };
        }

        return new JsonResult(new { ok = true, url = saved.Url, name = saved.OriginalName });
    }

    // IsBody marks the fields the public pages render through TextBlocks.Blocks, i.e. the
    // ones where an "[image: url]" line becomes a picture. Only those get the insert
    // tool and the missing-image warning; on a field rendered with Paragraphs a marker
    // would show up as literal text, so offering the tool there would be a trap.
    private async Task<(string Heading, List<(string Name, string Label, string Base, bool IsBody)> Fields)?> LoadAsync(
        string type, int id, CancellationToken cancellationToken)
    {
        switch (type)
        {
            case ContentTypes.Product:
                var product = await db.Products.FindAsync([id], cancellationToken);
                return product is null ? null : ($"Product: {product.Name}",
                    [("Name", "Name", product.Name, false), ("Category", "Category", product.Category, false),
                     ("Tagline", "Tagline", product.Tagline, false), ("Description", "Description", product.Description, false),
                     ("Facts", "Facts", product.Facts, false)]);
            case ContentTypes.Page:
                var page = await db.ContentPages.FindAsync([id], cancellationToken);
                if (page is null) { return null; }
                // Which fields a page can be translated in follows its layout, read from the same
                // table the page renders with. A hand-written list here would go out of date the
                // moment a layout gained a field.
                var labels = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["Title"] = "Title", ["Eyebrow"] = "Eyebrow", ["Lead"] = "Lead",
                    ["Body"] = "Body", ["Specs"] = "Facts lines",
                    ["ImageAlt"] = "Cover image alt text",
                    ["BannerAlt"] = "Second image alt text",
                };
                var bases = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["Title"] = page.Title, ["Eyebrow"] = page.Eyebrow, ["Lead"] = page.Lead,
                    ["Body"] = page.Body, ["Specs"] = page.Specs,
                    ["ImageAlt"] = page.ImageAlt, ["BannerAlt"] = page.BannerAlt,
                };
                // Body is the only one of these the page renders through TextBlocks.Blocks, so it
                // is the only one that may carry an image marker. Specs is parsed by Facts into
                // "Label: Value" rows and the alt texts land in an alt attribute: marking any of
                // them IsBody would offer an insert tool that writes a marker printed as literal
                // text, and would warn about dropped photographs a field can never hold.
                return ($"Page: {page.Title}",
                    PageTemplates.TranslatableFields(page.Template)
                        .Select(f => (Name: f, Label: labels[f], Base: bases[f], IsBody: f == "Body"))
                        .ToList());
            default:
                return null;
        }
    }

    public sealed record FieldRow(string Name, string Label, string Base, string? Current, bool IsBody)
    {
        /// <summary>A stable, DOM-safe id for this field's textarea. The insert-image tool
        /// targets a textarea by id, and "Values[Body]" is not a usable id.</summary>
        public string TextareaId => "Values_" + new string(Name.Where(char.IsLetterOrDigit).ToArray());

        /// <summary>Images the default-language source carries inside the text.</summary>
        public int BaseImages => CountImages(Base);

        /// <summary>Images the translation carries.</summary>
        public int CurrentImages => CountImages(Current);

        /// <summary>A written translation with fewer markers than the source drops those
        /// images from the translated page, and nothing on the site says so. An empty
        /// translation is not a loss: the page falls back to the default text, images and all.</summary>
        public bool DropsImages => !string.IsNullOrWhiteSpace(Current) && CurrentImages < BaseImages;

        private static int CountImages(string? text) =>
            TextBlocks.Blocks(text).Count(b => b.Kind == TextBlocks.BlockKind.Image);

        /// <summary>Section headings the source carries. In the steps layout each "## " line
        /// is a step, so a translation that drops one merges two steps into one and the page
        /// says nothing. Server-side only: the count is what was last saved, unlike the image
        /// count, which admin.js keeps live.</summary>
        public int BaseHeadings => CountHeadings(Base);

        public int CurrentHeadings => CountHeadings(Current);

        public bool DropsHeadings => !string.IsNullOrWhiteSpace(Current) && CurrentHeadings < BaseHeadings;

        private static int CountHeadings(string? text) =>
            TextBlocks.Blocks(text).Count(b => b.Kind == TextBlocks.BlockKind.Heading);
    }
}
