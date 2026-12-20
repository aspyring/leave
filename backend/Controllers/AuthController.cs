using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Leave.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

/// <summary>Manages browser sessions without returning the credential to application scripts.</summary>
/// <param name="auth">The account verification service.</param>
/// <param name="tokens">The issuer of fixed-lifetime credentials.</param>
/// <param name="browser">The shared cookie policy.</param>
/// <param name="logger">The logger for correlated events without private request content.</param>
[ApiController]
[Authorize]
[Route("api/auth")]
public sealed class AuthController(AuthService auth, JwtTokenService tokens, BrowserSecurity browser,
    ILogger<AuthController> logger) : ControllerBase
{
    /// <summary>Normalises the address only and issues an HttpOnly cookie on successful verification.</summary>
    /// <param name="request">The submitted email and password.</param>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>Account details, a validation problem, or the same 401 for unknown accounts and incorrect passwords.</returns>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<CurrentUserResponse>> SignIn(SignInRequest request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (!new EmailAddressAttribute().IsValid(email))
        {
            ModelState.AddModelError(nameof(request.Email), "Enter a valid email address.");
            return ValidationProblem(ModelState);
        }

        var user = await auth.AuthenticateAsync(email, request.Password, cancellationToken);
        if (user is null)
        {
            logger.LogWarning("Sign-in rejected ({TraceId})", HttpContext.TraceIdentifier);
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Invalid email or password.");
        }

        var (value, expires) = tokens.Issue(user);
        Response.Cookies.Append(JwtTokenService.CookieName, value, browser.CookieOptions(Request.IsHttps, expires));
        logger.LogInformation("Sign-in succeeded ({TraceId})", HttpContext.TraceIdentifier);
        return new CurrentUserResponse(user.Id, user.DisplayName, user.Email, user.Role.ToString());
    }

    /// <summary>Restores the session from validated claims and the current database role.</summary>
    /// <param name="cancellationToken">Signals cancellation of the asynchronous database work.</param>
    /// <returns>Current profile details or an authentication challenge.</returns>
    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserResponse>> GetCurrentUser(CancellationToken cancellationToken)
    {
        if (!JwtAuthentication.TryGetUserId(User, out var userId))
        {
            return Challenge();
        }

        var user = await auth.GetCurrentUserAsync(userId, User.FindFirstValue(JwtTokenService.RoleClaim), cancellationToken);
        return user is null ? Challenge() : user;
    }

    /// <summary>
    /// Deletes the browser cookie at the original path. This does not revoke a copied token before expiry.
    /// </summary>
    /// <returns>An empty 204 response to the authenticated caller.</returns>
    [HttpPost("logout")]
    public IActionResult LogOut()
    {
        Response.Cookies.Delete(JwtTokenService.CookieName, browser.CookieOptions(Request.IsHttps));
        logger.LogInformation("Signed out ({TraceId})", HttpContext.TraceIdentifier);
        return NoContent();
    }
}
