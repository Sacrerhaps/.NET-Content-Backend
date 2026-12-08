using System.Globalization;
using ContentBackend.Web.Infrastructure.Localization;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

/// <summary>
/// Arabic is the site's only right-to-left culture and the only one whose CultureInfo is
/// built by hand: what plain "ar" formats depends on the ICU/NLS data of the machine (the
/// neutral culture has defaulted to the Hijri calendar, ar-SA is Umm al-Qura), so the site
/// pins it to the Gregorian calendar and Western digits. These guard that pin.
/// </summary>
public sealed class ArabicCultureTests
{
    private static readonly CultureInfo Arabic = SupportedCultures.GetCultureInfo("ar");

    [Fact]
    public void Arabic_is_shipped_under_its_own_prefix()
    {
        Assert.Contains("ar", SupportedCultures.All);
        Assert.True(SupportedCultures.IsPrefixed("ar"));
        Assert.True(SupportedCultures.IsPrefixed("AR"));
        Assert.Equal("/ar", SupportedCultures.Prefix("ar"));
        Assert.Equal("/ar/products", SupportedCultures.BuildPath("ar", "/products"));
        Assert.Equal("ar", Arabic.TwoLetterISOLanguageName);
    }

    [Fact]
    public void Arabic_dates_are_gregorian()
    {
        Assert.IsType<GregorianCalendar>(Arabic.DateTimeFormat.Calendar);

        // 29 September 2026 is 18 Rabi' al-Thani 1448 in the Hijri calendars: the year is
        // the tell-tale, and the Gregorian month name is the other half of the check.
        var date = new DateTime(2026, 9, 29);
        var formatted = date.ToString("d MMMM yyyy", Arabic);
        Assert.Equal("29 سبتمبر 2026", formatted);
        Assert.Contains("2026", date.ToString("D", Arabic), StringComparison.Ordinal);
        Assert.DoesNotContain("1448", date.ToString("D", Arabic), StringComparison.Ordinal);
        Assert.Equal(2026, Arabic.DateTimeFormat.Calendar.GetYear(date));
    }

    [Fact]
    public void Arabic_numbers_use_latin_digits_and_plain_separators()
    {
        var numbers = Arabic.NumberFormat;
        Assert.Equal(DigitShapes.None, numbers.DigitSubstitution);
        Assert.Equal(new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" }, numbers.NativeDigits);

        Assert.Equal("1,234.5", 1234.5.ToString("N1", Arabic));
        Assert.Equal("0.2", 0.2.ToString(Arabic));
        Assert.Equal("-3", (-3).ToString(Arabic));
        Assert.Equal("27", 27.ToString(Arabic));

        // No Arabic-Indic digits (U+0660-0669), no Arabic separators, no invisible marks.
        var sample = string.Join(' ',
            1234.5.ToString("N1", Arabic), (-3).ToString(Arabic), 0.2.ToString("P0", Arabic),
            new DateTime(2026, 9, 29).ToString("d MMMM yyyy", Arabic));
        Assert.DoesNotContain(sample, c => c is >= '٠' and <= '٩' or '٫' or '٬' or '‎' or '‏' or '؜');
    }

    [Fact]
    public void The_arabic_culture_is_one_frozen_shared_instance()
    {
        Assert.True(Arabic.IsReadOnly);
        Assert.Same(Arabic, SupportedCultures.GetCultureInfo("ar"));
        Assert.Throws<InvalidOperationException>(() => Arabic.NumberFormat.NumberDecimalSeparator = ",");
    }

    [Theory]
    [InlineData("ar", true, "rtl")]
    [InlineData("es", false, "ltr")]
    [InlineData("en", false, "ltr")]
    [InlineData("tr", false, "ltr")]
    public void Only_arabic_is_right_to_left(string culture, bool rtl, string dir)
    {
        Assert.Equal(rtl, SupportedCultures.IsRightToLeft(culture));
        Assert.Equal(dir, SupportedCultures.Direction(culture));
    }

    [Fact]
    public void Switcher_labels_and_open_graph_locales()
    {
        Assert.Equal("AR", SupportedCultures.SwitcherLabel("ar"));
        Assert.Equal("ES", SupportedCultures.SwitcherLabel("es"));
        Assert.Equal("TR", SupportedCultures.SwitcherLabel("tr"));

        Assert.Equal("ar_AR", SupportedCultures.OpenGraphLocale("ar"));
        Assert.Equal("es_ES", SupportedCultures.OpenGraphLocale("es"));
        Assert.Equal("en_GB", SupportedCultures.OpenGraphLocale("en"));
        Assert.Equal("tr_TR", SupportedCultures.OpenGraphLocale("tr"));
    }
}
