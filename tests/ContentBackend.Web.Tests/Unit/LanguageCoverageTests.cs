using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure.Localization;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

/// <summary>
/// A language other than the default opens on its own once the fixed pages are complete in
/// it. These pin what "complete" means.
/// </summary>
public sealed class LanguageCoverageTests
{
    private static readonly Dictionary<(string Page, string Slot, string Culture), string?> NoRows = [];
    private static readonly HashSet<string> NothingHidden = [];

    [Fact]
    public void The_default_language_is_never_missing_anything()
    {
        Assert.Empty(LanguageCoverage.Missing("en", NoRows, NothingHidden));
    }

    // A slot added without its Spanish or Turkish wording would take that language off the
    // site; this is the test that says so before a deploy does.
    [Theory]
    [InlineData("es")]
    [InlineData("tr")]
    public void A_language_written_in_code_is_complete_without_saved_rows(string culture)
    {
        Assert.Empty(LanguageCoverage.Missing(culture, NoRows, NothingHidden));
    }

    [Fact]
    public void Arabic_lacks_the_page_texts_but_not_the_images()
    {
        var missing = LanguageCoverage.Missing("ar", NoRows, NothingHidden);

        Assert.Contains((SectionSlots.SharedKey, "nav.products"), missing);
        Assert.Contains(("home", "hero.title"), missing);
        Assert.DoesNotContain(("home", "hero.image"), missing);
        Assert.DoesNotContain(("home", "featured.show"), missing);
    }

    [Fact]
    public void A_saved_text_fills_the_gap_and_a_hidden_page_does_not_count()
    {
        var rows = new Dictionary<(string Page, string Slot, string Culture), string?>
        {
            [("home", "hero.title", "ar")] = "عنوان",
        };
        var hidden = new HashSet<string> { "about" };

        var missing = LanguageCoverage.Missing("ar", rows, hidden);

        Assert.DoesNotContain(("home", "hero.title"), missing);
        Assert.DoesNotContain(missing, m => m.Page == "about");
    }

    [Fact]
    public void A_blank_saved_text_does_not_count()
    {
        var rows = new Dictionary<(string Page, string Slot, string Culture), string?>
        {
            [("home", "hero.title", "ar")] = "   ",
        };

        Assert.Contains(("home", "hero.title"), LanguageCoverage.Missing("ar", rows, NothingHidden));
    }

    [Fact]
    public void Every_language_but_the_default_is_gated()
    {
        Assert.False(SupportedCultures.IsGated("en"));
        foreach (var culture in SupportedCultures.All.Where(c => c != SupportedCultures.Default))
        {
            Assert.True(SupportedCultures.IsGated(culture), culture);
        }

        Assert.NotEmpty(SectionSlots.Pages);
    }
}
