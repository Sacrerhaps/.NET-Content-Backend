namespace ContentBackend.Web.Data;

/// <summary>A single editable site setting (key/value). Used for brand and contact info.</summary>
public sealed class SiteSetting
{
    public string Key { get; set; } = string.Empty;
    public string? Value { get; set; }
}

/// <summary>The known setting keys the admin panel manages.</summary>
public static class SettingKeys
{
    public const string BrandName = "BrandName";
    public const string BrandTagline = "BrandTagline";
    public const string BrandLogoLight = "BrandLogoLight";
    public const string BrandLogoDark = "BrandLogoDark";

    public const string Address = "ContactAddress";
    public const string Phone = "ContactPhone";
    public const string Email = "ContactEmail";
    public const string WhatsApp = "ContactWhatsApp";
    public const string Instagram = "ContactInstagram";
    public const string Twitter = "ContactTwitter";
    public const string LinkedIn = "ContactLinkedIn";
    public const string Facebook = "ContactFacebook";

    public const string MessageRetentionDays = "MessageRetentionDays";

    public const string Maintenance = "MaintenanceMode";

    /// <summary>
    /// "on" takes one of the site's own pages offline for visitors (Pages screen); see
    /// <see cref="Infrastructure.SitePageVisibility"/> for which pages may be hidden.
    /// </summary>
    public static string PageHidden(string pageKey) => $"PageHidden:{pageKey}";
}
