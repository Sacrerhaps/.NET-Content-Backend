namespace ContentBackend.Web.Data;

/// <summary>
/// The authorization role. The panel has exactly one kind of user, the administrator:
/// there is no account management and no delegated access. The role still exists so the
/// admin area can require it explicitly instead of trusting any authenticated cookie.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = [Admin];
}
