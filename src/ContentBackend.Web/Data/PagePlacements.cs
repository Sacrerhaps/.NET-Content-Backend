namespace ContentBackend.Web.Data;

/// <summary>
/// Where in the site a published page shows up.
///
/// Publishing answers two questions: whether the page is live, and where it is linked
/// from. This is the second one. "Hidden" stays available on purpose, for a page whose
/// address is handed out directly (a campaign, a form a customer is sent to), but it is a
/// deliberate choice rather than the only behaviour.
/// </summary>
public static class PagePlacements
{
    /// <summary>Live, but linked from nowhere. Only someone with the address finds it.</summary>
    public const string Hidden = "hidden";

    /// <summary>In the top navigation, after the fixed entries.</summary>
    public const string Menu = "menu";

    /// <summary>In the footer's page column.</summary>
    public const string Footer = "footer";

    public static readonly IReadOnlyList<(string Value, string Label, string Help)> Options =
    [
        (Menu, "In the top menu", "The page is added to the top menu after the fixed links. Use this for a few pages only, so the menu stays short."),
        (Footer, "In the footer", "The page is listed in the footer's Pages column. Suits legal text and secondary pages."),
        (Hidden, "Nowhere (hidden)", "The page stays live and anyone with the address can open it, but nothing on the site links to it."),
    ];

    /// <summary>Anything unknown, including the empty string rows had before this column
    /// existed, becomes Footer: a page that was already published keeps being reachable,
    /// and the footer is the quieter of the two visible places.</summary>
    public static string Normalize(string? value) =>
        value is Hidden or Menu or Footer ? value : Footer;

    public static string Label(string? value)
    {
        var v = Normalize(value);
        foreach (var option in Options)
        {
            if (option.Value == v) { return option.Label; }
        }

        return v;
    }
}
