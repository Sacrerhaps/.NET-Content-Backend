using Microsoft.AspNetCore.Identity;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// Turkish messages for the Identity validation errors the admin panel can hit (password
/// policy and duplicate or invalid e-mail). Optional: enabled with the configuration key
/// <c>Localization:IdentityErrors</c> set to <c>tr</c>. The default is Identity's own English
/// wording.
/// </summary>
public sealed class TurkishIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => new()
    {
        Code = nameof(PasswordTooShort),
        Description = $"Parola en az {length} karakter olmalı.",
    };

    public override IdentityError PasswordRequiresNonAlphanumeric() => new()
    {
        Code = nameof(PasswordRequiresNonAlphanumeric),
        Description = "Parola en az bir simge içermeli (örnek: ! ? * .).",
    };

    public override IdentityError PasswordRequiresDigit() => new()
    {
        Code = nameof(PasswordRequiresDigit),
        Description = "Parola en az bir rakam içermeli.",
    };

    public override IdentityError PasswordRequiresLower() => new()
    {
        Code = nameof(PasswordRequiresLower),
        Description = "Parola en az bir küçük harf içermeli.",
    };

    public override IdentityError PasswordRequiresUpper() => new()
    {
        Code = nameof(PasswordRequiresUpper),
        Description = "Parola en az bir büyük harf içermeli.",
    };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => new()
    {
        Code = nameof(PasswordRequiresUniqueChars),
        Description = $"Parola en az {uniqueChars} farklı karakter içermeli.",
    };

    public override IdentityError DuplicateEmail(string email) => new()
    {
        Code = nameof(DuplicateEmail),
        Description = $"{email} zaten kayıtlı.",
    };

    public override IdentityError DuplicateUserName(string userName) => new()
    {
        Code = nameof(DuplicateUserName),
        Description = $"{userName} zaten kayıtlı.",
    };

    public override IdentityError InvalidEmail(string? email) => new()
    {
        Code = nameof(InvalidEmail),
        Description = "E-posta adresi geçersiz.",
    };

    /// <summary>
    /// Identity raises this when the login name holds a character outside
    /// <c>User.AllowedUserNameCharacters</c>. The login name is the e-mail address and no
    /// user name field exists on any screen, so the message names the e-mail field and
    /// says which characters are allowed.
    /// </summary>
    public override IdentityError InvalidUserName(string? userName) => new()
    {
        Code = nameof(InvalidUserName),
        Description = "E-posta adresi yalnızca harf, rakam ve @ . _ - + işaretlerini "
            + "içerebilir. Türkçe harfler (ç, ğ, ı, İ, ö, ş, ü) kullanılabilir, "
            + "başka alfabelerin harfleri kullanılamaz.",
    };
}
