using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using vEIDS.Api.Auth;
using vEIDS.Api.Config;
using vEIDS.Api.Data;
using vEIDS.Api.Hubs;
using vEIDS.Api.Weather;

var isOpenApiGen = Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

var builder = WebApplication.CreateBuilder(args);

builder.Configuration
    .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

var apiOptions = isOpenApiGen
    ? new ApiOptions
    {
        AppOrigin = "http://localhost:3000",
        ApiOrigin = "http://localhost:3001",
        DatabaseConnectionString = "Host=localhost;Database=unused",
        JwtSecretBytes = new byte[32],
    }
    : ApiOptions.FromConfiguration(builder.Configuration);
builder.Services.AddSingleton(apiOptions);

if (!isOpenApiGen && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    var host = builder.Configuration["HOST"] ?? "127.0.0.1";
    var port = builder.Configuration["PORT"] ?? "3001";
    builder.WebHost.UseUrls($"http://{host}:{port}");
}

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(apiOptions.AllowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(apiOptions.DatabaseConnectionString));

builder.Services.AddHttpClient("upstream", client => client.Timeout = TimeSpan.FromSeconds(8));
builder.Services.AddHttpClient("vatsim", client => client.Timeout = TimeSpan.FromSeconds(10));

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

builder.Services.AddOpenApi(options =>
{
    options.AddSchemaTransformer((schema, context, _) =>
    {
        if (context.JsonTypeInfo.Type == typeof(AtisResponse))
            schema.Required?.Remove("airportName");
        return Task.CompletedTask;
    });
});
builder.Services.AddSignalR();
builder.Services.AddSingleton<AtisConnectionTracker>();
builder.Services.AddSingleton<WeatherService>();
builder.Services.AddHostedService<AtisPollingService>();

var app = builder.Build();

var migrateOnly = args.Contains("--migrate", StringComparer.Ordinal);
if (!isOpenApiGen)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational())
        await db.Database.MigrateAsync();
}

if (migrateOnly)
    return;

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

app.UseCors();

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/auth"))
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Append("Referrer-Policy", "no-referrer");
    }
    await next();
});

app.MapAuthEndpoints();
app.MapWeatherEndpoints();
app.MapHub<AtisHub>("/hubs/atis");

app.Run();

public partial class Program;
