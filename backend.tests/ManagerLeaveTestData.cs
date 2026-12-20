using System.Net.Http.Json;
using Leave.Api.Data;

namespace Leave.Api.Tests;

/// <summary>Shares direct manager calls and independent database verification across lifecycle suites.</summary>
internal static class ManagerLeaveTestData
{
    /// <summary>The manager route prefix, separate from employee history.</summary>
    internal const string Requests = "/api/manager/requests";

    /// <summary>Posts a decision using the chosen reviewer session and supplied body.</summary>
    /// <param name="manager">The client acting as reviewer.</param>
    /// <param name="id">The request identifier.</param>
    /// <param name="action">The manager action to exercise.</param>
    /// <param name="input">The body to serialise, which may deliberately violate the contract.</param>
    /// <returns>The API response without assuming success.</returns>
    internal static Task<HttpResponseMessage> DecideAsync(HttpClient manager, long id, string action, object input) =>
        AuthTests.SendPostAsync(manager, $"{Requests}/{id}/{action}", JsonContent.Create(input));

    /// <summary>Finds one saved row in a fresh database read, independently of the decision receipt.</summary>
    /// <param name="fixture">The isolated host and database shared by this test class.</param>
    /// <param name="id">The request identifier.</param>
    /// <returns>The single matching request.</returns>
    internal static async Task<LeaveRequest> ReadRequestAsync(ApiFixture fixture, long id) =>
        (await EmployeeLeaveTestData.ReadDatabaseAsync(fixture)).Single(row => row.Id == id);
}
