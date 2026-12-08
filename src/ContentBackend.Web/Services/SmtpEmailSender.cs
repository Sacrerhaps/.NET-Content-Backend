using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;

namespace ContentBackend.Web.Services;

/// <summary>
/// Sends notifications over SMTP when configured. With no SMTP settings (local
/// development) it logs and returns, so callers can always await it safely.
/// </summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public Task SendAsync(string subject, string body, CancellationToken cancellationToken = default)
    {
        if (!_options.IsNotificationConfigured)
        {
            logger.LogInformation("Form notification email is not configured; skipping {Subject}.", subject);
            return Task.CompletedTask;
        }

        return SendToAsync(_options.To!, subject, body, cancellationToken);
    }

    public async Task SendToAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (!_options.IsDeliveryConfigured || string.IsNullOrWhiteSpace(recipient))
        {
            logger.LogInformation("Email is not configured; skipping notification {Subject}.", subject);
            return;
        }

        using var client = new SmtpClient(_options.Host!, _options.Port)
        {
            EnableSsl = _options.EnableSsl,
            Credentials = new NetworkCredential(_options.User, _options.Password),
            // SMTPUTF8 (RFC 6531) lets addresses with non-ASCII letters in the local part
            // appear in the SMTP envelope. The default SevenBit mode cannot carry them.
            DeliveryFormat = SmtpDeliveryFormat.International,
            // The default is 100 s, and the contact form sends two messages in a row. With a
            // wrong port or blocked outbound SMTP a visitor would wait minutes for the page
            // (the message itself is already saved by then). Fail fast and log instead.
            Timeout = 15_000,
        };

        using var message = new MailMessage(_options.From!, recipient, subject, body)
        {
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            HeadersEncoding = Encoding.UTF8,
        };
        await client.SendMailAsync(message, cancellationToken);
    }
}
