using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Leave.Api.Notifications;

/// <summary>Submits one prepared decision message or reports the failure to the post-commit caller.</summary>
public interface IEmailSender
{
    /// <summary>Attempts delivery once. A lost acknowledgement does not justify replaying the message.</summary>
    /// <param name="message">A single employee's multipart notification.</param>
    /// <param name="token">The remaining notification deadline and host shutdown signal.</param>
    /// <returns>A task completing when the transport accepts the message or reports an error.</returns>
    Task SendAsync(MimeMessage message, CancellationToken token);
}

/// <summary>Connects only to the explicitly validated local capture service, without credentials.</summary>
/// <param name="settings">Startup-validated assessment settings.</param>
public sealed class SmtpEmailSender(IOptions<DecisionEmailOptions> settings) : IEmailSender
{
    /// <inheritdoc />
    public async Task SendAsync(MimeMessage message, CancellationToken token)
    {
        var options = settings.Value;
        // A short-lived client avoids shared connection state between concurrent manager decisions.
        using var client = new SmtpClient();
        using (var connect = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            connect.CancelAfter(TimeSpan.FromSeconds(options.ConnectTimeoutSeconds));
            await client.ConnectAsync(options.SmtpHost, options.SmtpPort, SecureSocketOptions.None, connect.Token);
        }
        using var send = CancellationTokenSource.CreateLinkedTokenSource(token);
        send.CancelAfter(TimeSpan.FromSeconds(options.SendTimeoutSeconds));
        await client.SendAsync(message, send.Token);
        // Disposal closes the socket without waiting for another server round trip after acceptance.
    }
}
