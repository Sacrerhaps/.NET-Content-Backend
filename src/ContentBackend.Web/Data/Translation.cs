namespace ContentBackend.Web.Data;

/// <summary>
/// A translated value of one content field, for one culture. The default language is
/// stored on the entity itself; missing translations fall back to it.
/// </summary>
public sealed class Translation
{
    public int Id { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string Field { get; set; } = string.Empty;
    public string Culture { get; set; } = string.Empty;
    public string? Value { get; set; }
}
