using System.Globalization;
using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure.Localization;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Services;

/// <summary>
/// Returns the current culture's translation of a content field, falling back to
/// the default-language value stored on the entity. Translations for the active
/// culture are loaded once per request; default-language requests never hit the table.
/// </summary>
public sealed class ContentLocalizer(ApplicationDbContext db)
{
    private Dictionary<(string, int, string), string>? _cache;
    private string? _loadedCulture;

    public string T(string entityType, int id, string field, string? fallback)
    {
        var culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        if (string.Equals(culture, SupportedCultures.Default, StringComparison.OrdinalIgnoreCase))
        {
            return fallback ?? string.Empty;
        }

        if (_cache is null || _loadedCulture != culture)
        {
            _loadedCulture = culture;
            _cache = db.Translations
                .Where(t => t.Culture == culture)
                .ToDictionary(t => (t.EntityType, t.EntityId, t.Field), t => t.Value ?? string.Empty);
        }

        return _cache.TryGetValue((entityType, id, field), out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : fallback ?? string.Empty;
    }
}
