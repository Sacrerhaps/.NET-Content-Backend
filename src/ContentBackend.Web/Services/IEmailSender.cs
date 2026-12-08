namespace ContentBackend.Web.Services;

/// <summary>Sends plain-text notification emails. Delivery is best-effort.</summary>
public interface IEmailSender
{
    /// <summary>Sends to the configured notification address (info@…).</summary>
    Task SendAsync(string subject, string body, CancellationToken cancellationToken = default);

    /// <summary>Sends to a specific recipient (e.g. the form sender, for an auto-reply).</summary>
    Task SendToAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default);
}
