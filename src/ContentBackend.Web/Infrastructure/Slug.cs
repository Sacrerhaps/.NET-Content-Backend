using System.Globalization;
using System.Text;

namespace ContentBackend.Web.Infrastructure;

/// <summary>Turns a title into a URL-safe slug (accents stripped, lowercased, hyphenated).</summary>
public static class Slug
{
    /// <summary>
    /// Letters that carry no combining mark to strip, so decomposition leaves them as they
    /// are. Turkish dotless i is the one that matters most: a title like "Yağlı Boya" would
    /// otherwise slug to "yaglı-boya", because the breve on g decomposes and the dotless i
    /// does not. A non-ASCII slug is legal but it travels percent-encoded, which is ugly to
    /// share and easy to break by hand.
    /// </summary>
    private static readonly Dictionary<char, string> Replacements = new()
    {
        ['ı'] = "i",
        ['ß'] = "ss",
        ['ø'] = "o",
        ['æ'] = "ae",
        ['œ'] = "oe",
        ['ł'] = "l",
        ['đ'] = "d",
        ['ð'] = "d",
        ['þ'] = "th",
    };

    public static string From(string input)
    {
        var decomposed = input.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasHyphen = false;

        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (Replacements.TryGetValue(ch, out var replacement))
            {
                builder.Append(replacement);
                lastWasHyphen = false;
                continue;
            }

            // ASCII only from here. A letter this far along is one no decomposition and no
            // replacement could reduce (Cyrillic, Greek, CJK), and letting it through would
            // give a slug that is half ASCII and half not.
            //
            // Upper case is still possible even though the input was lowercased first:
            // decomposing dotted capital I (Turkish) yields a capital I plus a combining
            // dot, and the dot is what gets stripped. So the case is folded here, at the
            // point the character is actually kept.
            if (ch is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                builder.Append(ch);
                lastWasHyphen = false;
            }
            else if (ch is >= 'A' and <= 'Z')
            {
                builder.Append((char)(ch + 32));
                lastWasHyphen = false;
            }
            else if (!lastWasHyphen)
            {
                builder.Append('-');
                lastWasHyphen = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        return slug.Length == 0 ? "item" : slug;
    }
}
