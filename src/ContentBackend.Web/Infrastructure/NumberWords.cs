using System.Globalization;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// Small counts written out, for headings that name how many of something is below them.
///
/// A heading that says "three products" in the markup contradicts the page as soon as a
/// fourth is published, so the word comes from the count. Only the handful of numbers a
/// section heading can plausibly carry are spelled out; anything larger falls back to the
/// digits, which reads fine and never lies. English, Spanish and Turkish are covered.
/// </summary>
public static class NumberWords
{
    private static readonly string[] English =
        ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten"];

    private static readonly string[] Turkish =
        ["Sıfır", "Bir", "İki", "Üç", "Dört", "Beş", "Altı", "Yedi", "Sekiz", "Dokuz", "On"];

    private static readonly string[] Spanish =
        ["Cero", "Un", "Dos", "Tres", "Cuatro", "Cinco", "Seis", "Siete", "Ocho", "Nueve", "Diez"];

    public static string En(int n) => Word(English, n);

    public static string Tr(int n) => Word(Turkish, n);

    public static string Es(int n) => Word(Spanish, n);

    /// <summary>The word for <paramref name="n"/> in a culture; the digits for an unknown one.</summary>
    public static string For(string culture, int n) => culture.ToLowerInvariant() switch
    {
        "en" => En(n),
        "es" => Es(n),
        "tr" => Tr(n),
        _ => n.ToString(CultureInfo.InvariantCulture),
    };

    private static string Word(string[] words, int n) =>
        n >= 0 && n < words.Length ? words[n] : n.ToString(CultureInfo.InvariantCulture);
}
