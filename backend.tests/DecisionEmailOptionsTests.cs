using Leave.Api.Notifications;

namespace Leave.Api.Tests;

/// <summary>Guards the only permitted plaintext transport and trusted dashboard link.</summary>
public sealed class DecisionEmailOptionsTests
{
    /// <summary>Represents a separate local frontend port, as used by isolated Compose projects.</summary>
    internal const string Origin = "http://localhost:3026";

    /// <summary>Builds a known good local policy for focused validation and composition tests.</summary>
    internal static readonly DecisionEmailOptions Local = new()
    {
        Enabled = true, SmtpHost = "mailpit", SmtpPort = 1025, SecurityMode = "LocalMailpit",
        SenderAddress = "leave@example.test", SenderName = "Leave Management", ApplicationUrl = Origin
    };

    /// <summary>Neither a production host nor a changed endpoint can enable unencrypted delivery.</summary>
    [Fact]
    public void OnlyExplicitLocalCaptureIsAllowed()
    {
        Assert.True(new DecisionEmailOptions().IsValid("Production", Origin));
        Assert.True(Local.IsValid("LocalAssessment", Origin));
        Assert.False(Local.IsValid("Production", Origin));
        Assert.False(Local.IsValid("LocalAssessment", "http://localhost:3000"));
        foreach (var invalid in new[]
        {
            Local with { SmtpHost = "external.example.test" }, Local with { SmtpPort = 25 },
            Local with { SecurityMode = "" }, Local with { SenderAddress = "not an address" },
            Local with { SenderAddress = "a@example.test,b@example.test" },
            Local with { SenderName = "Name\r\nBcc: other@example.test" },
            Local with { ConnectTimeoutSeconds = 0 }, Local with { SendTimeoutSeconds = -1 },
            Local with { OverallTimeoutSeconds = 4 }, Local with { ApplicationUrl = "https://external.example.test" }
        })
        {
            Assert.False(invalid.IsValid("LocalAssessment", invalid.ApplicationUrl));
        }
    }
}
