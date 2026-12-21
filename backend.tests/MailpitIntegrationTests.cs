using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using Leave.Api.Data;
using Leave.Api.Leave;
using Leave.Api.Notifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MimeKit;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Exercises the real MailKit transport against a private, disposable Mailpit inbox.</summary>
public sealed class MailpitIntegrationTests : ApiFixture
{
    /// <summary>Assigned by Docker before the first API client starts the test host.</summary>
    private int smtpPort;

    /// <inheritdoc />
    protected override void ConfigureTestServices(IServiceCollection services)
    {
        // Substitute only the test host's endpoint. Normal application settings cannot opt into arbitrary SMTP.
        services.AddSingleton(Options.Create(DecisionEmailOptionsTests.Local with
        {
            SmtpHost = "127.0.0.1", SmtpPort = smtpPort
        }));
    }

    /// <summary>Checks both recipients, the alternative bodies and MIME envelope, then takes SMTP offline.</summary>
    [Fact]
    public async Task RealSmtpCapturesOnlyCommittedDecisions()
    {
        await using var inbox = new ContainerBuilder("axllent/mailpit:v1.35.1")
            .WithEnvironment("MP_DISABLE_VERSION_CHECK", "true")
            .WithPortBinding(1025, true).WithPortBinding(8025, true)
            .WithCreateParameterModifier(parameters =>
            {
                // Host-executed tests need dynamic ports, but other machines must not reach either listener.
                foreach (var binding in parameters.HostConfig!.PortBindings.Values.SelectMany(value => value))
                    binding.HostIP = "127.0.0.1";
            })
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request =>
                request.ForPort(8025).ForPath("/api/v1/messages")))
            .Build();
        await inbox.StartAsync();
        smtpPort = inbox.GetMappedPublicPort(1025);
        using var http = new HttpClient
        {
            BaseAddress = new Uri($"http://127.0.0.1:{inbox.GetMappedPublicPort(8025)}/api/v1/"),
            Timeout = TimeSpan.FromSeconds(5)
        };
        Clock.Now = Now;
        using var manager = await SignInAsync(this, "manager");
        foreach (var number in new[] { 1, 2 })
        {
            var approved = number == 1;
            using var employee = await SignInAsync(this, $"employee{number}");
            using var submission = await SubmitAsync(employee, new
            {
                leaveTypeCode = "Annual", startDate = "2027-03-16", endDate = "2027-03-16",
                dayPart = approved ? "Morning" : "Afternoon"
            });
            submission.EnsureSuccessStatusCode();
            var saved = (await submission.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
            var action = approved ? "approve" : "reject";
            object input = approved ? new { reviewedVersion = saved.Version }
                : new { reviewedVersion = saved.Version, reason = "Review <dates> & cover" };
            using var result = await DecideAsync(manager, saved.Id, action, input);
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            using var duplicate = await DecideAsync(manager, saved.Id, action, input);
            Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

            var subject = $"Leave request #{saved.Id} {(approved ? "approved" : "rejected")}";
            var id = await FindMessageAsync(http, subject, number);
            var message = await http.GetFromJsonAsync<JsonElement>($"message/{id}");
            Assert.Equal($"employee{number}@example.test",
                Assert.Single(message.GetProperty("To").EnumerateArray()).GetProperty("Address").GetString());
            var text = message.GetProperty("Text").GetString();
            var html = message.GetProperty("HTML").GetString();
            Assert.Contains(approved ? "Morning" : "Afternoon", text);
            Assert.Contains("0.5 working day", html);
            Assert.Contains("Demo Manager", text);
            Assert.Contains("http://localhost:3026/employee", html);
            if (!approved)
            {
                Assert.Contains("Review <dates> & cover", text);
                Assert.Contains("Review &lt;dates&gt; &amp; cover", html);
            }
            await using var raw = await http.GetStreamAsync($"message/{id}/raw");
            var mime = await MimeMessage.LoadAsync(raw);
            Assert.Equal(subject, mime.Subject);
            Assert.Equal(2, Assert.IsType<MultipartAlternative>(mime.Body).Count);
            Assert.NotNull(mime.TextBody);
            Assert.NotNull(mime.HtmlBody);
            Assert.Empty(mime.Cc);
            Assert.Empty(mime.Bcc);
        }
        await inbox.StopAsync();
        var pending = await SeedAsync(this, new(2027, 4, 12), new(2027, 4, 12));
        using var offline = await DecideAsync(manager, pending, "approve", new { reviewedVersion = 1 });
        Assert.Equal(HttpStatusCode.OK, offline.StatusCode);
        Assert.Contains(Logs.Messages, line => line.Contains("Decision email unconfirmed"));
        Assert.Equal(LeaveStatus.Approved, (await ReadRequestAsync(this, pending)).Status);
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>Allows a short indexing delay without resubmitting or clearing messages.</summary>
    /// <param name="http">The disposable inbox client.</param>
    /// <param name="subject">The exact expected decision reference and outcome.</param>
    /// <param name="expected">The total after this decision, including earlier decisions.</param>
    /// <returns>The capture ID, not the MIME Message-Id.</returns>
    private static async Task<string> FindMessageAsync(HttpClient http, string subject, int expected)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (true)
        {
            var list = await http.GetFromJsonAsync<JsonElement>("messages", deadline.Token);
            if (list.GetProperty("total").GetInt32() >= expected)
            {
                var rows = list.GetProperty("messages").EnumerateArray().ToArray();
                Assert.Equal(expected, rows.Length);
                return Assert.Single(rows, row => row.GetProperty("Subject").GetString() == subject)
                    .GetProperty("ID").GetString()!;
            }
            await Task.Delay(50, deadline.Token);
        }
    }
}
