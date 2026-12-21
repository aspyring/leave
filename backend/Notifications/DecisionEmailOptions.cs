using System.Net.Mail;
using Leave.Api.Auth;

namespace Leave.Api.Notifications;

/// <summary>Restricts unencrypted, unauthenticated SMTP to the local assessment capture service.</summary>
public sealed record DecisionEmailOptions
{
    /// <summary>Requires explicit opt-in. Disabled hosts need no SMTP configuration.</summary>
    public bool Enabled { get; init; }
    /// <summary>Identifies the Compose service rather than an external SMTP host.</summary>
    public string SmtpHost { get; init; } = "";
    /// <summary>Identifies the internal capture listener, not the web interface.</summary>
    public int SmtpPort { get; init; }
    /// <summary>Requires an explicit local-only transport policy; no automatic TLS downgrade is available.</summary>
    public string SecurityMode { get; init; } = "";
    /// <summary>Contains one bare sender address, without a display name or list.</summary>
    public string SenderAddress { get; init; } = "";
    /// <summary>Names the application in the From header.</summary>
    public string SenderName { get; init; } = "";
    /// <summary>Matches the trusted browser origin, never a request header.</summary>
    public string ApplicationUrl { get; init; } = "";
    /// <summary>Bounds the SMTP handshake in seconds.</summary>
    public int ConnectTimeoutSeconds { get; init; } = 1;
    /// <summary>Bounds one submission to the capture server in seconds.</summary>
    public int SendTimeoutSeconds { get; init; } = 2;
    /// <summary>Limits the entire post-commit attempt, including its database read, in seconds.</summary>
    public int OverallTimeoutSeconds { get; init; } = 3;

    /// <summary>Checks configuration without probing Mailpit or making it a startup dependency.</summary>
    /// <param name="environment">The host environment selected at startup.</param>
    /// <param name="origin">The application origin already validated by browser security.</param>
    /// <returns>True for disabled delivery or an explicitly permitted local configuration.</returns>
    public bool IsValid(string environment, string origin) => !Enabled ||
        (environment == BrowserSecurity.LocalEnvironment && SecurityMode == "LocalMailpit"
         && SmtpHost == "mailpit" && SmtpPort == 1025
         && ApplicationUrl == origin && Uri.TryCreate(origin, UriKind.Absolute, out var uri)
         && uri.Host == "localhost" && uri.Scheme is "http" or "https"
         && !string.IsNullOrWhiteSpace(SenderName) && !SenderName.Any(char.IsControl)
         && !SenderAddress.Any(char.IsControl) && MailAddress.TryCreate(SenderAddress, out var address)
         && address.Address == SenderAddress
         && ConnectTimeoutSeconds is > 0 and <= 1 && SendTimeoutSeconds is > 0 and <= 2
         && OverallTimeoutSeconds is > 0 and <= 3);
}
