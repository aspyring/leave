using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Exercises the real decision endpoint and post-commit projection with an isolated sender per case.</summary>
public sealed class LeaveDecisionNotificationTests : NotificationFixture
{
    /// <summary>Verifies the correct owner, saved explanation and original charge, not today's working-day count.</summary>
    /// <param name="action">The terminal manager operation.</param>
    /// <param name="employee">The synthetic owner number.</param>
    [Theory]
    [InlineData("approve", 1)]
    [InlineData("reject", 2)]
    public async Task OnlyCommittedDecisionNotifiesTheOwner(string action, int employee)
    {
        Clock.Now = Now;
        using var manager = await SignInAsync(this, "manager");
        // A one-day historical charge over three ordinary weekdays exposes any attempted recalculation.
        var id = await SeedAsync(this, new(2027, 4, 12), new(2027, 4, 14), account: $"employee{employee}");
        const string reason = "Private <coverage> & review";
        object input = action == "approve" ? new { reviewedVersion = 1 } : new { reviewedVersion = 1, reason = $"  {reason}  " };
        using var response = await DecideAsync(manager, id, action, input);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await ReadRequestAsync(this, id);
        using var duplicate = await DecideAsync(manager, id, action, input);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var message = Assert.Single(Attempts);
        var owner = Assert.Single(message.To.Mailboxes);
        Assert.Equal($"employee{employee}@example.test", owner.Address);
        Assert.Equal($"Demo Employee {employee}", owner.Name);
        Assert.Equal($"Leave request #{id} {saved.Status.ToString().ToLowerInvariant()}", message.Subject);
        Assert.Contains("Demo Manager", message.TextBody);
        Assert.Contains("1 February 2027, 16:00 Mauritius", message.TextBody);
        Assert.Contains("Duration: 1 working day\n", message.TextBody!.ReplaceLineEndings("\n"));
        if (action == "reject")
        {
            Assert.Equal(reason, saved.RejectionReason);
            Assert.Contains($"Reason for rejection: {reason}", message.TextBody);
            Assert.Contains("&lt;coverage&gt; &amp; review", message.HtmlBody);
        }
        else Assert.DoesNotContain("Reason for rejection", message.TextBody);
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>Neither a reservation, a rejected operation nor employee cancellation is a manager decision.</summary>
    [Fact]
    public async Task NonDecisionsAndDeniedOperationsNeverSend()
    {
        Clock.Now = Now;
        using var owner = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        using var anonymous = Factory.CreateClient();
        using var created = await SubmitAsync(owner, Submission("2027-04-12", "2027-04-12"));
        var request = (await created.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        var id = request.Id;
        var input = new { reviewedVersion = request.Version };
        Assert.Equal(HttpStatusCode.Unauthorized, (await DecideAsync(anonymous, id, "approve", input)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DecideAsync(owner, id, "approve", input)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AuthTests.SendPostAsync(manager, $"{Requests}/{id}/approve",
            JsonContent.Create(input), csrf: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AuthTests.SendPostAsync(manager, $"{Requests}/{id}/approve",
            JsonContent.Create(input), origin: "https://other.example.test")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await DecideAsync(manager, id, "approve",
            new { reviewedVersion = 1, recipient = "another@example.test" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await DecideAsync(manager, id, "reject",
            new { reviewedVersion = 1, reason = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await DecideAsync(manager, id, "approve", new { reviewedVersion = 2 })).StatusCode);
        using var cancelled = await CancelAsync(owner, id, request.Version);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Empty(Attempts);
        await BalanceAssertions.CheckAsync(this);
    }
}
