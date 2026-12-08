using ContentBackend.Web.Data;

namespace ContentBackend.Web.Models;

/// <summary>
/// One admin image field: a path input with a live preview, an inline upload and a
/// pick-from-library grid. Rendered by the _ImagePicker partial so a page can carry
/// several of them (a cover and a banner, say) without repeating the markup.
/// </summary>
public sealed class ImagePickerField
{
    /// <summary>The form field name, e.g. "Input.Banner". Must match the bound property.</summary>
    public required string Name { get; init; }

    public required string Label { get; init; }

    public string? Value { get; init; }

    /// <summary>Short line under the field explaining what the image is for.</summary>
    public string? Hint { get; init; }

    public string Placeholder { get; init; } = "/media/... or /img/...";

    public IReadOnlyList<MediaFile> Library { get; init; } = [];

    /// <summary>A DOM-safe id derived from the field name.</summary>
    public string Id => Name.Replace('.', '_');
}
