using System.Text.RegularExpressions;
using vEIDS.Api.Contracts;

namespace vEIDS.Api.Weather;

public static partial class WeatherEndpoints
{
    [GeneratedRegex("^[A-Z0-9]{3,4}$")]
    private static partial Regex IcaoRegex();

    public static void MapWeatherEndpoints(this RouteGroupBuilder app)
    {
        app.MapGet("/atis/{icao}", async (string icao, WeatherService weather) =>
        {
            var normalized = icao.ToUpperInvariant();
            if (!IcaoRegex().IsMatch(normalized))
                return Results.BadRequest(new ErrorResponse("Invalid airport"));

            return Results.Ok(await weather.GetAirportWeatherAsync(normalized));
        })
        .Produces<AtisResponse>()
        .Produces<ErrorResponse>(400)
        .WithName("GetAtis")
        .WithTags("Weather");
    }
}
