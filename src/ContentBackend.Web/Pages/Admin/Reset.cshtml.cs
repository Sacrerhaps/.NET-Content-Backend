using System.ComponentModel.DataAnnotations;
using System.Text;
using ContentBackend.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace ContentBackend.Web.Pages.Admin;

/// <summary>
/// Consumes the emailed reset link (email + Base64Url token) and sets a new password
/// via ASP.NET Identity, which enforces the configured password policy.
/// </summary>
[EnableRateLimiting("login")]
public sealed class ResetModel(UserManager<ApplicationUser> userManager) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Done { get; private set; }

    public IActionResult OnGet(string? email, string? code)
    {
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(code))
        {
            return RedirectToPage("/Admin/Login");
        }

        Input.Email = email;
        Input.Code = code;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await userManager.FindByEmailAsync(Input.Email!);
        string? token = null;
        if (user is not null)
        {
            try
            {
                token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(Input.Code!));
            }
            catch (FormatException)
            {
                token = null;
            }
        }

        if (user is null || token is null)
        {
            // Don't reveal which part failed.
            ModelState.AddModelError(string.Empty, "The link is not valid or has expired. Please ask for a new reset.");
            return Page();
        }

        var result = await userManager.ResetPasswordAsync(user, token, Input.Password!);
        if (result.Succeeded)
        {
            Done = true;
            return Page();
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return Page();
    }

    public sealed class InputModel
    {
        [Required]
        [EmailAddress]
        public string? Email { get; set; }

        [Required]
        public string? Code { get; set; }

        [Required(ErrorMessage = "Enter a new password.")]
        [DataType(DataType.Password)]
        [StringLength(100, MinimumLength = 12, ErrorMessage = "The password must be at least 12 characters.")]
        [Display(Name = "New password")]
        public string? Password { get; set; }

        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
        [Display(Name = "New password (again)")]
        public string? ConfirmPassword { get; set; }
    }
}
