using ContentBackend.Web.Data;

namespace ContentBackend.Web.Infrastructure.Localization;

/// <summary>
/// Which text of the fixed pages a language still lacks.
///
/// A language other than the default opens to visitors on its own once every text slot of
/// every page on show has a value in it. A value is a default written in code for that
/// language or a text an editor saved in the panel; the default-language fallback does not
/// count, or every language would pass on day one. Products and pages are not part of the
/// test: adding a product in English must not take a whole language off the site. Their
/// missing translations still fall back to English and are listed in the panel.
/// </summary>
public static class LanguageCoverage
{
    /// <summary>The missing (page, slot) pairs for <paramref name="culture"/>; empty means complete.</summary>
    /// <param name="rows">Saved slot texts keyed by (page, slot, culture), as the panel stores them.</param>
    /// <param name="hiddenPages">Pages the panel has taken offline; their slots do not count.</param>
    public static IReadOnlyList<(string Page, string Slot)> Missing(
        string culture,
        IReadOnlyDictionary<(string Page, string Slot, string Culture), string?> rows,
        IReadOnlySet<string> hiddenPages)
    {
        var missing = new List<(string, string)>();
        if (string.Equals(culture, SupportedCultures.Default, StringComparison.OrdinalIgnoreCase))
        {
            return missing;
        }

        foreach (var page in SectionSlots.Pages)
        {
            if (hiddenPages.Contains(page.Key))
            {
                continue;
            }

            foreach (var slot in page.Slots)
            {
                if (!Counts(page.Key, slot) || !HasAnyText(page.Key, slot, rows))
                {
                    continue;
                }

                var saved = rows.TryGetValue((page.Key, slot.Key, culture), out var value) && !string.IsNullOrWhiteSpace(value);
                if (!saved && string.IsNullOrWhiteSpace(CodeDefault(slot, culture)))
                {
                    missing.Add((page.Key, slot.Key));
                }
            }
        }

        return missing;
    }

    /// <summary>
    /// Slots whose text is generated when left empty, so a language never lacks them. None
    /// exist today; a page that builds its default from other data adds its slot here.
    /// </summary>
    private static readonly HashSet<(string Page, string Slot)> GeneratedWhenEmpty = [];

    /// <summary>
    /// A slot that holds language. The photo focus is a Text slot only because it is typed;
    /// "25% 50%" reads the same in every language.
    /// </summary>
    private static bool Counts(string pageKey, SectionSlot slot) =>
        slot.IsText
        && !slot.Key.EndsWith(".focus", StringComparison.Ordinal)
        && !GeneratedWhenEmpty.Contains((pageKey, slot.Key));

    /// <summary>
    /// A slot nobody has written in any language is switched off on the page and needs no
    /// translation. Any language counts, not only the default: a text first written in
    /// Turkish with no English yet would otherwise be skipped.
    /// </summary>
    private static bool HasAnyText(string pageKey, SectionSlot slot,
        IReadOnlyDictionary<(string Page, string Slot, string Culture), string?> rows) =>
        !string.IsNullOrWhiteSpace(slot.Default)
        || SupportedCultures.All.Any(c => slot.TranslationFor(c) is not null)
        || SupportedCultures.All.Any(c => rows.TryGetValue((pageKey, slot.Key, c), out var v) && !string.IsNullOrWhiteSpace(v));

    /// <summary>The text written in code for exactly this language, never the default one.</summary>
    private static string? CodeDefault(SectionSlot slot, string culture) => slot.TranslationFor(culture);
}
