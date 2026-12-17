using System.ComponentModel.DataAnnotations;

namespace Leave.Api.Auth;

public sealed class SignInRequest
{
    [Required, StringLength(254)]
    public string Email { get; init; } = null!;

    [Required(AllowEmptyStrings = true), StringLength(1024, MinimumLength = 1)]
    public string Password { get; init; } = null!;
}

public sealed record CurrentUserResponse(long Id, string DisplayName, string Email, string Role);
