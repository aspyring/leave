using System.Globalization;
using System.Text.Encodings.Web;
using Leave.Api.Data;
using MimeKit;

namespace Leave.Api.Notifications;

/// <summary>Projects only the persisted decision and account details needed to notify the owner.</summary>
/// <param name="Id">The committed request reference.</param>
/// <param name="Email">The employee's stored mailbox, not a manager-supplied address.</param>
/// <param name="Employee">The owner's display name.</param>
/// <param name="Manager">The deciding manager's display name.</param>
/// <param name="Type">The charged leave type.</param>
/// <param name="Start">The first local leave date.</param>
/// <param name="End">The last local leave date, inclusive.</param>
/// <param name="Period">The saved full or partial day.</param>
/// <param name="Days">The original reservation, independent of subsequent calendar changes.</param>
/// <param name="Status">The committed manager outcome.</param>
/// <param name="DecidedAt">The stored UTC decision instant.</param>
/// <param name="Reason">The employee-facing explanation for rejection only.</param>
public sealed record LeaveDecisionNotification(long Id, string Email, string Employee, string Manager,
    string Type, DateOnly Start, DateOnly End, LeaveDayPart Period, decimal Days, LeaveStatus Status,
    DateTime DecidedAt, string? Reason);

/// <summary>Renders both accessible MIME alternatives from the same labelled facts.</summary>
public static class LeaveDecisionEmailTemplate
{
    /// <summary>Uses the same date and time convention as the employee dashboard.</summary>
    private static readonly CultureInfo British = CultureInfo.GetCultureInfo("en-GB");

    /// <summary>Builds a single-recipient message. Only fixed wording and the reference enter the subject.</summary>
    /// <param name="item">The authoritative snapshot, never the browser payload.</param>
    /// <param name="options">The validated sender and application origin.</param>
    /// <returns>A multipart message with equivalent plain-text and HTML content.</returns>
    /// <exception cref="InvalidOperationException">The snapshot is not a complete manager decision.</exception>
    public static MimeMessage Render(LeaveDecisionNotification item, DecisionEmailOptions options)
    {
        var outcome = item.Status switch
        {
            LeaveStatus.Approved => "approved",
            LeaveStatus.Rejected when !string.IsNullOrWhiteSpace(item.Reason) => "rejected",
            _ => throw new InvalidOperationException("Incomplete manager decision.")
        };
        var approved = item.Status == LeaveStatus.Approved;
        var period = item.Period switch
        {
            LeaveDayPart.FullDay => "Full day",
            LeaveDayPart.Morning => "Morning",
            LeaveDayPart.Afternoon => "Afternoon",
            _ => throw new InvalidOperationException("Unknown leave period.")
        };
        var time = TimeZoneInfo.ConvertTimeFromUtc(item.DecidedAt,
            TimeZoneInfo.FindSystemTimeZoneById("Indian/Mauritius"));
        var dates = item.Start.ToString("d MMMM yyyy", British);
        if (item.Start != item.End) dates += " to " + item.End.ToString("d MMMM yyyy", British);
        var duration = item.Days.ToString("0.#", British) + (item.Days > 1 ? " working days" : " working day");
        var balance = approved
            ? "This leave was reserved when you submitted your request. No additional days have been deducted."
            : $"Your {item.Start.Year} {item.Type} leave balance has been credited with {duration}.";
        var link = options.ApplicationUrl + "/employee";
        var title = $"Leave request #{item.Id} {outcome}";
        var greeting = $"Hello {item.Employee},";
        var summary = $"Your {item.Type.ToLowerInvariant()} leave request has been {outcome}.";
        var facts = new List<(string Label, string Value)>
        {
            ("Reference", $"#{item.Id}"), ("Leave type", item.Type),
            (item.Start == item.End ? "Date" : "Dates", dates), ("Period", period), ("Duration", duration),
            (approved ? "Approved by" : "Rejected by", item.Manager),
            ("Decision time", time.ToString("d MMMM yyyy, HH:mm", British) + " Mauritius (UTC+4)")
        };
        if (!approved) facts.Add(("Reason for rejection", item.Reason!));

        var lines = string.Join("\n", facts.Select(row => $"{row.Label}: {row.Value}"));
        // Encode before inserting trusted line breaks. The plain-text part retains the literal explanation.
        static string Encode(string value) => HtmlEncoder.Default.Encode(value);
        var rows = string.Join("\n", facts.Select(row => $"""
            <tr>
              <th scope="row" style="text-align:left;vertical-align:top;padding:6px 14px 6px 0">{Encode(row.Label)}</th>
              <td style="padding:6px 0;overflow-wrap:anywhere">{string.Join("<br>", row.Value.ReplaceLineEndings("\n").Split('\n').Select(Encode))}</td>
            </tr>
            """));
        var colour = approved ? "#115e59" : "#991b1b";
        var body = new BodyBuilder
        {
            TextBody = $"""
                Leave Management

                {title}

                {greeting}

                {summary}

                {lines}

                Your leave balance
                {balance}

                View my leave requests: {link}

                Leave Management · Automated notification
                """,
            HtmlBody = $"""
                <!doctype html>
                <html lang="en"><body style="background:#f5f5f5;color:#171717;font:16px/1.5 Arial,sans-serif;margin:0;padding:16px">
                <main style="max-width:600px;margin:auto;background:white;padding:24px;border-top:5px solid {colour}">
                  <strong style="color:#134e4a">Leave Management</strong>
                  <h1 style="font-size:24px;color:{colour}">{Encode(title)}</h1>
                  <p>{Encode(greeting)}</p><p>{Encode(summary)}</p>
                  <table style="width:100%;font:inherit;color:inherit;border-collapse:collapse">{rows}</table>
                  <h2 style="font-size:18px">Your leave balance</h2><p>{Encode(balance)}</p>
                  <p><a style="color:#115e59;font-weight:bold" href="{Encode(link)}">View my leave requests</a></p>
                  <small>Leave Management · Automated notification</small>
                </main></body></html>
                """
        };
        var message = new MimeMessage { Subject = title, Body = body.ToMessageBody() };
        message.From.Add(new MailboxAddress(options.SenderName, options.SenderAddress));
        message.To.Add(new MailboxAddress(item.Employee, item.Email));
        return message;
    }
}
