using System.Net.Http.Json;
using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leave.Api.Tests;

internal static class EmployeeLeaveTestData
{
    public const string Route = "/api/employee/requests";
    public static readonly DateTimeOffset Now = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    public static async Task<HttpClient> SignInAsync(ApiFixture fixture, string account)
    {
        var client = fixture.Factory.CreateClient();
        using var login = await AuthTests.LoginAsync(client, $"{account}@example.test", ApiFixture.DemoPassword);
        login.EnsureSuccessStatusCode();
        return client;
    }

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
        database.LeaveRequests.Add(request);
        await database.SaveChangesAsync();
        return request.Id;
    }

    public static async Task<LeaveRequest[]> ReadDatabaseAsync(ApiFixture fixture)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().LeaveRequests
            .AsNoTracking().OrderBy(request => request.Id).ToArrayAsync();
    }
}
