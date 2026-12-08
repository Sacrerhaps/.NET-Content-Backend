namespace ContentBackend.Web.Data;

/// <summary>
/// A free-form content page the admin can add, rendered with a vetted template at
/// /p/{slug}. The admin never authors layout, only content.
/// </summary>
public sealed class Page
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Lead { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? Image { get; set; }

    /// <summary>Which vetted layout renders this page. One of <see cref="PageTemplates"/>;
    /// the admin picks it, never authors layout. Unknown values fall back to standard.</summary>
    public string Template { get; set; } = PageTemplates.Standard;

    /// <summary>Short kicker above the title. Empty means the layout prints no eyebrow.</summary>
    public string Eyebrow { get; set; } = string.Empty;

    /// <summary>"Label: Value" lines for the facts strip, parsed by
    /// <see cref="Infrastructure.TextBlocks.Facts"/>. Only the layouts that declare
    /// Specs print it. Text, not a path, so it is non-null and empty when unused.</summary>
    public string Specs { get; set; } = string.Empty;

    /// <summary>
    /// The page's second photograph. What it is for belongs to the layout, not to this
    /// name: the split layout uses it as the wide band above the columns, the compare
    /// layout uses it as the "after" photograph. The admin form states the chosen
    /// layout's own ratio.
    /// </summary>
    public string? Banner { get; set; }

    /// <summary>What the cover photograph shows, for a screen reader. Empty means the
    /// cover is decorative: the page then prints alt="" rather than repeating the title,
    /// which would read the heading out twice.</summary>
    public string ImageAlt { get; set; } = string.Empty;

    /// <summary>The same, for <see cref="Banner"/>.</summary>
    public string BannerAlt { get; set; } = string.Empty;

    /// <summary>Where a published page is linked from. One of <see cref="PagePlacements"/>.</summary>
    public string Placement { get; set; } = PagePlacements.Footer;

    /// <summary>Order among the pages sharing a placement; equal values fall back to title.</summary>
    public int NavOrder { get; set; }

    public bool IsPublished { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
