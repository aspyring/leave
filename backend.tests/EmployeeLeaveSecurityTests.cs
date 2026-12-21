using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Leave.Api.Tests.EmployeeLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Exercises the actual employee endpoints rather than relying on policy probes alone.</summary>
public sealed class EmployeeLeaveSecurityTests : IClassFixture<ApiFixture>, IDisposable
{
    /// <summary>The configured assessment origin used as the positive control.</summary>
    private const string Origin = "http://localhost:3000";
    /// <summary>The class fixture that owns the isolated test host and clock.</summary>
    private readonly ApiFixture fixture;
    /// <summary>An otherwise valid payload so invalid security inputs cannot be confused with date failures.</summary>
    private static object ValidSubmission => Submission("2027-07-06", "2027-07-06");

    /// <summary>Fixes the business date and token clock before creating authenticated clients.</summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    public EmployeeLeaveSecurityTests(ApiFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now;
    }

    /// <summary>Restores the shared clock so later cases do not inherit a simulated time.</summary>
    public void Dispose() => fixture.Clock.Now = null;

    /// <summary>Distinguishes a missing identity from a valid manager who lacks employee access.</summary>
    [Fact]
    public async Task SubmissionRejectsAnonymousAndWrongRole()
    {
        using var anonymous = fixture.Factory.CreateClient();
        using var manager = await SignInAsync(fixture, "manager");
        using var unauthorized = await SubmitAsync(anonymous, ValidSubmission);
        using var forbidden = await SubmitAsync(manager, ValidSubmission);
        using var noCsrf = await AuthTests.SendPostAsync(anonymous, Route, JsonContent.Create(ValidSubmission), origin: null);
        await AssertProblemAsync(unauthorized, HttpStatusCode.Unauthorized);
        await AssertProblemAsync(forbidden, HttpStatusCode.Forbidden);
        await AssertProblemAsync(noCsrf, HttpStatusCode.Forbidden);
        Assert.DoesNotContain(await ReadDatabaseAsync(fixture), request => request.StartDate == new DateOnly(2027, 7, 6));
    }

    /// <summary>Checks malformed and expired credentials on leave routes without persisting a submission.</summary>
    [Fact]
    public async Task ActualRoutesRejectInvalidAndExpiredCookie()
    {
        using var invalidClient = fixture.Factory.CreateClient();
        invalidClient.DefaultRequestHeaders.Add("Cookie", "leave_auth=invalid-leave-cookie-marker");
        using var invalid = await invalidClient.GetAsync(Route);
        await AssertProblemAsync(invalid, HttpStatusCode.Unauthorized);
        Assert.DoesNotContain("invalid-leave-cookie-marker", await invalid.Content.ReadAsStringAsync());

        using var expiredClient = await SignInAsync(fixture, "employee1");
        fixture.Clock.Now = Now.AddHours(1);
        using var expiredRead = await expiredClient.GetAsync(Route);
        using var expiredWrite = await SubmitAsync(expiredClient, ValidSubmission);
        await AssertProblemAsync(expiredRead, HttpStatusCode.Unauthorized);
        await AssertProblemAsync(expiredWrite, HttpStatusCode.Unauthorized);
        Assert.DoesNotContain(await ReadDatabaseAsync(fixture), request => request.StartDate == new DateOnly(2027, 7, 6));
    }

    /// <summary>Requires both browser safeguards before an authenticated submission can write.</summary>
    /// <param name="origin">The simulated browser origin, omitted when null.</param>
    /// <param name="csrf">The custom header value, omitted when null.</param>
    [Theory]
    [InlineData(null, "1")]
    [InlineData("null", "1")]
    [InlineData("http://localhost:3001", "1")]
    [InlineData("http://localhost:3000, http://localhost:3000", "1")]
    [InlineData(Origin, null)]
    [InlineData(Origin, "2")]
    public async Task InvalidCsrfDoesNotPersistRequests(string? origin, string? csrf)
    {
        using var employee = await SignInAsync(fixture, "employee1");
        using var rejected = await AuthTests.SendPostAsync(employee, Route, JsonContent.Create(ValidSubmission), origin, csrf);
        await AssertProblemAsync(rejected, HttpStatusCode.Forbidden);
        Assert.DoesNotContain(await ReadDatabaseAsync(fixture), request => request.StartDate == new DateOnly(2027, 7, 6));
    }

    /// <summary>Verifies the response permission headers rather than relying on the preflight status.</summary>
    /// <param name="origin">The simulated browser origin, omitted when null.</param>
    /// <param name="allowed">Whether credentialed cross-origin access should be granted.</param>
    [Theory]
    [InlineData(Origin, true)]
    [InlineData("http://localhost:3001", false)]
    public async Task PreflightForSubmissionOnlyAllowsConfiguredOrigin(string origin, bool allowed)
    {
        using var anonymous = fixture.Factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, Route);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-csrf-protection");
        using var response = await anonymous.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Credentials"));
        if (allowed)
        {
            Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
            Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
            Assert.Contains("X-CSRF-Protection", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Headers")));
        }
    }

    /// <summary>
    /// Attempts to supply a server-owned value and checks that neither storage nor diagnostics retain the
    /// marker.
    /// </summary>
    /// <param name="field">The forbidden property added to a valid submission.</param>
    [Theory]
    [InlineData("employeeId")]
    [InlineData("id")]
    [InlineData("status")]
    [InlineData("daysTaken")]
    [InlineData("version")]
    [InlineData("remainingDays")]
    [InlineData("createdAt")]
    [InlineData("updatedAt")]
    [InlineData("decidedById")]
    [InlineData("decidedAt")]
    [InlineData("rejectionReason")]
    public async Task ServerControlledPropertiesAreRejected(string field)
    {
        using var employee = await SignInAsync(fixture, "employee1");
        var input = new Dictionary<string, object>
        {
            ["leaveTypeCode"] = "Annual",
            ["startDate"] = "2027-07-06",
            ["endDate"] = "2027-07-06",
            [field] = "private-overpost-marker"
        };
        using var response = await SubmitAsync(employee, input);
        await AssertProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.DoesNotContain("private-overpost-marker", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(await ReadDatabaseAsync(fixture), request => request.StartDate == new DateOnly(2027, 7, 6));
        Assert.DoesNotContain(fixture.Logs.Messages, line => line.Contains("private-overpost-marker", StringComparison.Ordinal));
    }

    /// <summary>Matches an overlap refusal to its trace without exposing private request or cookie data.</summary>
    [Fact]
    public async Task ConflictErrorCorrelatesWithLogsWithoutLoggingRequestOrToken()
    {
        using var employee = await SignInAsync(fixture, "employee1");
        const string date = "2027-07-13";
        await SeedAsync(fixture, DateOnly.Parse(date), DateOnly.Parse(date));
        using var response = await SubmitAsync(employee, Submission(date, date, "Sick"));
        var trace = await AssertProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Contains(fixture.Logs.Messages, line => line.Contains("Leave submission overlap rejected", StringComparison.Ordinal)
            && line.Contains(trace, StringComparison.Ordinal));
        var cookie = employee.DefaultRequestHeaders.GetValues("Cookie").Single().Split('=', 2)[1];
        Assert.DoesNotContain(fixture.Logs.Messages, line => line.Contains(cookie, StringComparison.Ordinal)
            || line.Contains(date, StringComparison.Ordinal));
        Assert.Single(await ReadDatabaseAsync(fixture), row => row.StartDate == DateOnly.Parse(date));
    }

    /// <summary>
    /// Shows that creation rechecks the employee account while personal history can still use the existing
    /// signed claim.
    /// </summary>
    [Fact]
    public async Task RoleChangeBlocksCreationWithoutChangingAcceptedReadClaimWindow()
    {
        using var employee = await SignInAsync(fixture, "employee2");
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await database.Users.SingleAsync(user => user.Email == "employee2@example.test");
        user.Role = UserRole.Manager;
        await database.SaveChangesAsync();
        try
        {
            using var read = await employee.GetAsync(Route);
            using var write = await SubmitAsync(employee, ValidSubmission);
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            await AssertProblemAsync(write, HttpStatusCode.Unauthorized);
            Assert.DoesNotContain(await ReadDatabaseAsync(fixture), request => request.StartDate == new DateOnly(2027, 7, 6));
        }
        finally
        {
            user.Role = UserRole.Employee;
            await database.SaveChangesAsync();
        }
    }
}
