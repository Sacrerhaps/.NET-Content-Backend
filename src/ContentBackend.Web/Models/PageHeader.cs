namespace ContentBackend.Web.Models;

/// <summary>View model for the shared interior page hero (<c>_PageHero</c>).</summary>
public sealed class PageHeader
{
    public string Eyebrow { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Lead { get; init; }

    /// <summary>Optional background image; when set the hero renders as a dark image band.</summary>
    public string? Image { get; init; }

    /// <summary>
    /// What the background image shows, for a reader who cannot see it.
    ///
    /// A CSS background carries no alt attribute, so the band only announces itself when
    /// there is something to say: with this set it becomes role="img" with an aria-label,
    /// the same way the product hero does it. Left empty the band stays decorative, which
    /// is the honest answer when nobody has described the photograph.
    /// </summary>
    public string? ImageAlt { get; init; }
}
