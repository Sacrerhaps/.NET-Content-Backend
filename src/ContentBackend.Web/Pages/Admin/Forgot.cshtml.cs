using System.ComponentModel.DataAnnotations;
using System.Text;
using ContentBackend.Web.Data;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace ContentBackend.Web.Pages.Admin;

/// <summary>
/// "Forgot password": emails a reset link built from an ASP.NET Identity token.
/// The response is always the same so the form never reveals whether an address is
/// registered. Rate-limited like the login POST.
/// </summary>
[EnableRateLimiting("login")]
public sealed class ForgotModel(
    UserManager<ApplicationUser> userManager,
    IEmailSender email,
    IOptions<EmailOptions> emailOptions,
    ILogger<ForgotModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Sent { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Same outcome whether or not the address exists (no account enumeration).
        Sent = true;

        var user = await userManager.FindByEmailAsync(Input.Email!);
        if (user is null)
        {
            return Page();
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var resetUrl = Url.Page("/Admin/Reset", pageHandler: null,
            values: new { email = Input.Email, code }, protocol: Request.Scheme)!;

        var body = $"Hello,\n\nUse the link below to reset your admin password:\n\n{resetUrl}\n\nIf you did not ask for this, you can ignore this email. The link expires shortly.";

        try
        {
            await email.SendToAsync(Input.Email!, "Admin password reset", body, cancellationToken);
        }
        catch (Exception ex)
        {
            // The generic "we sent a link" message already showed; a failed send must not error the user.
            logger.LogWarning(ex, "Password reset email failed to send.");
        }

        // Without SMTP (local/dev) the email is a no-op, so surface the link in the logs
        // for the operator. In production (SMTP configured) the token stays out of the logs.
        if (!emailOptions.Value.IsDeliveryConfigured)
        {
            logger.LogWarning("SMTP not configured; password reset link for {Email}: {ResetUrl}", Input.Email, resetUrl);
        }

        return Page();
    }

    public sealed class InputModel
    {
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "The email address is not valid.")]
        public string? Email { get; set; }
    }
}
