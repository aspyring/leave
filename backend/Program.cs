using Leave.Api.Auth;
using Leave.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddLeaveJwt();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<DummyPasswordHash>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().Build())
    .AddPolicy(LeavePolicies.Employee, policy => policy.RequireRole(LeavePolicies.Employee))
    .AddPolicy(LeavePolicies.Manager, policy => policy.RequireRole(LeavePolicies.Manager));
builder.Services.AddSingleton<BrowserSecurity>();
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>().Configure<BrowserSecurity>((options, security) => security.ConfigureCors(options));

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
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>())
        .UseSeeding((context, _) =>
            DatabaseSeed.Seed((AppDbContext)context, builder.Environment.IsEnvironment(BrowserSecurity.LocalEnvironment)
                ? builder.Configuration["Database:DemoPassword"] : null)));

var app = builder.Build();
_ = app.Services.GetRequiredService<SymmetricSecurityKey>();
var browserSecurity = app.Services.GetRequiredService<BrowserSecurity>();

// Use the same synchronous migration path as the EF CLI. EF holds its migration lock
// while running the seed callback, including when the schema is already up to date.
using (var scope = app.Services.CreateScope())
{
    try
    {
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
        app.Logger.LogInformation("Database migrations and seed completed");
    }
    catch (Exception exception)
    {
        app.Logger.LogError(exception, "Database migrations or seed failed; API startup aborted");
        throw;
    }
}

app.UseRouting();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers.CacheControl = "no-store";
    }
    await next(context);
});
app.UseCors();
app.Use((context, next) => browserSecurity.CheckRequestAsync(context, next, app.Logger));
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
