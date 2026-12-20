using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Leave.Api.Auth;

/// <summary>Keeps the trusted browser origin, cookie scope and request checks consistent (README D46-D48).</summary>
public sealed class BrowserSecurity
{
    /// <summary>Names the non-simple header that ordinary cross-site form submissions cannot set.</summary>
    public const string CsrfHeader = "X-CSRF-Protection";
    /// <summary>Identifies the only environment eligible for the explicit HTTP exception.</summary>
    public const string LocalEnvironment = "LocalAssessment";

    /// <summary>
    /// Validates a single origin rather than accepting an arbitrary URL or reflecting a caller's origin.
    /// </summary>
    /// <param name="configuration">The host settings, including environment overrides.</param>
    /// <param name="environment">The deployment environment that gates local exceptions.</param>
    /// <exception cref="InvalidOperationException">The configured origin is not permitted.</exception>
    public BrowserSecurity(IConfiguration configuration, IWebHostEnvironment environment)
    {
        LocalHttp = environment.IsEnvironment(LocalEnvironment)
            && configuration.GetValue<bool>("Authentication:AllowLocalHttp");
        Origin = configuration["FrontendOrigin"] ?? "http://localhost:3000";
        if (!Uri.TryCreate(Origin, UriKind.Absolute, out var uri)
            || Origin != uri.GetLeftPart(UriPartial.Authority)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || (uri.Scheme != Uri.UriSchemeHttps
                && !(LocalHttp && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            throw new InvalidOperationException("Configure FrontendOrigin as an exact HTTPS origin or an enabled loopback HTTP origin.");
        }
    }

    /// <summary>Indicates that both the assessment environment and the local HTTP option are enabled.</summary>
    public bool LocalHttp { get; }
    /// <summary>The exact scheme, host and port accepted for credentialed browser calls.</summary>
    public string Origin { get; }

    /// <summary>
    /// Configures cross-origin resource sharing (CORS) for the one frontend allowed to read credentialed
    /// responses.
    /// </summary>
    /// <param name="options">The policy collection used by CORS middleware.</param>
    public void ConfigureCors(CorsOptions options) => options.AddDefaultPolicy(policy => policy
        .WithOrigins(Origin)
        .WithMethods("GET", "HEAD", "POST")
        .WithHeaders("Content-Type", CsrfHeader)
        .AllowCredentials());

    /// <summary>Builds matching host-only options for issuing and deleting the API cookie.</summary>
    /// <remarks>
    /// Omitting Domain avoids sharing with subdomains. SameSite=Lax limits cross-site delivery but does not
    /// distinguish ports, so unsafe requests still require an exact origin.
    /// </remarks>
    /// <param name="isHttps">Whether this request used HTTPS, which always requires a Secure cookie.</param>
    /// <param name="expires">The token expiry for issuance, omitted when deleting the cookie.</param>
    /// <returns>Options that hide the token from scripts and restrict its path to the API.</returns>
    public CookieOptions CookieOptions(bool isHttps, DateTimeOffset? expires = null) => new()
    {
        HttpOnly = true,
        Secure = isHttps || !LocalHttp,
        SameSite = SameSiteMode.Lax,
        Path = "/api",
        Expires = expires
    };

    /// <summary>
    /// Guards API transport and rejects cross-site request forgery (CSRF) attempts before actions run.
    /// </summary>
    /// <remarks>
    /// Browsers attach cookies automatically. CORS alone cannot stop a simple form reaching the server, so even
    /// login and logout require the trusted origin and custom header. The header is not a secret or a
    /// substitute for authentication. GET and HEAD must stay read-only. OPTIONS allows preflight.
    /// </remarks>
    /// <param name="context">The current HTTP exchange.</param>
    /// <param name="next">The next middleware, invoked only when these checks allow it.</param>
    /// <param name="logger">The logger for correlated events without private request content.</param>
    /// <returns>A task completing after the rejection response or downstream pipeline.</returns>
    public async Task CheckRequestAsync(HttpContext context, RequestDelegate next, ILogger logger)
    {
        var request = context.Request;
        if (!request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)
            && !HttpMethods.IsOptions(request.Method)
            && (!HasSingleHeader(request, "Origin", Origin) || !HasSingleHeader(request, CsrfHeader, "1")))
        {
            logger.LogWarning("CSRF validation rejected a request ({TraceId})", context.TraceIdentifier);
            await Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "CSRF validation failed")
                .ExecuteAsync(context);
            return;
        }

        if (!request.IsHttps && !(LocalHttp && IsLoopbackHost(request.Host.Host)))
        {
            await Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "HTTPS is required")
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }

    /// <summary>Rejects ambiguous duplicate headers as well as mismatched values.</summary>
    /// <param name="request">The incoming browser request.</param>
    /// <param name="name">The header to inspect.</param>
    /// <param name="expected">The sole acceptable value.</param>
    /// <returns>True only for one exact ordinal match.</returns>
    private static bool HasSingleHeader(HttpRequest request, string name, string expected) =>
        request.Headers.TryGetValue(name, out var values) && values.Count == 1
        && string.Equals(values[0], expected, StringComparison.Ordinal);

    /// <summary>Checks the request host for the local HTTP exception, not the network address of the caller.</summary>
    /// <param name="host">The host without its port.</param>
    /// <returns>True if the host parses as loopback.</returns>
    private static bool IsLoopbackHost(string host) =>
        Uri.TryCreate($"http://{host}", UriKind.Absolute, out var uri) && uri.IsLoopback;
}
