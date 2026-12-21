using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>
/// Tests manager identity, request integrity and safe diagnostics on the application routes.
/// </summary>
public sealed class ManagerLeaveSecurityTests : IClassFixture<ApiFixture>, IDisposable
{
    /// <summary>The exact origin used as a positive control.</summary>
    private const string Origin = "http://localhost:3000";
    /// <summary>Synthetic private text used to detect disclosure.</summary>
    private const string Reason = "Sensitive synthetic reason";
    /// <summary>The synthetic request date reserved for these cases.</summary>
    private static readonly DateOnly Date = new(2027, 9, 6);
    /// <summary>The class fixture that owns the isolated test host and clock.</summary>
    private readonly ApiFixture fixture;

    /// <summary>Fixes the business date and token clock before creating authenticated clients.</summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    public ManagerLeaveSecurityTests(ApiFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now;
    }

    /// <summary>Restores the shared clock so later cases do not inherit a simulated time.</summary>
    public void Dispose() => fixture.Clock.Now = null;

    /// <summary>Exercises review and decision routes with a denied session and checks for leaked text.</summary>
    /// <param name="client">The client carrying the session under test.</param>
    /// <param name="id">The request identifier.</param>
    /// <param name="status">The expected authentication or authorisation failure.</param>
    /// <returns>A task covering the denial assertions.</returns>
    private static async Task AssertDeniedAsync(HttpClient client, long id, HttpStatusCode status)
    {
        using var history = await client.GetAsync($"{Requests}/history");
        using var queue = await client.GetAsync($"{Requests}/pending");
        using var detail = await client.GetAsync($"{Requests}/{id}");
        using var approval = await DecideAsync(client, id, "approve", new { reviewedVersion = 1 });
        using var rejection = await DecideAsync(client, id, "reject", new { reviewedVersion = 1, reason = Reason });
        foreach (var response in new[] { history, queue, detail, approval, rejection })
        {
            await AssertProblemAsync(response, status);
            Assert.DoesNotContain(Reason, await response.Content.ReadAsStringAsync());
        }
    }

    /// <summary>Checks the routes with missing, invalid or expired credentials and verifies unchanged history.</summary>
    [Fact]
    public async Task AllRoutesRequireValidManagerCookie()
    {
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        using var anonymous = fixture.Factory.CreateClient();
        await AssertDeniedAsync(anonymous, id, HttpStatusCode.Unauthorized);
        using var noOrigin = await AuthTests.SendPostAsync(anonymous, $"{Requests}/{id}/approve",
            JsonContent.Create(new { reviewedVersion = 1 }), origin: null);
        await AssertProblemAsync(noOrigin, HttpStatusCode.Forbidden);
        using var employee = await SignInAsync(fixture, "employee1");
        await AssertDeniedAsync(employee, id, HttpStatusCode.Forbidden);
        using var invalid = fixture.Factory.CreateClient();
        invalid.DefaultRequestHeaders.Add("Cookie", "leave_auth=invalid-manager-test-cookie");
        await AssertDeniedAsync(invalid, id, HttpStatusCode.Unauthorized);
        using var manager = await SignInAsync(fixture, "manager");
        var token = manager.DefaultRequestHeaders.GetValues("Cookie").Single().Split('=', 2)[1];
        using var headerOnly = fixture.Factory.CreateClient();
        headerOnly.DefaultRequestHeaders.Authorization = new("Bearer", token);
        await AssertDeniedAsync(headerOnly, id, HttpStatusCode.Unauthorized);
        fixture.Clock.Now = Now.AddHours(1);
        await AssertDeniedAsync(manager, id, HttpStatusCode.Unauthorized);
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
    }

    /// <summary>Changes the account behind a valid cookie to prove manager actions recheck the database.</summary>
    [Fact]
    public async Task StaleManagerClaimCannotViewOrDecide()
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await db.Users.SingleAsync(row => row.Email == "manager@example.test");
        user.Role = UserRole.Employee;
        await db.SaveChangesAsync();
        try
        {
            await AssertDeniedAsync(manager, id, HttpStatusCode.Unauthorized);
            await AssertDeniedAsync(manager, long.MaxValue, HttpStatusCode.Unauthorized);
            Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        }
        finally
        {
            user.Role = UserRole.Manager;
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Checks preflight permissions and rejected writes before a valid decision succeeds.</summary>
    /// <param name="action">The manager action to exercise.</param>
    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task DecisionsEnforceCredentialedCorsAndCsrfBeforeMutation(string action)
    {
        using var manager = await SignInAsync(fixture, "manager");
        using var anonymous = fixture.Factory.CreateClient();
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        var path = $"{Requests}/{id}/{action}";
        const string other = "http://localhost:3001";
        foreach (var origin in new[] { Origin, other })
        {
            using var request = new HttpRequestMessage(HttpMethod.Options, path);
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "POST");
            request.Headers.Add("Access-Control-Request-Headers", "content-type,x-csrf-protection");
            using var response = await anonymous.SendAsync(request);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(origin == Origin, response.Headers.Contains("Access-Control-Allow-Origin"));
            Assert.Equal(origin == Origin, response.Headers.Contains("Access-Control-Allow-Credentials"));
            if (origin == Origin)
            {
                Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
                Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
                Assert.Contains("X-CSRF-Protection", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")));
            }
        }

        object input = action == "approve" ? new { reviewedVersion = 1 } : new { reviewedVersion = 1, reason = Reason };
        foreach (var (origin, header) in new (string?, string?)[]
        {
            (null, "1"), ("null", "1"), (other, "1"), ($"{Origin}, {Origin}", "1"),
            (Origin, null), (Origin, "invalid"), (Origin, "1, 1")
        })
        {
            using var response = await AuthTests.SendPostAsync(manager, path, JsonContent.Create(input), origin, header);
            await AssertProblemAsync(response, HttpStatusCode.Forbidden);
        }
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        using var success = await DecideAsync(manager, id, action, input);
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        Assert.Equal(Origin, Assert.Single(success.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(success.Headers.GetValues("Access-Control-Allow-Credentials")));
    }

    /// <summary>Requires rejection of extra fields without exposing their contents or changing the row.</summary>
    /// <param name="action">The manager action to exercise.</param>
    [Theory]
    [InlineData("approve")]
    [InlineData("reject")]
    public async Task DecisionInputsCannotSetServerFields(string action)
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var before = await ReadRequestAsync(fixture, id);
        var input = new Dictionary<string, object> { ["reviewedVersion"] = 1 };
        if (action == "reject")
        {
            input["reason"] = Reason;
        }
        foreach (var field in new[] { "managerId", "employeeId", "id", "status", "version", "decidedById", "decidedAt",
            "updatedAt", "createdAt", "daysTaken", "leaveTypeCode", "rejectionReason", "reason" })
        {
            if (input.ContainsKey(field)) continue;
            input[field] = "Private overpost marker";
            using var response = await DecideAsync(manager, id, action, input);
            await AssertProblemAsync(response, HttpStatusCode.BadRequest);
            Assert.DoesNotContain("Private overpost marker", await response.Content.ReadAsStringAsync());
            input.Remove(field);
        }
        Assert.Equivalent(before, await ReadRequestAsync(fixture, id), strict: true);
        Assert.DoesNotContain(fixture.Logs.Messages, line => line.Contains("Private overpost marker", StringComparison.Ordinal));
    }

    /// <summary>Matches successful and conflicting decisions to diagnostics without recording private values.</summary>
    [Fact]
    public async Task DecisionsAndConflictsAreCorrelatedWithoutLoggingSensitiveFields()
    {
        using var manager = await SignInAsync(fixture, "manager");
        var id = await SeedAsync(fixture, Date, Date);
        var input = new { reviewedVersion = 1, reason = Reason };
        using var success = await DecideAsync(manager, id, "reject", input);
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        using var conflict = await DecideAsync(manager, id, "reject", input);
        var trace = await AssertProblemAsync(conflict, HttpStatusCode.Conflict);
        Assert.DoesNotContain(Reason, await conflict.Content.ReadAsStringAsync());
        Assert.Contains(fixture.Logs.Messages, line => line.Contains($"Leave request {id} Rejected", StringComparison.Ordinal));
        Assert.Contains(fixture.Logs.Messages, line => line.Contains("Leave decision conflict", StringComparison.Ordinal)
            && line.Contains(trace, StringComparison.Ordinal));
        using var scope = fixture.Factory.Services.CreateScope();
        var hash = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(user => user.Role == UserRole.Manager).Select(user => user.PasswordHash).SingleAsync();
        var token = manager.DefaultRequestHeaders.GetValues("Cookie").Single().Split('=', 2)[1];
        foreach (var value in new[] { token, hash, ApiFixture.DemoPassword, Reason, "invalid-manager-test-cookie" })
        {
            Assert.False(fixture.Logs.Messages.Any(line => line.Contains(value, StringComparison.Ordinal)),
                "Sensitive test data appeared in the application logs.");
        }
    }
}
