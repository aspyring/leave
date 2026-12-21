using Leave.Api;
using Leave.Api.Auth;
using Leave.Api.Data;
using Leave.Api.Leave;
using Leave.Api.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore.Authentication.JwtBearer", LogLevel.None)
    .AddFilter("Microsoft.AspNetCore.Mvc.Formatters", LogLevel.None)
    .AddFilter("Microsoft.EntityFrameworkCore.Database", LogLevel.None)
    .AddFilter("Microsoft.EntityFrameworkCore.Query", LogLevel.None)
    // Save failures can include user data in the provider exception. ApiExceptionHandler logs type and trace only.
    .AddFilter("Microsoft.EntityFrameworkCore.Update", LogLevel.None)
    .AddFilter("Npgsql", LogLevel.None);
// Use the same trace identifier in problem responses and diagnostics so callers need not repeat private
// inputs.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddControllers().AddJsonOptions(options => options.AllowInputFormatterExceptionMessages = false);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddLeaveJwt();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<DummyPasswordHash>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddSingleton(new LeaveAllocations(2026, 2027));
builder.Services.AddScoped<LeaveBalanceService>();
builder.Services.AddScoped<LeaveRequestService>();
builder.Services.AddScoped<LeaveDecisionNotificationService>();
builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();
builder.Services.AddOptions<DecisionEmailOptions>()
    .BindConfiguration("DecisionEmail")
    .Validate<IWebHostEnvironment, BrowserSecurity>((options, environment, browser) =>
        options.IsValid(environment.EnvironmentName, browser.Origin), "Invalid local decision email configuration.")
    .ValidateOnStart();
// Protect endpoints by default. Anonymous actions must opt out explicitly, while role policies narrow
// access further.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build())
    .AddPolicy(LeavePolicies.Employee, policy => policy.RequireRole(LeavePolicies.Employee))
    .AddPolicy(LeavePolicies.Manager, policy => policy.RequireRole(LeavePolicies.Manager));
builder.Services.AddSingleton<BrowserSecurity>();
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>().Configure<BrowserSecurity>((options, security) => security.ConfigureCors(options));

// Share connection pooling, not change tracking. The three-second connection and command limits bound
// waits, including lock contention. A timeout is a storage failure, not proof of an overlap or stale
// decision.
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder
{
    Host = builder.Configuration["Database:Host"] ?? "localhost",
    Port = builder.Configuration.GetValue("Database:Port", 5432),
    Database = builder.Configuration["Database:Name"] ?? "leave",
    Username = builder.Configuration["Database:Username"] ?? "leave",
    Password = builder.Configuration["Database:Password"],
    Timeout = 3,
    CommandTimeout = 3
}.ConnectionString));
// Each request scope gets one context. Only local assessment hosts pass a demo password to the repeated
// seed.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>())
        .UseSeeding((context, _) =>
            DatabaseSeed.Seed((AppDbContext)context, builder.Environment.IsEnvironment(BrowserSecurity.LocalEnvironment)
                ? builder.Configuration["Database:DemoPassword"] : null)));

var app = builder.Build();
// Fail on invalid signing or browser settings before attempting database changes.
_ = app.Services.GetRequiredService<SymmetricSecurityKey>();
var browserSecurity = app.Services.GetRequiredService<BrowserSecurity>();

// Use the same synchronous migration path as the EF CLI. EF holds its migration lock
// while running the seed callback, including when the schema is already up to date.
using (var scope = app.Services.CreateScope())
{
    try
    {
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<AppDbContext>();
        database.Database.Migrate();
        await LeaveBalanceInitialiser.InitialiseAsync(database, services.GetRequiredService<LeaveBalanceService>(),
            services.GetRequiredService<LeaveAllocations>(), app.Lifetime.ApplicationStopping);
        app.Logger.LogInformation("Database migrations and seed completed");
    }
    catch (HolidayConflict conflict)
    {
        app.Logger.LogError("Startup aborted. {Conflict} Review the official calendar before correcting it.", conflict.Message);
        throw;
    }
    catch (BalanceConflict conflict)
    {
        app.Logger.LogError("Startup aborted. {Conflict} Review the reconciliation procedure before retrying.", conflict.Message);
        throw;
    }
    catch (Exception exception)
    {
        app.Logger.LogError("Database migrations or seed failed ({ExceptionType}); API startup aborted",
            exception.GetType().Name);
        throw new InvalidOperationException("Unable to initialize the database. Verify the database settings and availability.");
    }
}

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        // Apply no-store just before headers leave, including for private responses and error paths.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
    }
    await next(context);
});
app.UseExceptionHandler(new ExceptionHandlerOptions { SuppressDiagnosticsCallback = _ => true });
app.UseStatusCodePages();
app.UseRouting();
// Handle browser preflight before the request guard. Authenticate the cookie before evaluating role
// policies.
app.UseCors();
app.Use((context, next) => browserSecurity.CheckRequestAsync(context, next, app.Logger));
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

/// <summary>Exposes the application entry point to integration tests that host the real HTTP pipeline.</summary>
public partial class Program;
