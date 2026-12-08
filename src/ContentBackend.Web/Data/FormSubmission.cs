namespace ContentBackend.Web.Data;

/// <summary>
/// A message received through a public form. Saved first, so a submission is never
/// lost even if the notification email fails; the admin reviews these in the panel.
/// </summary>
public sealed class FormSubmission
{
    public int Id { get; set; }

    /// <summary>"contact" or "partner".</summary>
    public string Kind { get; set; } = "contact";

    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Company { get; set; }
    public string? Location { get; set; }
    public string? Message { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsRead { get; set; }
}
