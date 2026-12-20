using Leave.Api.Data;

namespace Leave.Api.Auth;

/// <summary>
/// Names the endpoint policies that separate the two roles. Ownership is a separate query constraint.
/// </summary>
public static class LeavePolicies
{
    /// <summary>Restricts personal requests and balances to employees.</summary>
    public const string Employee = nameof(UserRole.Employee);
    /// <summary>Restricts the shared queue and decisions to managers.</summary>
    public const string Manager = nameof(UserRole.Manager);
}
