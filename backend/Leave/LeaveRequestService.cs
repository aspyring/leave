using Leave.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Leave.Api.Leave;

public sealed class LeaveRequestService(AppDbContext database)
{
    public async Task<IReadOnlyList<LeaveRequestResponse>> ListOwnAsync(long employeeId, CancellationToken cancellationToken)
    {
        var requests = await OwnRequests(employeeId)
            .OrderByDescending(request => request.CreatedAt)
            .ThenByDescending(request => request.Id)
            .ToListAsync(cancellationToken);
        return requests.Select(LeaveRequestResponse.From).ToArray();
    }

    public async Task<LeaveRequestResponse?> GetOwnAsync(long employeeId, long id, CancellationToken cancellationToken)
    {
        var request = await OwnRequests(employeeId).SingleOrDefaultAsync(request => request.Id == id, cancellationToken);
        return request is null ? null : LeaveRequestResponse.From(request);
    }

    private IQueryable<LeaveRequest> OwnRequests(long employeeId) =>
        database.LeaveRequests.AsNoTracking().Where(request => request.EmployeeId == employeeId);
}
