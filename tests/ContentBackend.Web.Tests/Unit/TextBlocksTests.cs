using System.Text.Encodings.Web;
using ContentBackend.Web.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

public sealed class TextBlocksTests
{
    [Fact]
    public void Paragraphs_splits_on_newlines_and_drops_blanks()
    {
        var result = TextBlocks.Paragraphs("One\r\n\r\nTwo\n  \nThree").ToArray();
        Assert.Equal(["One", "Two", "Three"], result);
    }

    [Fact]
    public void Paragraphs_of_null_or_empty_is_empty()
    {
        Assert.Empty(TextBlocks.Paragraphs(null));
        Assert.Empty(TextBlocks.Paragraphs(""));
    }

    [Fact]
    public void Facts_parses_label_value_pairs_and_trims()
    {
        var result = TextBlocks.Facts("Fired: < 0.2%\nGlaze:Satin").ToArray();
        Assert.Equal(("Fired", "< 0.2%"), result[0]);
        Assert.Equal(("Glaze", "Satin"), result[1]);
    }

    // A fact card prints label and value unconditionally, so a pair with a value but no
    // label degrades to a card without its eyebrow, while a label with no value would show
    // a hole. Facts therefore never yields the second shape.
    [Fact]
    public void Facts_turns_a_colonless_line_into_a_value_with_no_label()
    {
        var (label, value) = Assert.Single(TextBlocks.Facts("No colon here"));
        Assert.Equal(string.Empty, label);
        Assert.Equal("No colon here", value);
    }

    [Fact]
    public void Facts_moves_a_label_with_an_empty_value_into_the_value()
    {
        var (label, value) = Assert.Single(TextBlocks.Facts("Fired:   "));
        Assert.Equal(string.Empty, label);
        Assert.Equal("Fired", value);
    }

    [Fact]
    public void Facts_keeps_a_value_that_has_no_label()
    {
        var (label, value) = Assert.Single(TextBlocks.Facts(":  Satin"));
        Assert.Equal(string.Empty, label);
        Assert.Equal("Satin", value);
    }

    [Fact]
    public void Facts_drops_a_line_that_is_only_a_colon()
    {
        Assert.Empty(TextBlocks.Facts(":\n   :   "));
    }

    [Fact]
    public void Facts_splits_on_the_first_colon_only()
    {
        var (label, value) = Assert.Single(TextBlocks.Facts("Horario: 8:00 a 14:00"));
        Assert.Equal("Horario", label);
        Assert.Equal("8:00 a 14:00", value);
    }

    [Fact]
    public void Facts_trims_around_the_colon_and_the_line()
    {
        var (label, value) = Assert.Single(TextBlocks.Facts("   Glaze   :   Satin 100%   "));
        Assert.Equal("Glaze", label);
        Assert.Equal("Satin 100%", value);
    }

    [Fact]
    public void Facts_of_null_or_empty_is_empty()
    {
        Assert.Empty(TextBlocks.Facts(null));
        Assert.Empty(TextBlocks.Facts("   "));
    }

    [Fact]
    public void Facts_never_yields_a_pair_without_a_value()
    {
        var result = TextBlocks.Facts("Fired: < 0.2%\nNo colon here\nGlaze:\n:\n: Satin").ToArray();
        Assert.All(result, fact => Assert.NotEqual(string.Empty, fact.Value));
    }

    [Fact]
    public void Blocks_reads_a_heading_line()
    {
        var block = Assert.Single(TextBlocks.Blocks("## Heading"));
        Assert.Equal(TextBlocks.BlockKind.Heading, block.Kind);
        Assert.Equal("Heading", block.Value);
        Assert.Equal(string.Empty, block.Eyebrow);
    }

    [Fact]
    public void Blocks_splits_a_heading_on_the_first_pipe_only()
    {
        var block = Assert.Single(TextBlocks.Blocks("## A | B | C"));
        Assert.Equal("A", block.Eyebrow);
        Assert.Equal("B | C", block.Value);
    }

    // An eyebrow standing over a missing title reads as a rendering fault, so the text
    // moves into the title instead, exactly as Facts moves a label with no value.
    [Fact]
    public void Blocks_moves_a_heading_with_an_empty_title_into_the_title()
    {
        var block = Assert.Single(TextBlocks.Blocks("## 01 Field |"));
        Assert.Equal(TextBlocks.BlockKind.Heading, block.Kind);
        Assert.Equal("01 Field", block.Value);
        Assert.Equal(string.Empty, block.Eyebrow);
    }

    [Fact]
    public void Blocks_keeps_a_heading_with_no_eyebrow()
    {
        var block = Assert.Single(TextBlocks.Blocks("## | Heading"));
        Assert.Equal(TextBlocks.BlockKind.Heading, block.Kind);
        Assert.Equal("Heading", block.Value);
        Assert.Equal(string.Empty, block.Eyebrow);
    }

