using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var frontendOrigin = builder.Configuration["FrontendOrigin"] ?? "http://localhost:3000";

builder.Services.AddControllers();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(frontendOrigin)
    .WithMethods("GET")
    .AllowCredentials()));

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder
{
    Host = builder.Configuration["Database:Host"] ?? "localhost",
    Database = builder.Configuration["Database:Name"] ?? "leave",
    Username = builder.Configuration["Database:Username"] ?? "leave",
    Password = builder.Configuration["Database:Password"],
    Timeout = 3,
    CommandTimeout = 3
}.ConnectionString));

var app = builder.Build();

app.UseCors();
app.MapControllers();

app.Run();
