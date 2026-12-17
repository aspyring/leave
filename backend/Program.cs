using Leave.Api.Auth;
using Leave.Api.Data;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var frontendOrigin = builder.Configuration["FrontendOrigin"] ?? "http://localhost:3000";

builder.Services.AddControllers();
builder.Services.AddLeaveJwt();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(frontendOrigin)
    .WithMethods("GET")
    .AllowCredentials()));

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
            DatabaseSeed.Seed((AppDbContext)context, builder.Configuration["Database:DemoPassword"])));

var app = builder.Build();
_ = app.Services.GetRequiredService<SymmetricSecurityKey>();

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

app.UseCors();
app.UseAuthentication();
app.MapControllers();

app.Run();

public partial class Program;
