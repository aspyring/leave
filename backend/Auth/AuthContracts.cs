using System.ComponentModel.DataAnnotations;

namespace Leave.Api.Auth;

/// <summary>Accepts bounded credentials for verification. The response never echoes the password.</summary>
public sealed class SignInRequest
{
    /// <summary>The submitted address, normalised by the controller before lookup.</summary>
    [Required, StringLength(254)]
    public string Email { get; init; } = null!;

    /// <summary>The exact secret to verify. Whitespace is significant and must not be trimmed.</summary>
    [Required(AllowEmptyStrings = true), StringLength(1024, MinimumLength = 1)]
    public string Password { get; init; } = null!;
}

/// <summary>Describes the signed-in account without exposing the token or password hash.</summary>
/// <param name="Id">The account key used to distinguish sessions for different users.</param>
/// <param name="DisplayName">The name displayed by the application.</param>
/// <param name="Email">The stored account address.</param>
/// <param name="Role">The role used to select a dashboard, not proof of authorisation.</param>
public sealed record CurrentUserResponse(long Id, string DisplayName, string Email, string Role);
