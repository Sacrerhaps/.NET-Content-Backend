using ContentBackend.Web.Data;

namespace ContentBackend.Web.Models;

/// <summary>
/// The "insert a photograph into the text" tool for one body textarea: an inline
/// upload and a pick-from-library grid that drop a <c>[image: url]</c> marker at the
/// caret. Rendered by the _BodyImages partial so every screen with a body field can
/// carry one, and so a screen with several body fields (a translation form) gets one
/// tool per field instead of one tool for the page.
/// </summary>
public sealed class BodyImageField
{
    /// <summary>The DOM id of the textarea this tool writes into.</summary>
    public required string TargetId { get; init; }

    public string Label { get; init; } = "Insert an image into the text";

    /// <summary>Short line under the tool explaining what it does.</summary>
    public string Hint { get; init; } =
        "The image is inserted where the cursor is and shows as a picture at that point on the live page. The cover image is separate.";

    public IReadOnlyList<MediaFile> Library { get; init; } = [];
}
