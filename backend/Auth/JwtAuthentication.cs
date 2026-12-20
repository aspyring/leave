using System.Globalization;
using System.Security.Claims;
using Leave.Api.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Leave.Api.Auth;

/// <summary>Configures cookie-only validation of signed JSON Web Tokens (JWTs) and safe API failures.</summary>
internal static class JwtAuthentication
{
    /// <summary>Registers issuance and validation against the same key, claim names and clock.</summary>
    /// <remarks>
    /// Signature, algorithm, issuer and audience checks establish provenance. The subject and role checks then
    /// reject identities the leave policies cannot interpret. Validation does not query the account on every
    /// request.
    /// </remarks>
    /// <param name="services">The API dependency registrations.</param>
    public static void AddLeaveJwt(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(provider => ReadKey(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<JwtTokenService>();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<SymmetricSecurityKey, TimeProvider>((options, key, clock) =>
            {
                options.MapInboundClaims = false;
                options.SaveToken = false;
                options.IncludeErrorDetails = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    IssuerSigningKey = key,
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [JwtTokenService.Algorithm],
                    ValidIssuer = JwtTokenService.Issuer,
                    ValidateIssuer = true,
                    ValidAudience = JwtTokenService.Audience,
                    ValidateAudience = true,
                    IgnoreTrailingSlashWhenValidatingAudience = false,
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    RoleClaimType = JwtTokenService.RoleClaim,
                    // The validity interval includes the start but excludes expiry. No grace period extends the one-hour
                    // session.
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = clock.GetUtcNow().UtcDateTime;
                        return expires is { } expiry && now < expiry
                            && (notBefore is null || notBefore.Value <= now);
                    }
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (context.Request.Cookies.TryGetValue(JwtTokenService.CookieName, out var token)
                            && !string.IsNullOrWhiteSpace(token))
                        {
                            context.Token = token;
                        }
                        else
                        {
                            // A null token alone would let JwtBearer read Authorization.
                            context.NoResult();
                        }
                        return Task.CompletedTask;
                    },
                    OnTokenValidated = context =>
                    {
                        var role = context.Principal?.FindFirstValue(JwtTokenService.RoleClaim);
                        if (!TryGetUserId(context.Principal, out _)
                            || role is not (nameof(UserRole.Employee) or nameof(UserRole.Manager)))
                        {
                            context.Fail("Invalid account claims.");
                        }
                        return Task.CompletedTask;
                    },
                    OnChallenge = context =>
                    {
                        context.HandleResponse();
                        context.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
                        return RejectAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "Authentication required");
                    },
                    OnForbidden = context => RejectAsync(context.HttpContext, StatusCodes.Status403Forbidden,
                        "Role authorization rejected")
                };
            });
    }

    /// <summary>Reports an authentication or role failure without revealing token validation details.</summary>
    /// <param name="context">The current HTTP exchange.</param>
    /// <param name="status">401 for absent or invalid authentication, or 403 for a denied role.</param>
    /// <param name="outcome">A fixed diagnostic label rather than client data.</param>
    /// <returns>A task that writes the problem response.</returns>
    private static Task RejectAsync(HttpContext context, int status, string outcome)
    {
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Leave.Api.Security");
        logger.LogInformation("{Outcome} ({TraceId})", outcome, context.TraceIdentifier);
        return Results.Problem(statusCode: status).ExecuteAsync(context);
    }

    /// <summary>Reads a positive account key from a principal already validated by the authentication handler.</summary>
    /// <param name="principal">The current identity, if present.</param>
    /// <param name="userId">The parsed identifier, usable only on success.</param>
    /// <returns>False for a missing, malformed or non-positive subject.</returns>
    public static bool TryGetUserId(ClaimsPrincipal? principal, out long userId) =>
        long.TryParse(principal?.FindFirstValue(JwtTokenService.SubjectClaim),
            NumberStyles.None, CultureInfo.InvariantCulture, out userId) && userId > 0;

    /// <summary>Decodes the configured signing material without including its value in diagnostics.</summary>
    /// <param name="configuration">The host settings, including environment overrides.</param>
    /// <returns>The symmetric key shared by issuance and validation.</returns>
    /// <exception cref="InvalidOperationException">The setting does not decode to 32 to 256 bytes.</exception>
    private static SymmetricSecurityKey ReadKey(IConfiguration configuration)
    {
        var encoded = configuration["Authentication:SigningKey"];
        Span<byte> bytes = stackalloc byte[256];
        if (!Convert.TryFromBase64String(encoded ?? "", bytes, out var written) || written < 32)
        {
            throw new InvalidOperationException(
                "Configure Authentication:SigningKey as Base64 containing 32–256 random bytes.");
        }
        return new SymmetricSecurityKey(bytes[..written].ToArray());
    }
}
