using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;

namespace ContentBackend.Web.Infrastructure;

/// <summary>Shared parsing of free-text content fields into display blocks.</summary>
public static partial class TextBlocks
{
    public static IEnumerable<string> Paragraphs(string? text) =>
        (text ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>
    /// Parses "Label: Value" lines into pairs (for product specs). Only the first colon
    /// splits, so a value may carry colons of its own.
    /// A line with no usable split never yields a label without a value: the detail page
    /// prints both halves unconditionally, and a card holding a tracked label above an
    /// empty value reads as missing content, while the same text sitting in the value
    /// reads as a fact that simply has no heading. So the text always lands in the value.
    /// A line that is nothing but a colon has no text to show at all and is dropped.
    /// </summary>
    public static IEnumerable<(string Label, string Value)> Facts(string? text)
    {
        foreach (var line in Paragraphs(text))
        {
            var idx = line.IndexOf(':', StringComparison.Ordinal);
            if (idx < 0)
            {
                yield return (string.Empty, line);
                continue;
            }

            var label = line[..idx].Trim();
            var value = line[(idx + 1)..].Trim();
            if (value.Length == 0)
            {
                // "Label:" with nothing behind the colon: keep the text, drop the empty half.
                if (label.Length > 0)
                {
                    yield return (string.Empty, label);
                }

                continue;
            }

            yield return (label, value);
        }
    }

    public enum BlockKind { Paragraph, Image, Heading }

    /// <summary>A rendered body block: a text paragraph, an inline image, or a section
    /// heading. Eyebrow is the short kicker a heading may carry above its title; it is
    /// always empty for the other kinds.</summary>
    public sealed record ContentBlock(BlockKind Kind, string Value, string Eyebrow = "");

    /// <summary>The only opener of a section heading. Written out once because both the
    /// dispatch in <see cref="Blocks"/> and the parser below have to agree on it: a line
    /// that is not dispatched as a heading has to stay a paragraph, not vanish.</summary>
    private const string HeadingMarker = "## ";

    /// <summary>
    /// Splits a body into paragraphs, promoting any line that is only an image
    /// reference into an inline image block, and any line that opens with "## " into a
    /// section heading. This lets a post/page carry images and its own sub-headings
    /// inside the text, separate from its cover image. Two accepted image forms per line:
    /// a tagged placeholder <c>[image: /media/x.jpg]</c> (what the editor inserts),
    /// or a bare local/absolute image URL on its own line.
    /// </summary>
    public static IEnumerable<ContentBlock> Blocks(string? text)
    {
        foreach (var line in Paragraphs(text))
        {
            // "## " is an explicit marker, so it is read before the image forms: a heading
            // whose text happens to be a path is still a heading. A marker with no text at
            // all has nothing to print and is dropped, like a facts line that is only a
            // colon; anything the marker does not open falls through and stays text, so no
            // wording an editor typed is lost on the way.
            if (line.StartsWith(HeadingMarker, StringComparison.Ordinal))
            {
                var heading = Heading(line);
                if (heading is not null) { yield return heading; }
                continue;
            }

            if (string.Equals(line, "##", StringComparison.Ordinal)) { continue; }

            var url = ImageUrl(line);
            yield return url is null
                ? new ContentBlock(BlockKind.Paragraph, line)
                : new ContentBlock(BlockKind.Image, url);
        }
    }

    /// <summary>
    /// A line that is a section heading. Only the exact prefix "## " opens one, and the
    /// rest may split once on "|" into an eyebrow and a title. The pipe rule mirrors
    /// <see cref="Facts"/>: only the FIRST separator splits, so a title may carry pipes of
    /// its own, and a half that comes out empty never leaves a labelled hole, the text
    /// simply lands in the title. A marker with no text at all has nothing to print, so it
    /// is dropped rather than printed as the literal "##".
    /// </summary>
    private static ContentBlock? Heading(string line)
    {
        var rest = line[HeadingMarker.Length..].Trim();
        var idx = rest.IndexOf('|', StringComparison.Ordinal);
        if (idx < 0)
        {
            return rest.Length == 0 ? null : new ContentBlock(BlockKind.Heading, rest);
        }

        var eyebrow = rest[..idx].Trim();
        var title = rest[(idx + 1)..].Trim();
        if (title.Length == 0)
        {
            // "01 |" with nothing behind the pipe: keep the text as the heading. An
            // eyebrow alone would print a kicker over a missing title, which reads as a
            // rendering fault rather than as a heading that simply has no kicker.
            return eyebrow.Length == 0 ? null : new ContentBlock(BlockKind.Heading, eyebrow);
        }

        return new ContentBlock(BlockKind.Heading, title, eyebrow);
    }

    /// <summary>One section of a body: a heading plus everything under it, up to the next
    /// heading.</summary>
    public sealed record BodySection(string Eyebrow, string Title, IReadOnlyList<ContentBlock> Blocks);

    /// <summary>
    /// Groups a parsed body into the intro, meaning every block before the first heading,
    /// and one section per heading. The steps layout needs the grouping and the parser that
    /// produces the headings is the right place for it, not a view. A body with no heading
    /// at all comes back as intro only, so nothing an editor wrote is ever dropped.
    /// </summary>
    public static (IReadOnlyList<ContentBlock> Intro, IReadOnlyList<BodySection> Sections) Sections(string? text)
    {
        var intro = new List<ContentBlock>();
        var sections = new List<BodySection>();
        List<ContentBlock>? current = null;

        foreach (var block in Blocks(text))
        {
            if (block.Kind == BlockKind.Heading)
            {
                // Each heading opens a section straight away, even when nothing follows it:
                // two headings in a row are two steps, one of them with no body, not one
                // step that quietly swallowed the other's title.
                current = [];
                sections.Add(new BodySection(block.Eyebrow, block.Value, current));
                continue;
            }

            (current ?? intro).Add(block);
        }

        return (intro, sections);
    }

    /// <summary>
    /// One paragraph with the only inline mark a text field accepts: **bold**, for key
    /// phrases. Every piece is encoded by the view's own
    /// encoder, so a value can never carry markup in; a ** with no partner stays literal
    /// instead of bolding the rest of the paragraph.
    /// </summary>
    public static IHtmlContent Inline(string? text) => new InlineText(text ?? string.Empty);

    private sealed class InlineText(string text) : IHtmlContent
    {
        public void WriteTo(TextWriter writer, HtmlEncoder encoder)
        {
            // Odd pieces sit between two markers; the last one has a partner only when a
            // marker follows it, i.e. when it is not the final piece.
            var pieces = text.Split("**");
            for (var i = 0; i < pieces.Length; i++)
            {
                if (i % 2 == 0)
                {
                    encoder.Encode(writer, pieces[i]);
                }
                else if (i < pieces.Length - 1)
                {
                    if (pieces[i].Length == 0) { continue; }
                    writer.Write("<strong>");
                    encoder.Encode(writer, pieces[i]);
                    writer.Write("</strong>");
                }
                else
                {
                    encoder.Encode(writer, "**" + pieces[i]);
                }
            }
        }
    }

    private static string? ImageUrl(string line)
    {
        var tagged = TaggedImageRegex().Match(line);
        if (tagged.Success)
        {
            return tagged.Groups["u"].Value;
        }

        return BareImageRegex().IsMatch(line) ? line : null;
    }

    // [image: url] / [img: url]
    [GeneratedRegex(@"^\[(?:image|img)\s*:\s*(?<u>\S+?)\s*\]$", RegexOptions.IgnoreCase)]
    private static partial Regex TaggedImageRegex();

    // A lone local or absolute image URL on its own line (no javascript: etc. — must
    // start with "/" or "http(s)://" and end in a known image extension).
    [GeneratedRegex(@"^(?:/|https?://)\S+\.(?:jpe?g|png|webp|gif|avif)$", RegexOptions.IgnoreCase)]
    private static partial Regex BareImageRegex();
}
