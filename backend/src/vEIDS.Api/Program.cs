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

if (!isOpenApiGen)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsRelational())
        await db.Database.MigrateAsync();
}

if (args.Contains("--migrate"))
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
app.MapHub<AtisHub>(AtisHub.Route);

app.Run();

public partial class Program;
