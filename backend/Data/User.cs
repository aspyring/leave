namespace Leave.Api.Data;

/// <summary>An Employee manages personal leave. A Manager reviews the shared queue.</summary>
public enum UserRole
{
    /// <summary>An employee submits and cancels personal leave and reads personal balances.</summary>
    Employee,
    /// <summary>A manager reviews the shared Pending queue and may approve or reject requests.</summary>
    Manager
}

/// <summary>Stores an account for sign-in and provides a stable row to lock even before the first request.</summary>
public sealed class User
{
    /// <summary>The generated key used as the token subject and as an owner or decision reference.</summary>
    public long Id { get; set; }
    /// <summary>The unique, lower-case sign-in address stored without surrounding whitespace.</summary>
    public required string Email { get; set; }
    /// <summary>The name shown to the signed-in user and, for employees, to reviewers.</summary>
    public required string DisplayName { get; set; }
    /// <summary>The encoded password verifier. Never include it in a response or log.</summary>
    public required string PasswordHash { get; set; }
    /// <summary>The single role issued at sign-in and used by the API policies.</summary>
    public UserRole Role { get; set; }
}
