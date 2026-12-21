using System.Net;
using System.Net.Http.Json;
using Leave.Api.Data;
using Leave.Api.Leave;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Leave.Api.Tests.EmployeeLeaveTestData;

namespace Leave.Api.Tests;

/// <summary>Verifies the protected annual projection and its shared failure boundary with submission.</summary>
public sealed class PublicHolidayApiTests : ApiFixture
{
    /// <summary>The employee-only calendar route, without a query string.</summary>
    private const string Path = "/api/employee/public-holidays";

    /// <summary>Checks chronological completeness, provisional labelling and the employee read policy.</summary>
    [Fact]
    public async Task OnlyEmployeesCanReadSupportedCalendars()
    {
        Clock.Now = Now;
        using var employee = await SignInAsync(this, "employee1");
        using var manager = await SignInAsync(this, "manager");
        using var anonymous = Factory.CreateClient();
        await AssertProblemAsync(await anonymous.GetAsync(Path + "?year=2027"), HttpStatusCode.Unauthorized);
        await AssertProblemAsync(await manager.GetAsync(Path + "?year=2027"), HttpStatusCode.Forbidden);
        foreach (var query in new[] { "", "?year=x", "?year=2025", "?year=2028", "?year=9999" })
            await AssertProblemAsync(await employee.GetAsync(Path + query), HttpStatusCode.BadRequest);

        foreach (var year in new[] { 2026, 2027 })
        {
            using var result = await employee.GetAsync($"{Path}?year={year}");
            result.EnsureSuccessStatusCode();
            Assert.True(result.Headers.CacheControl?.NoStore);
            var rows = (await result.Content.ReadFromJsonAsync<PublicHolidayResponse[]>())!;
            Assert.Equal(year == 2026 ? 15 : 16, rows.Length);
            Assert.All(rows, row => Assert.Equal(year, row.Date.Year));
            Assert.Equal(rows.Select(h => h.Date).Distinct().Order(), rows.Select(h => h.Date));
            if (year == 2026) Assert.DoesNotContain(rows, h => h.Provisional);
            else Assert.Equal(new PublicHolidayResponse(new(2027, 3, 10), "Eid-Ul-Fitr", true),
                Assert.Single(rows, h => h.Provisional));
        }
        Clock.Now = Now.AddHours(1);
        await AssertProblemAsync(await employee.GetAsync(Path + "?year=2027"), HttpStatusCode.Unauthorized);
    }

    /// <summary>Damage after startup must prevent previews and charges, even for an unrelated March range.</summary>
    /// <param name="damage">A missing row, empty year, wrong name, date substitution or unavailable table.</param>
    [Theory]
    [InlineData("partial")]
    [InlineData("empty")]
    [InlineData("name")]
    [InlineData("date")]
    [InlineData("unavailable")]
    public async Task InvalidCalendarFailsClosed(string damage)
    {
        Clock.Now = Now;
        using var employee = await SignInAsync(this, "employee1");
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync(damage switch
        {
            "partial" => "DELETE FROM public_holidays WHERE holiday_date = '2027-09-06'",
            "empty" => "DELETE FROM public_holidays WHERE holiday_date >= '2027-01-01'",
            "name" => "UPDATE public_holidays SET name = 'Incorrect' WHERE holiday_date = '2027-09-06'",
            "date" => "UPDATE public_holidays SET holiday_date = '2027-09-07' WHERE holiday_date = '2027-09-06'",
            _ => "ALTER TABLE public_holidays RENAME TO unavailable"
        });
        using var preview = await employee.GetAsync(Path + "?year=2027");
        await AssertProblemAsync(preview, HttpStatusCode.InternalServerError);
        using var submit = await SubmitAsync(employee, Submission("2027-03-11", "2027-03-15"));
        await AssertProblemAsync(submit, HttpStatusCode.InternalServerError);
        using var half = await SubmitAsync(employee, new
        {
            leaveTypeCode = "Annual", startDate = "2027-03-11", endDate = "2027-03-11", dayPart = "Morning"
        });
        await AssertProblemAsync(half, HttpStatusCode.InternalServerError);
        Assert.Empty(await ReadDatabaseAsync(this));
        await BalanceAssertions.CheckAsync(this);
    }
}
