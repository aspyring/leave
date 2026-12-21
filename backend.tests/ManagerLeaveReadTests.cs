using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using static Leave.Api.Tests.EmployeeLeaveTestData;
using static Leave.Api.Tests.ManagerLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Checks the shared queue contract separately from decision writes.</summary>
/// <param name="fixture">The isolated host and database shared by this test class.</param>
public sealed class ManagerLeaveReadTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    /// <summary>
    /// Verifies oldest-first ordering, stable ties, limited employee fields and exclusion of terminal requests
    /// without changing history.
    /// </summary>
    [Fact]
    public async Task QueueAndDetailsExposeOnlyPendingReviewFieldsAcrossEmployees()
    {
        fixture.Clock.Now = Now.AddMinutes(-5);
        using var manager = await SignInAsync(fixture, "manager");
        var queue = $"{Requests}/pending";
        Assert.Empty((await manager.GetFromJsonAsync<ManagerLeaveRequestResponse[]>(queue))!);

        var date = new DateOnly(2027, 3, 1);
        var first = await SeedAsync(fixture, date, date);
        var second = await SeedAsync(fixture, date, date, account: "employee2");
        using var employee = await SignInAsync(fixture, "employee1");
        using var submitted = await SubmitAsync(employee, Submission("2027-03-02", "2027-03-02"));
        var older = (await submitted.Content.ReadFromJsonAsync<LeaveRequestResponse>())!;
        foreach (var status in new[] { LeaveStatus.Approved, LeaveStatus.Rejected, LeaveStatus.Cancelled })
        {
            var terminal = await SeedAsync(fixture, date, date, status);
            using var hidden = await manager.GetAsync($"{Requests}/{terminal}");
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        }

        var before = await ReadDatabaseAsync(fixture);
        var items = await manager.GetFromJsonAsync<ManagerLeaveRequestResponse[]>(queue);
        Assert.Equal(new[] { older.Id, first, second }, items!.Select(item => item.Id));
        Assert.Equal(new[] { "Demo Employee 1", "Demo Employee 1", "Demo Employee 2" },
            items!.Select(item => item.EmployeeDisplayName));
        foreach (var item in items!)
        {
            Assert.Equal(before.Single(row => row.Id == item.Id).EmployeeId, item.EmployeeId);
            Assert.Equal("Pending", item.Status);
            Assert.Equal(1, item.Version);
            using var detail = await manager.GetAsync($"{Requests}/{item.Id}");
            Assert.True(detail.Headers.CacheControl?.NoStore);
            var json = await detail.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(item, json.Deserialize<ManagerLeaveRequestResponse>(JsonSerializerOptions.Web));
            Assert.Equal(new[] { "createdAt", "dayPart", "daysTaken", "employeeDisplayName", "employeeId", "endDate",
                "id", "leaveTypeCode", "startDate", "status", "updatedAt", "version" },
                json.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        }

        using var missing = await manager.GetAsync($"{Requests}/{long.MaxValue}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equivalent(before, await ReadDatabaseAsync(fixture), strict: true);
    }

    /// <summary>Distinguishes anonymous and wrong-role responses for manager reads.</summary>
    /// <param name="path">The queue, history or detail route suffix.</param>
    [Theory]
    [InlineData("history")]
    [InlineData("pending")]
    [InlineData("1")]
    public async Task OnlyManagersCanRead(string path)
    {
        using var anonymous = fixture.Factory.CreateClient();
        using var employee = await SignInAsync(fixture, "employee1");
        using var unauthorized = await anonymous.GetAsync($"{Requests}/{path}");
        using var forbidden = await employee.GetAsync($"{Requests}/{path}");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }
}
