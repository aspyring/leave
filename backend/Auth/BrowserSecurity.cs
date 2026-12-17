using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Leave.Api.Auth;

public sealed class BrowserSecurity
{
    public const string CsrfHeader = "X-CSRF-Protection";
    public const string LocalEnvironment = "LocalAssessment";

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

    public bool LocalHttp { get; }
    public string Origin { get; }

    public void ConfigureCors(CorsOptions options) => options.AddDefaultPolicy(policy => policy
        .WithOrigins(Origin)
        .WithMethods("GET", "HEAD", "POST")
        .WithHeaders("Content-Type", CsrfHeader)
        .AllowCredentials());

    public CookieOptions CookieOptions(bool isHttps, DateTimeOffset? expires = null) => new()
    {
        HttpOnly = true,
        Secure = isHttps || !LocalHttp,
        SameSite = SameSiteMode.Lax,
        Path = "/api",
        Expires = expires
    };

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

    private static bool HasSingleHeader(HttpRequest request, string name, string expected) =>
        request.Headers.TryGetValue(name, out var values) && values.Count == 1
        && string.Equals(values[0], expected, StringComparison.Ordinal);

    private static bool IsLoopbackHost(string host) =>
        Uri.TryCreate($"http://{host}", UriKind.Absolute, out var uri) && uri.IsLoopback;
}
