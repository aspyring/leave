using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leave.Api.Auth;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;

namespace Leave.Api.Tests;

public sealed class FiniteDateFixture : ApiFixture
{
    protected override void ConfigureAllocations(IServiceCollection services) =>
        services.AddSingleton(new LeaveAllocations(2026, 2027, 9999));
}

public sealed class EmployeeLeaveSubmissionTests : IClassFixture<FiniteDateFixture>, IDisposable
{
    private readonly ApiFixture fixture;

    public EmployeeLeaveSubmissionTests(FiniteDateFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Now = Now.AddTicks(7);
    }

    public void Dispose() => fixture.Clock.Now = null;

    [Theory]
    [InlineData("Annual", "2027-02-05", "2027-02-08", 2)]
    [InlineData("Sick", "2027-02-09", "2027-02-09", 1)]
    [InlineData("Annual", "9999-12-30", "9999-12-30", 1)]
    public async Task ValidSubmissionMatchesOwnerReadAndDatabase(string type, string start, string end, int days)
    {
        using var employee = await SignInAsync(fixture, "employee1");
        var actor = await employee.GetFromJsonAsync<CurrentUserResponse>("/api/auth/me");
        using var response = await SubmitAsync(employee, Submission(start, end, type));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        Assert.Equal($"{Route}/{created.Id}", response.Headers.Location?.AbsolutePath);
        Assert.Equal(created, await employee.GetFromJsonAsync<LeaveRequestResponse>(response.Headers.Location));
        Assert.Equal(created, (await employee.GetFromJsonAsync<LeaveRequestResponse[]>(Route))!
            .Single(request => request.Id == created.Id));
        var saved = (await ReadDatabaseAsync(fixture)).Single(request => request.Id == created.Id);
        Assert.Equal(actor!.Id, saved.EmployeeId);
        Assert.Equal(type, saved.LeaveTypeCode);
        Assert.Equal(DateOnly.Parse(start), saved.StartDate);
        Assert.Equal(DateOnly.Parse(end), saved.EndDate);
        Assert.Equal(days, saved.DaysTaken);
        Assert.Equal(days, created.DaysTaken);
        Assert.Equal(LeaveStatus.Pending, saved.Status);
        Assert.Equal(LeaveDayPart.FullDay, saved.DayPart);
        Assert.Equal(("Pending", "FullDay", 1), (created.Status, created.DayPart, created.Version));
        Assert.Equal(1, saved.Version);
        Assert.Equal(Now.UtcDateTime, created.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, created.CreatedAt.Kind);
        Assert.Equal(saved.CreatedAt, saved.UpdatedAt);
        Assert.Equal(saved.CreatedAt, created.CreatedAt);
        Assert.Null(saved.DecidedById);
        Assert.Null(saved.DecidedAt);
        Assert.Null(saved.RejectionReason);
    }

    [Theory]
    [InlineData("""{"leaveTypeCode":"Annual","endDate":"2027-03-02"}""", "StartDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"2027-03-02"}""", "EndDate")]
    [InlineData("""{"startDate":"2027-03-02","endDate":"2027-03-02"}""", "LeaveTypeCode")]
    [InlineData("""{"leaveTypeCode":" ","startDate":"2027-03-02","endDate":"2027-03-02"}""", "LeaveTypeCode")]
    [InlineData("""{"leaveTypeCode":"Other","startDate":"2027-03-02","endDate":"2027-03-02"}""", "leaveTypeCode")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"2027-03-02T12:00Z","endDate":"2027-03-02"}""", "$.startDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"2027-03-03","endDate":"2027-03-02"}""", "endDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"2027-01-29","endDate":"2027-02-01"}""", "startDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"2027-03-06","endDate":"2027-03-07"}""", "endDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"2027-12-31","endDate":"2028-01-03"}""", "endDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"0001-01-01","endDate":"2027-03-02"}""", "startDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"9999-12-31","endDate":"9999-12-31"}""", "startDate")]
    [InlineData("""{"leaveTypeCode":"Annual","startDate":"9999-12-30","endDate":"9999-12-31"}""", "endDate")]
    public async Task InvalidInputLeavesDatabaseUnchanged(string json, string field)
    {
        using var employee = await SignInAsync(fixture, "employee1");
        var before = (await ReadDatabaseAsync(fixture)).Select(request => request.Id);
        using var payload = JsonDocument.Parse(json);
        using var response = await SubmitAsync(employee, payload.RootElement);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
        Assert.Equal(before, (await ReadDatabaseAsync(fixture)).Select(request => request.Id));
    }

    [Theory]
    [InlineData(LeaveStatus.Pending, 12, HttpStatusCode.Conflict)]
    [InlineData(LeaveStatus.Approved, 19, HttpStatusCode.Conflict)]
    [InlineData(LeaveStatus.Rejected, 26, HttpStatusCode.Created)]
    [InlineData(LeaveStatus.Cancelled, 5, HttpStatusCode.Created)]
    public async Task SharedSundayBlocksOnlyPendingOrApprovedAcrossTypes(LeaveStatus status, int friday,
        HttpStatusCode expected)
    {
        var date = new DateOnly(2027, status == LeaveStatus.Cancelled ? 3 : 2, friday);
        await SeedAsync(fixture, date, date.AddDays(2), status);
        using var employee = await SignInAsync(fixture, "employee1");
        var before = (await ReadDatabaseAsync(fixture)).Length;
        using var response = await SubmitAsync(employee,
            Submission(date.AddDays(2).ToString("yyyy-MM-dd"), date.AddDays(3).ToString("yyyy-MM-dd"), "Sick"));
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(before + (expected == HttpStatusCode.Created ? 1 : 0), (await ReadDatabaseAsync(fixture)).Length);
    }

    [Fact]
    public async Task MauritiusDateChangesBeforeUtcMidnight()
    {
        fixture.Clock.Now = new DateTimeOffset(2027, 4, 5, 20, 30, 0, TimeSpan.Zero);
        using var employee = await SignInAsync(fixture, "employee1");
        using var previous = await SubmitAsync(employee, Submission("2027-04-05", "2027-04-05"));
        using var current = await SubmitAsync(employee, Submission("2027-04-06", "2027-04-06"));
        Assert.Equal(HttpStatusCode.BadRequest, previous.StatusCode);
        Assert.Equal(HttpStatusCode.Created, current.StatusCode);
        var rows = await ReadDatabaseAsync(fixture);
        Assert.DoesNotContain(rows, row => row.StartDate == new DateOnly(2027, 4, 5));
        var saved = Assert.Single(rows, row => row.StartDate == new DateOnly(2027, 4, 6));
        Assert.Equal(fixture.Clock.Now.Value.UtcDateTime, saved.CreatedAt);
    }
}
