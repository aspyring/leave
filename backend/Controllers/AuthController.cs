using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Leave.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leave.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/auth")]
public sealed class AuthController(AuthService auth, JwtTokenService tokens, BrowserSecurity browser,
    ILogger<AuthController> logger) : ControllerBase
{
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

    [HttpPost("logout")]
    public IActionResult LogOut()
    {
        Response.Cookies.Delete(JwtTokenService.CookieName, browser.CookieOptions(Request.IsHttps));
        logger.LogInformation("Signed out ({TraceId})", HttpContext.TraceIdentifier);
        return NoContent();
    }
}
