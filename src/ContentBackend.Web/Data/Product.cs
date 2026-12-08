namespace ContentBackend.Web.Data;

/// <summary>
/// A product in the range, managed from the admin panel. Facts are stored as
/// "Label: Value" lines so the admin edits them in a single textarea; the parsed
/// pairs render as the specs table on the detail page.
/// </summary>
public sealed class Product
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Tagline { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Image { get; set; }
    public string Facts { get; set; } = string.Empty;

    /// <summary>
    /// Wide image for the page banner, kept separate from <see cref="Image"/>. A portrait
    /// photograph used as a full-width banner background crops to a meaningless slice of
    /// itself. When this is empty the page shows a plain header instead.
    /// </summary>
    public string? Banner { get; set; }

    /// <summary>
    /// The photograph beside the text on the product's own page, when it should differ from
    /// the card's. Empty: the card image is used.
    /// </summary>
    public string? DetailImage { get; set; }

    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;
}
