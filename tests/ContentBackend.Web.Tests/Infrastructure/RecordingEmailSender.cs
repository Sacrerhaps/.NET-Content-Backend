using System.Collections.Concurrent;
using ContentBackend.Web.Services;

namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>
/// Test double for <see cref="IEmailSender"/>. Records every send so tests can assert
/// that notifications and auto-replies actually fire, and can be told to throw so the
/// "save first, email best-effort" guarantee is exercised (a form submission must
/// survive an SMTP outage). Shared within a sequential collection, so no locking of
/// the toggle is needed beyond the thread-safe queue.
/// </summary>
public sealed class RecordingEmailSender : IEmailSender
{
    public sealed record Message(string? Recipient, string Subject, string Body);

    private readonly ConcurrentQueue<Message> _sent = new();

    public IReadOnlyList<Message> Sent => _sent.ToArray();

    /// <summary>When true every send throws, simulating an SMTP failure.</summary>
    public bool ShouldThrow { get; set; }

    public void Clear() => _sent.Clear();

    public Task SendAsync(string subject, string body, CancellationToken cancellationToken = default)
    {
        if (ShouldThrow)
        {
            throw new InvalidOperationException("Simulated SMTP failure.");
        }

        _sent.Enqueue(new Message(null, subject, body));
        return Task.CompletedTask;
    }

    public Task SendToAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (ShouldThrow)
        {
            throw new InvalidOperationException("Simulated SMTP failure.");
        }

        _sent.Enqueue(new Message(recipient, subject, body));
        return Task.CompletedTask;
    }
}
