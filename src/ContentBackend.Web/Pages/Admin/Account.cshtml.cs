using System.ComponentModel.DataAnnotations;
using ContentBackend.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ContentBackend.Web.Pages.Admin;

/// <summary>
/// The signed-in administrator's own sign-in details: password and login e-mail.
///
/// The panel has no account management, so this is the only place a password can be
/// changed without the reset e-mail. That matters at handover: the new owner receives the
/// panel with a password someone else chose and must be able to replace it, and the seeded
/// address is often not a real mailbox, so "forgot password" alone could leave them locked
/// out.
/// </summary>
public sealed class AccountModel(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : PageModel
{
    public string? CurrentEmail { get; private set; }

    [TempData]
    public string? Notice { get; set; }

    [BindProperty]
    public PasswordInput Password { get; set; } = new();

    [BindProperty]
    public EmailInput Email { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        CurrentEmail = user.Email;
        return Page();
    }

    public async Task<IActionResult> OnPostPasswordAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        CurrentEmail = user.Email;
        ModelState.Clear();
        if (!TryValidateModel(Password, nameof(Password)))
        {
            return Page();
        }

        var result = await users.ChangePasswordAsync(user, Password.Current!, Password.New!);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("Password", error.Description);
            }

            return Page();
        }

        // Changing the password rotates the security stamp; re-issue the cookie so this
        // browser stays signed in while every other session is logged out.
        await signIn.RefreshSignInAsync(user);
        Notice = "Your password was updated. Sessions on other devices are signed out.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEmailAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        CurrentEmail = user.Email;
        ModelState.Clear();
        if (!TryValidateModel(Email, nameof(Email)))
        {
            return Page();
        }

        if (!await users.CheckPasswordAsync(user, Email.CurrentPassword!))
        {
            ModelState.AddModelError("Email", "The current password is wrong.");
            return Page();
        }

        var newEmail = Email.New!.Trim();
        if (string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase))
        {
            Notice = "That is already your sign-in email.";
            return RedirectToPage();
        }

        // The login name IS the e-mail address (see Program.cs), so both move together.
        var result = await users.SetEmailAsync(user, newEmail);
        if (result.Succeeded)
        {
            result = await users.SetUserNameAsync(user, newEmail);
        }

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("Email", error.Description);
            }

            return Page();
        }

        user.EmailConfirmed = true;
        await users.UpdateAsync(user);
        await signIn.RefreshSignInAsync(user);
        Notice = $"Your sign-in email is now {newEmail}. Use it from now on; password reset links go there too.";
        return RedirectToPage();
    }

    public sealed class PasswordInput
    {
        [Required(ErrorMessage = "Enter your current password.")]
        [DataType(DataType.Password)]
        public string? Current { get; set; }

        [Required(ErrorMessage = "Enter the new password.")]
        [DataType(DataType.Password)]
        public string? New { get; set; }

        [Required(ErrorMessage = "Enter the new password again.")]
        [Compare(nameof(New), ErrorMessage = "The two new passwords are not the same.")]
        [DataType(DataType.Password)]
        public string? Confirm { get; set; }
    }

    public sealed class EmailInput
    {
        // Not [EmailAddress]: extra letters can be allowed in login names (see Program.cs)
        // and the attribute's pattern is ASCII-minded. Identity's user-name rules still apply.
        [Required(ErrorMessage = "Enter the new email address.")]
        [RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", ErrorMessage = "Enter a valid email address.")]
        public string? New { get; set; }

        [Required(ErrorMessage = "Enter your current password to confirm.")]
        [DataType(DataType.Password)]
        public string? CurrentPassword { get; set; }
    }
}
