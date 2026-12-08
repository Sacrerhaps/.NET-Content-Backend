using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ContentBackend.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

public sealed class SmtpEmailSenderTests
{
    [Fact]
    public async Task International_recipient_is_sent_with_smtputf8()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var commands = new ConcurrentQueue<string>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        try
        {
            var server = RunSmtpServerAsync(listener, commands, timeout.Token);
            var options = Options.Create(new EmailOptions
            {
                Host = IPAddress.Loopback.ToString(),
                Port = port,
                EnableSsl = false,
                From = "site@example.test",
            });
            var sender = new SmtpEmailSender(options, NullLogger<SmtpEmailSender>.Instance);

            await sender.SendToAsync(
                "zoë@example.test",
                "Password reset",
                "Body with accents: café",
                timeout.Token);
            await server;
        }
        finally
        {
            listener.Stop();
        }

        Assert.Contains(commands, command =>
            command.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase)
            && command.Contains("SMTPUTF8", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(commands, command =>
            command.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase)
            && command.Contains("zoë@example.test", StringComparison.Ordinal));
    }

    private static async Task RunSmtpServerAsync(
        TcpListener listener,
        ConcurrentQueue<string> commands,
        CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, false, leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
        {
            NewLine = "\r\n",
            AutoFlush = true,
        };

        await writer.WriteLineAsync("220 localhost ESMTP".AsMemory(), cancellationToken);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            commands.Enqueue(line);
            if (line.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("250-localhost".AsMemory(), cancellationToken);
                await writer.WriteLineAsync("250-SMTPUTF8".AsMemory(), cancellationToken);
                await writer.WriteLineAsync("250-8BITMIME".AsMemory(), cancellationToken);
                await writer.WriteLineAsync("250 SIZE 1048576".AsMemory(), cancellationToken);
            }
            else if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>".AsMemory(), cancellationToken);
                while (await reader.ReadLineAsync(cancellationToken) is { } dataLine && dataLine != ".")
                {
                    // Consume the MIME message. Envelope commands above are the assertion target.
                }

                await writer.WriteLineAsync("250 queued".AsMemory(), cancellationToken);
            }
            else if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
            {
                await writer.WriteLineAsync("221 bye".AsMemory(), cancellationToken);
                break;
            }
            else
            {
                await writer.WriteLineAsync("250 ok".AsMemory(), cancellationToken);
            }
        }
    }
}
