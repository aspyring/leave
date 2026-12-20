using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leave.Api.Tests;

/// <summary>Builds synthetic requests and verifies committed state outside the HTTP request scope.</summary>
internal static class EmployeeLeaveTestData
{
    /// <summary>The collection route shared by submission and owner history.</summary>
    public const string Route = "/api/employee/requests";
    /// <summary>The fixed UTC reference used for seeded timestamps and reproducible authentication.</summary>
    public static readonly DateTimeOffset Now = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Creates an independent session with an explicit cookie so simulated server time controls expiry.
    /// </summary>
    /// <param name="fixture">The isolated host and database for this scenario.</param>
    /// <param name="account">The synthetic account name without its email domain.</param>
    /// <returns>A signed-in client owned by the caller.</returns>
    public static async Task<HttpClient> SignInAsync(ApiFixture fixture, string account)
    {
        var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var login = await AuthTests.LoginAsync(client, $"{account}@example.test", ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        var cookie = SetCookieHeaderValue.Parse(AuthTests.AssertCookie(login, secure: false));
        client.DefaultRequestHeaders.Add("Cookie", $"{cookie.Name}={cookie.Value}");
        return client;
    }

    /// <summary>Sends a versioned cancellation through the browser security guard.</summary>
    /// <param name="client">The client carrying the session under test.</param>
    /// <param name="id">The request identifier.</param>
    /// <param name="reviewedVersion">The version seen when the caller reviewed the request.</param>
    /// <returns>The response, including any refusal.</returns>
    public static Task<HttpResponseMessage> CancelAsync(HttpClient client, long id, int reviewedVersion) =>
        AuthTests.SendPostAsync(client, $"{Route}/{id}/cancel", JsonContent.Create(new { reviewedVersion }));

    /// <summary>Posts a test payload without applying frontend validation.</summary>
    /// <param name="client">The client carrying the session under test.</param>
    /// <param name="input">The body to serialise, which may deliberately violate the contract.</param>
    /// <returns>The response for contract and persistence checks.</returns>
    public static Task<HttpResponseMessage> SubmitAsync(HttpClient client, object input) =>
        AuthTests.SendPostAsync(client, Route, JsonContent.Create(input));

    /// <summary>Builds a minimal submission without server-controlled fields.</summary>
    /// <param name="start">The inclusive first calendar date.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <param name="type">The allocation code, Annual or Sick.</param>
    /// <returns>An object suitable for JSON serialisation.</returns>
    public static object Submission(string start, string end, string type = "Annual") =>
        new { leaveTypeCode = type, startDate = start, endDate = end };

    /// <summary>
    /// Seeds an Annual request with a fixed one-day charge and matching reservation for active states. This
    /// bypasses the calculator to prepare known history.
    /// </summary>
    /// <param name="fixture">The isolated host and database for this scenario.</param>
    /// <param name="start">The inclusive first calendar date.</param>
    /// <param name="end">The inclusive last calendar date.</param>
    /// <param name="status">The state to persist with matching decision fields.</param>
    /// <param name="account">The synthetic account name without its email domain.</param>
    /// <returns>The database-generated key of the saved fixture row.</returns>
    public static async Task<long> SeedAsync(ApiFixture fixture, DateOnly start, DateOnly end,
        LeaveStatus status = LeaveStatus.Pending, string account = "employee1")
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var employeeId = await database.Users.Where(user => user.Email == account + "@example.test")
            .Select(user => user.Id).SingleAsync();
        var decided = status is LeaveStatus.Approved or LeaveStatus.Rejected;
        var request = new LeaveRequest
        {
            EmployeeId = employeeId,
            LeaveTypeCode = "Annual",
            StartDate = start,
            EndDate = end,
            DaysTaken = 1,
            Status = status,
            DecidedById = decided ? await database.Users.Where(user => user.Role == UserRole.Manager)
                .Select(user => user.Id).SingleAsync() : null,
            DecidedAt = decided ? Now.UtcDateTime : null,
            RejectionReason = status == LeaveStatus.Rejected ? "Synthetic test outcome" : null,
            CreatedAt = Now.UtcDateTime,
            UpdatedAt = Now.UtcDateTime
        };
        // Ordinary fixtures model a complete reservation. Upgrade tests insert raw legacy rows separately.
        if (status is LeaveStatus.Pending or LeaveStatus.Approved)
        {
            var balance = await database.LeaveBalances.SingleAsync(b => b.EmployeeId == employeeId &&
                b.CalendarYear == start.Year && b.LeaveTypeCode == request.LeaveTypeCode);
            balance.RemainingDays -= request.DaysTaken;
        }
        database.LeaveRequests.Add(request);
        await database.SaveChangesAsync();
        return request.Id;
    }

    /// <summary>Reads persisted requests through a new scope rather than reusing tracked setup objects.</summary>
    /// <param name="fixture">The isolated host and database for this scenario.</param>
    /// <returns>Untracked rows in deterministic key order.</returns>
    public static async Task<LeaveRequest[]> ReadDatabaseAsync(ApiFixture fixture)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().LeaveRequests
            .AsNoTracking().OrderBy(request => request.Id).ToArrayAsync();
    }

    /// <summary>Checks the problem status, media type, cache policy and correlation identifier.</summary>
    /// <param name="response">The response whose contract is being checked.</param>
    /// <param name="status">The expected HTTP status of the problem response.</param>
    /// <returns>The trace identifier for comparison with captured logs.</returns>
    internal static async Task<string> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        var trace = body.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(trace));
        return trace!;
    }
}
