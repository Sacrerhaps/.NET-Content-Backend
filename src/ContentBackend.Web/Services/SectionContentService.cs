using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure.Localization;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Services;

/// <summary>
/// Reads the values an editor has set for the slots a fixed page declares.
///
/// Loaded once per request (scoped) and resilient in the same way as
/// <see cref="SiteSettingsService"/>: if the database is unreachable the page still
/// renders, because every slot carries the path that used to be compiled into it.
/// </summary>
public sealed class SectionContentService(ApplicationDbContext db, ILogger<SectionContentService> logger)
{
    private Dictionary<(string Page, string Slot, string Culture), string?>? _cache;

    private async Task<Dictionary<(string, string, string), string?>> LoadAsync(CancellationToken cancellationToken)
    {
        if (_cache is not null)
        {
            return _cache;
        }

        try
        {
            _cache = await db.SectionContents
                .ToDictionaryAsync(s => (s.PageKey, s.SlotKey, s.Culture), s => s.Value, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load section content.");
            _cache = [];
        }

        return _cache;
    }

    /// <summary>
    /// The image for a slot: what the editor chose, or the default the page was written
    /// with. An unknown slot returns an empty string rather than throwing, so a typo in a
    /// view degrades to a missing image instead of a broken page.
    /// </summary>
    public async Task<string> ImageAsync(string pageKey, string slotKey, CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        if (map.TryGetValue((pageKey, slotKey, string.Empty), out var value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return SectionSlots.FindSlot(pageKey, slotKey)?.Default ?? string.Empty;
    }

    /// <summary>
    /// The text for a slot in the language being shown.
    ///
    /// Looks for the visitor's language first, then the wording compiled in for that
    /// language, then the default language. That order means a page keeps reading correctly
    /// the moment a slot is declared and before anyone has typed anything into it, and a
    /// half-translated site falls back to the default language rather than to an empty
    /// heading.
    /// </summary>
    public async Task<string> TextAsync(string pageKey, string slotKey, CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        var culture = System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName;

        if (map.TryGetValue((pageKey, slotKey, culture), out var mine) && !string.IsNullOrWhiteSpace(mine))
        {
            return mine;
        }

        var slot = SectionSlots.FindSlot(pageKey, slotKey);
        if (slot is null)
        {
            return string.Empty;
        }

        // A compiled default in the requested language comes before anything the editor
        // typed in another one.
        if (slot.TranslationFor(culture) is { } localizedDefault)
        {
            return localizedDefault;
        }

        if (map.TryGetValue((pageKey, slotKey, SupportedCultures.Default), out var baseText) && !string.IsNullOrWhiteSpace(baseText))
        {
            return baseText;
        }

        return slot.Default;
    }

    /// <summary>
    /// What the editor saved for this slot in the language being shown, and nothing else:
    /// no fallback, no default. For texts whose default is generated rather than written,
    /// where "nobody edited this" has to stay distinguishable from "somebody wrote this".
    /// </summary>
    public async Task<string?> OwnTextAsync(string pageKey, string slotKey, CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        var culture = System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
        return map.TryGetValue((pageKey, slotKey, culture), out var mine) && !string.IsNullOrWhiteSpace(mine) ? mine : null;
    }

    /// <summary>Every slot of a page at once, for views that need several.</summary>
    public async Task<Dictionary<string, string>> PageAsync(string pageKey, CancellationToken cancellationToken = default)
    {
        var map = await LoadAsync(cancellationToken);
        var page = SectionSlots.Find(pageKey);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (page is null)
        {
            return result;
        }

        var culture = System.Globalization.CultureInfo.CurrentCulture.TwoLetterISOLanguageName;
        foreach (var slot in page.Slots)
        {
            if (slot.IsText)
            {
                result[slot.Key] = await TextAsync(pageKey, slot.Key, cancellationToken);
                continue;
            }

            result[slot.Key] = map.TryGetValue((pageKey, slot.Key, string.Empty), out var v) && !string.IsNullOrWhiteSpace(v)
                ? v
                : slot.Default;
        }

        return result;
    }
}
