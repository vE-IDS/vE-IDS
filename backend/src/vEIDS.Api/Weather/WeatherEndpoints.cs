using System.Text.RegularExpressions;
using vEIDS.Api.Contracts;

namespace vEIDS.Api.Weather;

public static partial class WeatherEndpoints
{
    [GeneratedRegex("^[A-Z0-9]{3,4}$")]
    private static partial Regex IcaoRegex();

    public static IEndpointRouteBuilder MapWeatherEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/atis/{icao}", async (
            string icao,
            WeatherService weatherService) =>
        {
            var normalized = icao.ToUpperInvariant();
            if (!IcaoRegex().IsMatch(normalized))
                return Results.BadRequest(new ErrorResponse("Invalid airport"));

            var report = await weatherService.GetAirportWeatherAsync(normalized);
            return Results.Ok(report);
        })
        .Produces<AtisResponse>()
        .Produces<ErrorResponse>(400)
        .WithName("GetAtis")
        .WithTags("Weather");

        return app;
    }
}
