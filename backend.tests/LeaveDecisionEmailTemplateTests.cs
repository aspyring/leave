using Leave.Api.Data;
using Leave.Api.Notifications;
using MimeKit;

namespace Leave.Api.Tests;

/// <summary>Exercises both alternatives without a database, network or machine-local time zone.</summary>
public sealed class LeaveDecisionEmailTemplateTests
{
    /// <summary>Uses names containing markup and an instant just after local midnight.</summary>
    private static readonly LeaveDecisionNotification Example = new(42, "employee1@example.test", "A <B>", "M & N",
        "Annual", new(2027, 3, 16), new(2027, 3, 16), LeaveDayPart.FullDay, 1, LeaveStatus.Approved,
        new DateTime(2026, 12, 21, 20, 30, 0, DateTimeKind.Utc), null);

    /// <summary>Checks the original charge rather than a calendar-derived estimate and omits approval reasons.</summary>
    /// <param name="period">The saved full or partial day.</param>
    /// <param name="label">The expected human-readable period.</param>
    /// <param name="days">The saved reservation.</param>
    /// <param name="duration">The expected singular or plural wording.</param>
    [Theory]
    [InlineData(LeaveDayPart.FullDay, "Full day", 1, "1 working day")]
    [InlineData(LeaveDayPart.FullDay, "Full day", 3, "3 working days")]
    [InlineData(LeaveDayPart.Morning, "Morning", 0.5, "0.5 working day")]
    [InlineData(LeaveDayPart.Afternoon, "Afternoon", 0.5, "0.5 working day")]
    public void ApprovedAlternativesAgree(LeaveDayPart period, string label, decimal days, string duration)
    {
        var message = LeaveDecisionEmailTemplate.Render(Example with
        {
            Period = period, Days = days, Reason = "must not appear",
            End = days > 1 ? Example.Start.AddDays(2) : Example.Start
        }, DecisionEmailOptionsTests.Local);
        Assert.IsType<MultipartAlternative>(message.Body);
        Assert.Equal("Leave request #42 approved", message.Subject);
        Assert.Equal(Example.Email, Assert.Single(message.To.Mailboxes).Address);
        Assert.Equal("leave@example.test", Assert.Single(message.From.Mailboxes).Address);
        Assert.Contains("A &lt;B&gt;", message.HtmlBody);
        Assert.Contains("M &amp; N", message.HtmlBody);
        Assert.Contains("Hello A <B>", message.TextBody);
        Assert.Contains(days > 1 ? "Dates: 16 March 2027 to 18 March 2027" : "Date: 16 March 2027", message.TextBody);
        foreach (var part in new[] { message.TextBody, message.HtmlBody })
        {
            Assert.Contains(label, part);
            Assert.Contains(duration, part);
            Assert.Contains("22 December 2026, 00:30 Mauritius", part);
            Assert.Contains("No additional days", part);
            Assert.Contains("http://localhost:3026/employee", part);
            Assert.DoesNotContain("must not appear", part);
            Assert.DoesNotContain("Reason for rejection", part);
        }
    }

    /// <summary>Preserves literal text and line breaks without interpreting the explanation as HTML.</summary>
    [Fact]
    public void RejectionEscapesOnlyTheHtmlAlternative()
    {
        const string reason = "<img src=x> & review\r\nSecond line";
        var message = LeaveDecisionEmailTemplate.Render(Example with
        {
            Status = LeaveStatus.Rejected, Reason = reason
        }, DecisionEmailOptionsTests.Local);
        Assert.Contains(reason, message.TextBody);
        Assert.Contains("&lt;img src=x&gt; &amp; review<br>Second line", message.HtmlBody);
        Assert.DoesNotContain("<img", message.HtmlBody);
        Assert.Contains("2027 Annual leave balance has been credited with 1 working day", message.TextBody);
    }
}
