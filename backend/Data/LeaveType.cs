namespace Leave.Api.Data;

/// <summary>
/// Defines a category shared by requests and yearly balances, independently of its display wording.
/// </summary>
public sealed class LeaveType
{
    /// <summary>The stable primary key used by the allocation policy and API.</summary>
    public required string Code { get; set; }
    /// <summary>The human-readable label, which is not used to match reservations.</summary>
    public required string DisplayName { get; set; }
}
