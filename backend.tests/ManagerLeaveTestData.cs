using System.Net.Http.Json;
using Leave.Api.Data;

namespace Leave.Api.Tests;

internal static class ManagerLeaveTestData
{
    internal const string Requests = "/api/manager/requests";

    internal static Task<HttpResponseMessage> DecideAsync(HttpClient manager, long id, string action, object input) =>
        AuthTests.SendPostAsync(manager, $"{Requests}/{id}/{action}", JsonContent.Create(input));

    internal static async Task<LeaveRequest> ReadRequestAsync(ApiFixture fixture, long id) =>
        (await EmployeeLeaveTestData.ReadDatabaseAsync(fixture)).Single(row => row.Id == id);
}
