namespace ContentBackend.Web.Data;

/// <summary>
/// One filled slot inside a fixed Razor page. The layout stays in code; only the value
/// inside a slot that the code already declares comes from here.
/// </summary>
/// <remarks>
/// This is deliberately not a page builder. An editor cannot add, remove or reorder
/// sections, because nothing here says what a section is: the slots are declared in
/// <see cref="SectionSlots"/> and the compiler guarantees a page keeps its shape. A row
/// only supplies a value the page already asked for, and when there is no row the page
/// falls back to the default compiled into that declaration, so an empty table renders
/// the page as written.
/// </remarks>
public sealed class SectionContent
{
    public int Id { get; set; }

    /// <summary>Which page, e.g. "home". Matches <see cref="SectionPage.Key"/>.</summary>
    public string PageKey { get; set; } = string.Empty;

    /// <summary>Which slot inside it, e.g. "hero.title". Matches <see cref="SectionSlot.Key"/>.</summary>
    public string SlotKey { get; set; } = string.Empty;

    /// <summary>Empty for values that are the same in every language (an image); a culture
    /// code for text.</summary>
    public string Culture { get; set; } = string.Empty;

    public string? Value { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
