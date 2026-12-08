using ContentBackend.Web.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

public sealed class SlugTests
{
    [Theory]
    [InlineData("Why we fire twice", "why-we-fire-twice")]
    [InlineData("Café au lait: la tasse de Zoë", "cafe-au-lait-la-tasse-de-zoe")]
    [InlineData("  Glaze  Tests  ", "glaze-tests")]
    [InlineData("Ñandú & Cía.", "nandu-cia")]
    [InlineData("ALL CAPS TITLE", "all-caps-title")]
    // Turkish: the breve on g and the cedilla on s decompose, but the dotless i does not,
    // and used to pass into the slug as it was.
    [InlineData("Yağlı Boya Testi", "yagli-boya-testi")]
    [InlineData("Atölye Işıkları", "atolye-isiklari")]
    [InlineData("Sıcak Şırınga Çağı", "sicak-siringa-cagi")]
    [InlineData("İstanbul", "istanbul")]
    // Other Latin letters that do not decompose
    [InlineData("Straße", "strasse")]
    [InlineData("Ærø", "aero")]
    [InlineData("Łódź", "lodz")]
    public void From_normalises_accents_case_and_separators(string input, string expected) =>
        Assert.Equal(expected, Slug.From(input));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!!")]
    [InlineData("— · —")]
    // Scripts that cannot be reduced to ASCII drop out completely: a half-ASCII slug is
    // worse than no slug.
    [InlineData("Привет мир")]
    [InlineData("日本語")]
    public void From_falls_back_to_placeholder_when_nothing_usable_remains(string input) =>
        Assert.Equal("item", Slug.From(input));

    [Fact]
    public void From_collapses_runs_of_separators_and_trims_edges() =>
        Assert.Equal("a-b-c", Slug.From("  a---b   c  "));
}