    [Fact]
    public void Blocks_drops_a_heading_with_no_text()
    {
        Assert.Empty(TextBlocks.Blocks("## "));
        Assert.Empty(TextBlocks.Blocks("##"));
        Assert.Empty(TextBlocks.Blocks("## |"));
        Assert.Empty(TextBlocks.Blocks("##   "));
    }

    // "## " is the whole marker: without the space the line is ordinary prose and must
    // still reach the reader, rather than being eaten as a malformed heading.
    [Fact]
    public void Blocks_does_not_read_a_heading_without_the_space()
    {
        var block = Assert.Single(TextBlocks.Blocks("##Foo"));
        Assert.Equal(TextBlocks.BlockKind.Paragraph, block.Kind);
        Assert.Equal("##Foo", block.Value);
    }

    [Fact]
    public void Blocks_does_not_read_three_hashes_as_a_heading()
    {
        var block = Assert.Single(TextBlocks.Blocks("### Foo"));
        Assert.Equal(TextBlocks.BlockKind.Paragraph, block.Kind);
        Assert.Equal("### Foo", block.Value);
    }

    // The marker is explicit, the image forms are guesses from the shape of a line, so the
    // marker wins: a heading whose text happens to be a path is still a heading.
    [Fact]
    public void Blocks_reads_a_heading_before_an_image()
    {
        var block = Assert.Single(TextBlocks.Blocks("## /media/x.jpg"));
        Assert.Equal(TextBlocks.BlockKind.Heading, block.Kind);
        Assert.Equal("/media/x.jpg", block.Value);
    }

    [Fact]
    public void Sections_puts_everything_before_the_first_heading_in_the_intro()
    {
        var (intro, sections) = TextBlocks.Sections(
            "Intro.\n[image: /media/a.jpg]\n## 01 Field | First step\nFirst step metni.");

        Assert.Equal(2, intro.Count);
        Assert.Equal("Intro.", intro[0].Value);
        Assert.Equal(TextBlocks.BlockKind.Image, intro[1].Kind);
        var step = Assert.Single(sections);
        Assert.Equal("01 Field", step.Eyebrow);
        Assert.Equal("First step", step.Title);
        Assert.Equal("First step metni.", Assert.Single(step.Blocks).Value);
    }

    // The proof that a body written without a single "## " line loses nothing: with no step
    // to belong to, every block still comes back as intro.
    [Fact]
    public void Sections_of_a_body_with_no_heading_is_intro_only()
    {
        var (intro, sections) = TextBlocks.Sections("One\n\nTwo");

        Assert.Empty(sections);
        Assert.Equal(["One", "Two"], intro.Select(b => b.Value));
    }

    [Fact]
    public void Sections_gives_each_heading_its_own_blocks()
    {
        var (intro, sections) = TextBlocks.Sections(
            "## 01 Field | First step\nFirst text.\n[image: /media/a.jpg]\n## 02 Press | Second step\nSecond text.");

        Assert.Empty(intro);
        Assert.Equal(2, sections.Count);
        Assert.Equal("01 Field", sections[0].Eyebrow);
        Assert.Equal(2, sections[0].Blocks.Count);
        Assert.Equal("/media/a.jpg", sections[0].Blocks[1].Value);
        Assert.Equal("02 Press", sections[1].Eyebrow);
        Assert.Equal("Second step", sections[1].Title);
        Assert.Equal("Second text.", Assert.Single(sections[1].Blocks).Value);
    }

    // Two markers in a row are two steps, the first with no text, not one step that
    // swallowed the other's title.
    [Fact]
    public void Sections_opens_a_section_for_a_heading_with_nothing_under_it()
    {
        var (_, sections) = TextBlocks.Sections("## Bir\n## Iki\nIki metni.");

        Assert.Equal(2, sections.Count);
        Assert.Empty(sections[0].Blocks);
        Assert.Equal("Bir", sections[0].Title);
        Assert.Single(sections[1].Blocks);
    }

    private static string Render(string? text)
    {
        using var writer = new StringWriter();
        TextBlocks.Inline(text).WriteTo(writer, HtmlEncoder.Default);
        return writer.ToString();
    }

    [Fact]
    public void Inline_turns_paired_markers_into_bold()
    {
        Assert.Equal("Calidad, <strong>trazabilidad y confianza</strong>.", Render("Calidad, **trazabilidad y confianza**."));
        Assert.Equal("<strong>a</strong> y <strong>b</strong>", Render("**a** y **b**"));
    }

    // Text pasted by hand may carry a stray marker: a lone marker must not bold the rest of the
    // paragraph, and an empty pair prints nothing rather than an empty tag.
    [Fact]
    public void Inline_keeps_an_unpaired_marker_literal_and_drops_an_empty_pair()
    {
        Assert.Equal("<strong>a</strong> y **b", Render("**a** y **b"));
        Assert.Equal("ab", Render("a****b"));
        Assert.Equal(string.Empty, Render(null));
    }

    [Fact]
    public void Inline_encodes_everything_inside_and_outside_the_bold()
    {
        var html = Render("<script>x</script> **<img src=x onerror=alert(1)>**");
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.Contains("<strong>&lt;img", html, StringComparison.Ordinal);
    }
}
