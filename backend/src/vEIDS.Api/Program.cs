using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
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

var services = builder.Services;
var config = builder.Configuration;
var api = new ApiOptions(config, isOpenApiGen);
services.AddSingleton(api);

if (!isOpenApiGen && string.IsNullOrWhiteSpace(config["ASPNETCORE_URLS"]))
{
    var host = config["HOST"] ?? "127.0.0.1";
    var port = config["PORT"] ?? "3001";
    builder.WebHost.UseUrls($"http://{host}:{port}");
}

services.AddCors(cors => cors.AddDefaultPolicy(policy =>
    policy.WithOrigins(api.AllowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

services.AddDbContext<AppDbContext>(db => db.UseNpgsql(api.DatabaseConnectionString));
services.AddHttpClient("upstream", client => client.Timeout = TimeSpan.FromSeconds(8));
services.AddScoped<Sessions>();
services.AddAuthentication(SessionAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(
        SessionAuthenticationHandler.SchemeName, null);
services.AddAuthorization();
services.AddHttpClient<VatsimClient>("vatsim", client => client.Timeout = TimeSpan.FromSeconds(10));

services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);

services.AddOpenApi(options => options.AddSchemaTransformer((schema, context, _) =>
{
    if (context.JsonTypeInfo.Type == typeof(AtisResponse))
        schema.Required?.Remove("airportName");
    return Task.CompletedTask;
}));
services.AddSignalR();
services.AddSingleton<AtisConnectionTracker>();
services.AddSingleton<WeatherService>();
services.AddHostedService<AtisPollingService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

// CORS runs first so preflights succeed and 401 responses stay readable by the frontend.
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/auth"))
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Append("Referrer-Policy", "no-referrer");
    }
    await next();
});

var routes = app.MapGroup("/api")
    .RequireAuthorization();

routes.MapAuthEndpoints();
routes.MapWeatherEndpoints();

var hubs = app.MapGroup("/hubs")
    .RequireAuthorization();

hubs.MapHub<AtisHub>(AtisHub.Route);

app.Run();

public partial class Program;
