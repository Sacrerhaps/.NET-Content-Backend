using System.ComponentModel.DataAnnotations;
using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Pages.Admin;

public sealed class SettingsModel(
    ApplicationDbContext db,
    MediaLibraryService library,
    MediaService media) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public IReadOnlyList<MediaFile> Library { get; private set; } = [];


    /// <summary>
    /// Set for one render after a successful save. It travels in TempData rather than on
    /// the model because the post redirects: without the redirect a browser refresh would
    /// resubmit the whole settings form, which every other admin form already avoids.
    /// </summary>
    [TempData]
    public bool Saved { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Library = await library.ListAsync(cancellationToken);
        var map = await db.SiteSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        string? Value(string key) => map.TryGetValue(key, out var v) ? v : null;

        Input = new InputModel
        {
            BrandName = Value(SettingKeys.BrandName) ?? SiteBrand.DefaultName,
            BrandTagline = Value(SettingKeys.BrandTagline) ?? SiteBrand.DefaultTagline,
            BrandLogoLight = Value(SettingKeys.BrandLogoLight) ?? SiteBrand.DefaultLogoLight,
            BrandLogoDark = Value(SettingKeys.BrandLogoDark) ?? SiteBrand.DefaultLogoDark,
            Address = Value(SettingKeys.Address),
            Phone = Value(SettingKeys.Phone),
            Email = Value(SettingKeys.Email),
            WhatsApp = Value(SettingKeys.WhatsApp),
            Instagram = Value(SettingKeys.Instagram),
            Twitter = Value(SettingKeys.Twitter),
            LinkedIn = Value(SettingKeys.LinkedIn),
            Facebook = Value(SettingKeys.Facebook),
            MessageRetentionDays = int.TryParse(Value(SettingKeys.MessageRetentionDays), out var days)
                ? days
                : SiteSettingsService.DefaultMessageRetentionDays,
            Maintenance = string.Equals(Value(SettingKeys.Maintenance), "on", StringComparison.OrdinalIgnoreCase),
        };
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (WasPosted(nameof(InputModel.BrandName)) && string.IsNullOrWhiteSpace(Input.BrandName))
        {
            ModelState.AddModelError("Input.BrandName", "The brand name cannot be empty.");
        }

        if (!ModelState.IsValid)
        {
            Library = await library.ListAsync(cancellationToken);
            return Page();
        }

        await UpsertAsync(SettingKeys.BrandName, nameof(InputModel.BrandName), Input.BrandName, cancellationToken);
        await UpsertAsync(SettingKeys.BrandTagline, nameof(InputModel.BrandTagline), Input.BrandTagline, cancellationToken);
        await UpsertAsync(SettingKeys.BrandLogoLight, nameof(InputModel.BrandLogoLight), Input.BrandLogoLight, cancellationToken);
        await UpsertAsync(SettingKeys.BrandLogoDark, nameof(InputModel.BrandLogoDark), Input.BrandLogoDark, cancellationToken);
        await UpsertAsync(SettingKeys.Address, nameof(InputModel.Address), Input.Address, cancellationToken);
        await UpsertAsync(SettingKeys.Phone, nameof(InputModel.Phone), Input.Phone, cancellationToken);
        await UpsertAsync(SettingKeys.Email, nameof(InputModel.Email), Input.Email, cancellationToken);
        await UpsertAsync(SettingKeys.WhatsApp, nameof(InputModel.WhatsApp), Input.WhatsApp, cancellationToken);
        await UpsertAsync(SettingKeys.Instagram, nameof(InputModel.Instagram), Input.Instagram, cancellationToken);
        await UpsertAsync(SettingKeys.Twitter, nameof(InputModel.Twitter), Input.Twitter, cancellationToken);
        await UpsertAsync(SettingKeys.LinkedIn, nameof(InputModel.LinkedIn), Input.LinkedIn, cancellationToken);
        await UpsertAsync(SettingKeys.Facebook, nameof(InputModel.Facebook), Input.Facebook, cancellationToken);
        await UpsertAsync(
            SettingKeys.MessageRetentionDays,
            nameof(InputModel.MessageRetentionDays),
            Input.MessageRetentionDays.ToString(System.Globalization.CultureInfo.InvariantCulture),
            cancellationToken);
        await UpsertAsync(
            SettingKeys.Maintenance,
            nameof(InputModel.Maintenance),
            Input.Maintenance ? "on" : "off",
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        Saved = true;
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUploadImageAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        var (ok, error, saved) = await media.SaveAsync(file, cancellationToken);
        if (!ok || saved is null)
        {
            return new JsonResult(new { ok = false, error = error ?? "Upload failed." }) { StatusCode = 400 };
        }

        return new JsonResult(new { ok = true, url = saved.Url, name = saved.OriginalName });
    }

    /// <summary>
    /// True when this POST body actually carried the field. Model binding cannot answer this:
    /// a field the request never mentioned arrives as null, exactly like a field the user
    /// deliberately emptied, so writing every property on every save let a partial POST erase
    /// settings whose inputs were never on the screen. The posted form is the authoritative
    /// record of what was sent, so presence is read from it rather than inferred from a model
    /// binder side effect such as a ModelState entry.
    /// </summary>
    private bool WasPosted(string propertyName)
    {
        // Field names carry the "Input." prefix because the page binds a nested Input object.
        // A request with no form body (blocked earlier by antiforgery) counts as sending nothing.
        return Request.HasFormContentType
            && Request.Form.ContainsKey($"{nameof(Input)}.{propertyName}");
    }

    /// <summary>
    /// Writes one setting, but only when the request carried its field. An empty posted value
    /// still clears the setting, which is how the admin removes a social address or a phone
    /// number. The maintenance checkbox is always carried: the checkbox tag helper renders a
    /// hidden companion field, so an unchecked box still posts the key and still saves "off".
    /// </summary>
    private async Task UpsertAsync(string key, string propertyName, string? value, CancellationToken cancellationToken)
    {
        if (!WasPosted(propertyName))
        {
            return;
        }

        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        var setting = await db.SiteSettings.FindAsync([key], cancellationToken);
        if (setting is null)
        {
            db.SiteSettings.Add(new SiteSetting { Key = key, Value = trimmed });
        }
        else
        {
            setting.Value = trimmed;
        }
    }

    public sealed class InputModel
    {
        // Not [Required]: this form saves only the fields a request carries (WasPosted), and
        // an attribute would reject every partial save. Emptiness is checked in OnPostAsync,
        // and only when the field was actually sent.
        [Display(Name = "Brand name")]
        public string? BrandName { get; set; }

        [Display(Name = "Brand tagline")]
        public string? BrandTagline { get; set; }

        [Display(Name = "Logo for light backgrounds")]
        public string? BrandLogoDark { get; set; }

        [Display(Name = "Logo for dark backgrounds")]
        public string? BrandLogoLight { get; set; }

        [Display(Name = "Address")]
        public string? Address { get; set; }

        [Display(Name = "Phone")]
        public string? Phone { get; set; }

        [EmailAddress(ErrorMessage = "The email address is not valid.")]
        [Display(Name = "Email")]
        public string? Email { get; set; }

        [Display(Name = "WhatsApp (number)")]
        public string? WhatsApp { get; set; }

        // Social addresses: an empty one leaves its icon out of the footer, because an icon
        // that goes nowhere tells the visitor something untrue.
        [Url(ErrorMessage = "Enter a valid address (starting with https://).")]
        [Display(Name = "Instagram address")]
        public string? Instagram { get; set; }

        [Url(ErrorMessage = "Enter a valid address (starting with https://).")]
        [Display(Name = "X (Twitter) address")]
        public string? Twitter { get; set; }

        [Url(ErrorMessage = "Enter a valid address (starting with https://).")]
        [Display(Name = "LinkedIn address")]
        public string? LinkedIn { get; set; }

        [Url(ErrorMessage = "Enter a valid address (starting with https://).")]
        [Display(Name = "Facebook address")]
        public string? Facebook { get; set; }

        [Range(30, 3650, ErrorMessage = "The retention period must be between 30 and 3650 days.")]
        [Display(Name = "Message retention (days)")]
        public int MessageRetentionDays { get; set; } = SiteSettingsService.DefaultMessageRetentionDays;

        [Display(Name = "Maintenance mode")]
        public bool Maintenance { get; set; }
    }
}
