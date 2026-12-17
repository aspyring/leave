using Leave.Api.Data;

namespace Leave.Api.Auth;

public static class LeavePolicies
{
    public const string Employee = nameof(UserRole.Employee);
    public const string Manager = nameof(UserRole.Manager);
}
