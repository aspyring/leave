using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Leave.Api.Tests.EmployeeLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>
/// Checks the private balance projection against isolated accounts, years and deliberately damaged data.
/// </summary>
public sealed class EmployeeBalanceTests : ApiFixture
{
    /// <summary>The authenticated route without a year, also used for validation failures.</summary>
    private const string Path = "/api/employee/balances";
    /// <summary>The year containing the synthetic reservation.</summary>
    private const string Year = Path + "?year=2027";

    /// <summary>
    /// Checks that a supplied employee key cannot switch owners, the other year stays intact and role, expiry
    /// and year validation protect the read.
    /// </summary>
    [Fact]
    public async Task OnlyTheCurrentEmployeeCanReadTheirOwnYear()
    {
        Clock.Now = Now;
        using var owner = await SignInAsync(this, "employee1");
        using var other = await SignInAsync(this, "employee2");
        using var manager = await SignInAsync(this, "manager");
        using var anonymous = Factory.CreateClient();
        using var submitted = await SubmitAsync(owner, Submission("2027-02-01", "2027-02-02"));
        Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);
        using var response = await owner.GetAsync(Year);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.All(json.EnumerateArray(), item => Assert.Equal(4, item.EnumerateObject().Count()));
        Assert.Equal(new[] { new LeaveBalanceResponse("Annual", 2027, 22, 20),
            new LeaveBalanceResponse("Sick", 2027, 15, 15) }, json.Deserialize<LeaveBalanceResponse[]>(JsonSerializerOptions.Web));
        var rows = await other.GetFromJsonAsync<LeaveBalanceResponse[]>(Year + "&employeeId=1");
        Assert.Equal(22, rows![0].RemainingDays);
        Assert.Equal(22, (await owner.GetFromJsonAsync<LeaveBalanceResponse[]>(Path + "?year=2026"))![0].RemainingDays);
        await AssertProblemAsync(await manager.GetAsync(Year), HttpStatusCode.Forbidden);
        await AssertProblemAsync(await anonymous.GetAsync(Year), HttpStatusCode.Unauthorized);
        foreach (var query in new[] { "", "?year=x", "?year=2028" })
            await AssertProblemAsync(await owner.GetAsync(Path + query), HttpStatusCode.BadRequest);

        using var forged = await AuthTests.SendPostAsync(owner, Route,
            JsonContent.Create(Submission("2027-03-01", "2027-03-01")), origin: null);
        await AssertProblemAsync(forged, HttpStatusCode.Forbidden);
        Assert.Single(await ReadDatabaseAsync(this));
        Clock.Now = Now.AddHours(1);
        await AssertProblemAsync(await owner.GetAsync(Year), HttpStatusCode.Unauthorized);
        await BalanceAssertions.CheckAsync(this);
    }

    /// <summary>
    /// Removes or alters Annual rows directly and verifies a correlated error leaves the evidence unchanged.
    /// </summary>
    /// <param name="missing">True to remove rows, false to introduce an inconsistent remainder.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadNeverRepairsMissingOrInconsistentBalances(bool missing)
    {
        using var owner = await SignInAsync(this, "employee1");
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = db.LeaveBalances.Where(b => b.CalendarYear == 2027 && b.LeaveTypeCode == "Annual");
        if (missing) await rows.ExecuteDeleteAsync();
        else await rows.ExecuteUpdateAsync(set => set.SetProperty(b => b.RemainingDays, 1m));
        using var response = await owner.GetAsync(Year);
        var trace = await AssertProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.Contains(Logs.Messages, line => line.Contains(trace));
        Assert.DoesNotContain("inconsistent", await response.Content.ReadAsStringAsync());
        Assert.Equal(missing ? 0 : 2, await rows.CountAsync());
        Assert.All(await rows.AsNoTracking().ToListAsync(), row => Assert.Equal(1, row.RemainingDays));
    }
}
