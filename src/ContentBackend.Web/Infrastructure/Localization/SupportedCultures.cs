using System.Globalization;

namespace ContentBackend.Web.Infrastructure.Localization;

/// <summary>
/// The cultures the site ships in. English is the default culture and lives at the root
/// with no prefix; the rest are served under /es, /tr and /ar. Adding a culture here is all
/// that is needed for the language switcher, the hreflang tags, the sitemap, the URL prefix
/// middleware and the admin translation screens to pick it up.
/// Arabic is the only right-to-left culture: the layout reads <see cref="IsRightToLeft"/> to
/// put dir="rtl" on the page, and its CultureInfo is built by hand (see
/// <see cref="BuildArabic"/>).
/// </summary>
public static class SupportedCultures
{
    public const string Default = "en";

    public static readonly IReadOnlyList<string> All = ["en", "es", "tr", "ar"];

    private static readonly HashSet<string> Prefixed = new(["es", "tr", "ar"], StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, CultureInfo> Cultures =
        All.ToDictionary(c => c, Build, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Cultures that are wired up (routing, layout direction, panel translation screens) but
    /// stay hidden from visitors until their copy is in: every culture but the default. A
    /// gated culture opens on its own once the fixed pages are complete in it
    /// (<see cref="LanguageCoverage"/>); until then it is left out of the language switcher,
    /// hreflang and the sitemap, and its addresses answer 404 to visitors. A logged-in admin
    /// can still open it by address, to preview and enter translations.
    /// </summary>
    private static readonly HashSet<string> Gated = new(["es", "tr", "ar"], StringComparer.OrdinalIgnoreCase);

    /// <summary>True when the segment is a non-default culture that carries a URL prefix.</summary>
    public static bool IsPrefixed(string segment) => Prefixed.Contains(segment);

    /// <summary>True for a culture that stays hidden from visitors until it is published.</summary>
    public static bool IsGated(string culture) => Gated.Contains(culture);

    public static CultureInfo GetCultureInfo(string culture) =>
        Cultures.TryGetValue(culture, out var info) ? info : Cultures[Default];

    /// <summary>True for a culture written right to left (today only Arabic).</summary>
    public static bool IsRightToLeft(string culture) => GetCultureInfo(culture).TextInfo.IsRightToLeft;

    /// <summary>The value of the dir attribute for pages in <paramref name="culture"/>.</summary>
    public static string Direction(string culture) => IsRightToLeft(culture) ? "rtl" : "ltr";

    /// <summary>What the language switcher shows for a culture: its two-letter code (EN ES TR AR).
    /// Every entry has the same script and width, so the header stays symmetrical.</summary>
    public static string SwitcherLabel(string culture) => culture.ToUpperInvariant();

    /// <summary>The Open Graph locale (language_TERRITORY) for a culture.</summary>
    public static string OpenGraphLocale(string culture) =>
        culture.ToLowerInvariant() switch
        {
            "es" => "es_ES",
            "tr" => "tr_TR",
            "ar" => "ar_AR",
            _ => "en_GB",
        };

    /// <summary>The URL prefix for a culture: empty for English, "/es" etc. otherwise.</summary>
    public static string Prefix(string culture) =>
        string.Equals(culture, Default, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : "/" + culture.ToLowerInvariant();

    /// <summary>
    /// Builds an absolute site path for <paramref name="culture"/> from a
    /// culture-agnostic path (as seen by routing, e.g. "/" or "/contact").
    /// Used by the language switcher to keep the visitor on the same page.
    /// </summary>
    public static string BuildPath(string culture, string path)
    {
        var prefix = Prefix(culture);
        if (prefix.Length == 0)
        {
            return string.IsNullOrEmpty(path) ? "/" : path;
        }

        return path is "/" or "" ? prefix : prefix + path;
    }

    private static CultureInfo Build(string culture) =>
        string.Equals(culture, "ar", StringComparison.OrdinalIgnoreCase)
            ? BuildArabic()
            : CultureInfo.GetCultureInfo(culture);

    /// <summary>
    /// Arabic, pinned to the Gregorian calendar and Western digits.
    ///
    /// What "ar" means depends on the ICU/NLS data underneath: on most Linux and macOS
    /// builds it is Gregorian, but the neutral culture has historically defaulted to the
    /// Hijri calendar elsewhere, and the regional ones disagree with each
    /// other (ar-SA is Umm al-Qura, year 1448). A date the site prints must not change
    /// calendar with the server it runs on, so the calendar is set here rather than
    /// inherited. Numbers get the same treatment: ICU's "ar" wraps the minus and percent
    /// signs in invisible left-to-right marks and some regional data uses the Arabic
    /// decimal and group separators. The site copy is written with Latin digits (27 °C, 2026,
    /// 0.2%), so formatted numbers follow suit.
    ///
    /// GetCultureInfo returns a cached read-only instance, so this works on a clone and
    /// freezes it again; one shared instance serves every request.
    /// </summary>
    private static CultureInfo BuildArabic()
    {
        var ar = (CultureInfo)CultureInfo.GetCultureInfo("ar").Clone();

        // Only a calendar the culture lists as optional may be assigned; the Gregorian one
        // is always among them. The fallback keeps the site up on exotic data instead of
        // failing at startup: invariant date names, but never a Hijri year.
        var gregorian = ar.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault();
        if (gregorian is not null)
        {
            ar.DateTimeFormat.Calendar = gregorian;
        }
        else
        {
            ar.DateTimeFormat = (DateTimeFormatInfo)CultureInfo.InvariantCulture.DateTimeFormat.Clone();
        }

        var numbers = ar.NumberFormat;
        numbers.NumberDecimalSeparator = ".";
        numbers.NumberGroupSeparator = ",";
        numbers.PercentDecimalSeparator = ".";
        numbers.PercentGroupSeparator = ",";
        numbers.CurrencyDecimalSeparator = ".";
        numbers.CurrencyGroupSeparator = ",";
        numbers.PercentSymbol = "%";
        numbers.PerMilleSymbol = "‰";
        numbers.NegativeSign = "-";
        numbers.PositiveSign = "+";
        numbers.NativeDigits = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9"];
        numbers.DigitSubstitution = DigitShapes.None;

        // "ar" is a neutral culture, and CultureInfo.ReadOnly freezes the number and date
        // formats of specific cultures only. Without these two lines the shared instance
        // looked read-only while any code could still rewrite its decimal separator for
        // every Arabic request in the process.
        ar.NumberFormat = NumberFormatInfo.ReadOnly(numbers);
        ar.DateTimeFormat = DateTimeFormatInfo.ReadOnly(ar.DateTimeFormat);

        return CultureInfo.ReadOnly(ar);
    }
}
