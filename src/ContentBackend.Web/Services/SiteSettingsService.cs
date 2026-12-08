using ContentBackend.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Services;

/// <summary>Reachable contact details, editable from the admin panel.</summary>
public sealed record SiteContact(string? Address, string? Phone, string? Email, string? WhatsApp,
    string? Instagram, string? Twitter, string? LinkedIn, string? Facebook)
{
    /// <summary>The phone as a tel: link: digits only, with the leading + that carries the
    /// country code. Without it "+34 610…" dialled from abroad as a local number.</summary>
    public string? PhoneHref => string.IsNullOrWhiteSpace(Phone)
        ? null
        : "tel:" + (Phone.TrimStart().StartsWith('+') ? "+" : "") + new string(Phone.Where(char.IsDigit).ToArray());
}

public sealed record SiteBrand(string Name, string Tagline, string LogoLight, string LogoDark)
{
    public const string DefaultName = "Clay & Kiln";
    public const string DefaultTagline = "Ceramics made by hand";
    public const string DefaultLogoLight = "/img/logo-light.png";
    public const string DefaultLogoDark = "/img/logo-dark.png";
}

/// <summary>
/// Loads site settings once per request (scoped). Reads are resilient: if the
/// database is unavailable, empty values are returned so the site still renders.
/// </summary>
public sealed class SiteSettingsService(ApplicationDbContext db, ILogger<SiteSettingsService> logger)
{
    public const int DefaultMessageRetentionDays = 365;

    private Dictionary<string, string?>? _cache;

    private async Task<Dictionary<string, string?>> LoadAsync(CancellationToken cancellationToken)
    {
        if (_cache is not null)
        {
            return _cache;
        }

        try
        {
            _cache = await db.SiteSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load site settings.");
            _cache = new Dictionary<string, string?>();
        }

        return _cache;
    }

    public async Task<SiteContact> GetContactAsync(CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        string? Value(string key) => map.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;

        return new SiteContact(
            Value(SettingKeys.Address),
            Value(SettingKeys.Phone),
            Value(SettingKeys.Email),
            Value(SettingKeys.WhatsApp),
            Value(SettingKeys.Instagram),
            Value(SettingKeys.Twitter),
            Value(SettingKeys.LinkedIn),
            Value(SettingKeys.Facebook));
    }

    public async Task<SiteBrand> GetBrandAsync(CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        string Value(string key, string fallback) =>
            map.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

        return new SiteBrand(
            Value(SettingKeys.BrandName, SiteBrand.DefaultName),
            Value(SettingKeys.BrandTagline, SiteBrand.DefaultTagline),
            Value(SettingKeys.BrandLogoLight, SiteBrand.DefaultLogoLight),
            Value(SettingKeys.BrandLogoDark, SiteBrand.DefaultLogoDark));
    }

    /// <summary>How long form messages are kept before the retention job deletes them.</summary>
    public async Task<int> GetMessageRetentionDaysAsync(CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        return map.TryGetValue(SettingKeys.MessageRetentionDays, out var value)
            && int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            && parsed is >= 30 and <= 3650
                ? parsed
                : DefaultMessageRetentionDays;
    }

    public async Task<bool> IsMaintenanceAsync(CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        return map.TryGetValue(SettingKeys.Maintenance, out var value)
            && string.Equals(value, "on", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Whether visitors may see <paramref name="culture"/>. The default language always; any other culture
    /// once the fixed pages are complete in it (<see cref="Infrastructure.Localization.LanguageCoverage"/>).
    /// A failed read counts as "not published", the safe side for a language with no copy yet.
    /// </summary>
    public async Task<bool> IsCulturePublishedAsync(string culture, CancellationToken cancellationToken = default)
    {
        if (!Infrastructure.Localization.SupportedCultures.IsGated(culture))
        {
            return true;
        }

        return (await MissingTextAsync(culture, cancellationToken)) is { Count: 0 };
    }

    private Dictionary<(string Page, string Slot, string Culture), string?>? _slotTexts;

    /// <summary>
    /// The fixed-page texts <paramref name="culture"/> still lacks, for the gate above and for
    /// the panel's language list. Null when the texts could not be read.
    /// </summary>
    public async Task<IReadOnlyList<(string Page, string Slot)>?> MissingTextAsync(string culture, CancellationToken cancellationToken = default)
    {
        if (_slotTexts is null)
        {
            try
            {
                _slotTexts = await db.SectionContents
                    .AsNoTracking()
                    .Where(s => s.Culture != "")
                    .ToDictionaryAsync(s => (s.PageKey, s.SlotKey, s.Culture), s => s.Value, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not load section texts for the language check.");
                return null;
            }
        }

        var hidden = await HiddenPagesAsync(cancellationToken);
        return Infrastructure.Localization.LanguageCoverage.Missing(culture, _slotTexts, hidden);
    }

    /// <summary>
    /// The site pages the panel has taken offline (keys from
    /// <see cref="Infrastructure.SitePageVisibility.Hideable"/>). A failed read hides nothing:
    /// these pages were public before the switch existed, and a database hiccup should not
    /// make half the menu vanish.
    /// </summary>
    public async Task<IReadOnlySet<string>> HiddenPagesAsync(CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        return Infrastructure.SitePageVisibility.Hideable
            .Where(key => map.TryGetValue(SettingKeys.PageHidden(key), out var value)
                && string.Equals(value, "on", StringComparison.OrdinalIgnoreCase))
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>The cultures visitors may see, in <see cref="Infrastructure.Localization.SupportedCultures.All"/> order.</summary>
    public async Task<IReadOnlyList<string>> PublishedCulturesAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<string>();
        foreach (var culture in Infrastructure.Localization.SupportedCultures.All)
        {
            if (await IsCulturePublishedAsync(culture, cancellationToken))
            {
                result.Add(culture);
            }
        }

        return result;
    }
}
