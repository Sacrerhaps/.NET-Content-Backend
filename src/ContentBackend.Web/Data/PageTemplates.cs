namespace ContentBackend.Web.Data;

/// <summary>Where a layout puts the page's cover image, i.e. what Page.Image is for.</summary>
public enum PageCover
{
    /// <summary>The layout ignores the cover: a photo picked for it never prints anywhere.</summary>
    None,

    /// <summary>Behind the title, as the page header's background (.page-hero--image).</summary>
    Hero,

    /// <summary>Edge to edge above the prose, outside the shell (.page-banner).</summary>
    Wide,

    /// <summary>A figure in the flow under the centred intro (.simple__cover).</summary>
    Inline,

    /// <summary>The portrait in the right column of the two-column split (.psplit__figure).</summary>
    Split,

    /// <summary>The BEFORE photograph of the comparison: the clipped image inside .resize.</summary>
    CompareBefore,
}

/// <summary>Where a layout puts the page's second image, i.e. what Page.Banner is for.</summary>
public enum PageBanner
{
    /// <summary>The layout has no second image.</summary>
    None,

    /// <summary>Full-bleed band above the split, with scrim and scroll cue (.phero).</summary>
    Phero,

    /// <summary>The AFTER photograph of the comparison: the base image the wipe reveals.</summary>
    CompareAfter,
}

/// <summary>
/// One vetted layout. Every list that used to be written out by hand now derives from
/// this record: the page, the admin form, the translation form and the translation
/// progress counter. A layout can no longer gain a field on the page while a panel
/// still counts the old number.
/// </summary>
public sealed record PageTemplate(
    string Value,
    string Label,
    string Help,
    PageCover Cover,
    PageBanner Banner = PageBanner.None,
    bool Specs = false,
    bool Steps = false,
    bool CoverRequired = false,
    bool BannerRequired = false,
    string CoverHint = "",
    string BannerHint = "",
    string SpecsHint = "");

/// <summary>
/// The fixed set of vetted layouts an admin-created <see cref="Page"/> may use.
/// The admin chooses one; layout stays in code, never authored from data.
/// </summary>
public static class PageTemplates
{
    /// <summary>Immersive hero (cover as background) + centred prose. The default layout.</summary>
    public const string Standard = "standard";

    /// <summary>Plain page header + the cover as an edge-to-edge banner + prose.</summary>
    public const string WideCover = "wide";

    /// <summary>Text-only: header + prose, no cover image.</summary>
    public const string Plain = "plain";

    /// <summary>Centred intro, inline cover, facts strip, then one alternating step per heading.</summary>
    public const string Steps = "steps";

    /// <summary>Wide band, then prose plus fact cards beside a portrait photograph.</summary>
    public const string Split = "split";

    /// <summary>Before/after comparison between the header and the prose.</summary>
    public const string Compare = "compare";

    /// <summary>
    /// Every vetted layout, in the order the admin dropdown shows them. The first entry is
    /// the fallback, so it stays the one that needs nothing but a title and a body.
    /// </summary>
    public static readonly IReadOnlyList<PageTemplate> All =
    [
        new(Standard, "Standard (cover as hero + text)",
            "The cover sits behind the title as a dark band. One column of text below.",
            PageCover.Hero,
            CoverHint: "Placed behind the title and darkened. Pick a calm, wide photograph. Recommended size: 2400 x 800 px (3:1). It is cropped at the sides on a phone, so keep the subject in the middle."),

        new(WideCover, "Wide cover (full-width banner + text)",
            "A plain header, then the cover as a full-width banner, then one column of text.",
            PageCover.Wide,
            CoverHint: "Printed at text width with a limited height. Recommended size: 2400 x 1260 px, landscape (about 2:1)."),

        new(Plain, "Plain (no cover, text only)",
            "Title and text only. The cover image is not shown anywhere.",
            PageCover.None),

        new(Steps, "Steps (alternating sections)",
            "Centred intro, inline cover, facts strip, then one alternating step for every \"## \" heading.",
            PageCover.Inline, Specs: true, Steps: true,
            CoverHint: "Printed under the intro, cropped to 16:9. Recommended size: 2400 x 1350 px, landscape (16:9).",
            SpecsHint: "Feeds the facts strip. Write each line as \"Label: Value\"."),

        new(Split, "Two columns (product layout)",
            "A wide image band on top, then text and fact cards on the left and a portrait photograph on the right.",
            PageCover.Split, PageBanner.Phero, Specs: true, CoverRequired: true,
            CoverHint: "The portrait photograph that fills the right column, shown at its own ratio without cropping. Recommended size: 1200 x 1700 px, portrait. Required for this layout; without it the right half of the page is empty.",
            BannerHint: "The wide band at the top of the page. Recommended size: 2400 x 900 px, wide landscape; it is cropped to portrait on a phone, so keep the subject in the middle. If empty, the cover photograph is used.",
            SpecsHint: "Feeds the fact cards under the text. Write each line as \"Label: Value\"."),

        new(Compare, "Before / after comparison",
            "Title, a before/after comparison, then the text. Both photographs are required.",
            PageCover.CompareBefore, PageBanner.CompareAfter,
            CoverRequired: true, BannerRequired: true,
            CoverHint: "The BEFORE photograph. Recommended size: 2400 x 1350 px (16:9), the same size as the AFTER photograph. Required for this layout.",
            BannerHint: "The AFTER photograph, the base image under the comparison. Recommended size: 2400 x 1350 px (16:9), the same size as the BEFORE photograph. Required for this layout."),
    ];

    /// <summary>The layout for a stored value. Anything unknown, including the empty string
    /// the column defaulted to before this table existed, resolves to the first entry. One
    /// lookup answers both "which layout" and "what does it do with the images": the old
    /// pair of a Normalize that fell back to Standard and a CoverOf that fell back to None
    /// could disagree, so an unknown name produced a page labelled hero with no cover.</summary>
    public static PageTemplate Of(string? value)
    {
        foreach (var t in All)
        {
            if (string.Equals(t.Value, value, StringComparison.Ordinal)) { return t; }
        }

        return All[0];
    }

    /// <summary>Normalises any stored value to a known template (fallback: the first entry).</summary>
    public static string Normalize(string? value) => Of(value).Value;

    /// <summary>What the given template does with the cover image.</summary>
    public static PageCover CoverOf(string? template) => Of(template).Cover;

    /// <summary>Translatable field names for a page on this layout, in form order. The
    /// translation form and the progress counter both read this list, so a page can no
    /// longer show "4 / 3" or sit forever in the "missing" filter.</summary>
    public static IReadOnlyList<string> TranslatableFields(string? template)
    {
        var t = Of(template);
        var fields = new List<string> { "Title", "Eyebrow", "Lead", "Body" };
        if (t.Specs) { fields.Add("Specs"); }
        if (t.Cover != PageCover.None) { fields.Add("ImageAlt"); }
        if (t.Banner != PageBanner.None) { fields.Add("BannerAlt"); }
        return fields;
    }

    /// <summary>The share card's photograph: the wide one when the layout has one, else the
    /// cover, and nothing at all when the layout prints no cover. Null rather than an empty
    /// string matters, because the layout falls back to the site's own photograph only when
    /// OgImage is never written, while a wrong path would spread on WhatsApp instead.</summary>
    public static string? ShareImage(string? template, string? image, string? banner)
    {
        var t = Of(template);
        if (t.Banner != PageBanner.None && !string.IsNullOrWhiteSpace(banner)) { return banner; }
        return t.Cover != PageCover.None && !string.IsNullOrWhiteSpace(image) ? image : null;
    }
}
