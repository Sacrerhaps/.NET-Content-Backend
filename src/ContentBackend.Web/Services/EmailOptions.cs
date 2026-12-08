namespace ContentBackend.Web.Services;

/// <summary>SMTP settings, bound from the "Email" configuration section. Empty locally.</summary>
public sealed class EmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? User { get; set; }
    public string? Password { get; set; }

    /// <summary>The From address (for example studio@example.com).</summary>
    public string? From { get; set; }

    /// <summary>Where form notifications are delivered.</summary>
    public string? To { get; set; }

    /// <summary>Enough information to send to an explicitly supplied recipient.</summary>
    public bool IsDeliveryConfigured =>
        !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(From);

    /// <summary>Enough information to deliver the site's own form notifications.</summary>
    public bool IsNotificationConfigured =>
        IsDeliveryConfigured && !string.IsNullOrWhiteSpace(To);

    /// <summary>Compatibility name used by the admin status screens.</summary>
    public bool IsConfigured => IsNotificationConfigured;
}
