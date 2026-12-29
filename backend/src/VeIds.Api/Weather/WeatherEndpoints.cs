using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.HttpResults;
using VeIds.Api.Contracts;

namespace VeIds.Api.Weather;

public static partial class WeatherEndpoints
{
    [GeneratedRegex("^[A-Z0-9]{3,4}$")]
    private static partial Regex IcaoRegex();

    public static IEndpointRouteBuilder MapWeatherEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/atis/{icao}", async Task<Results<Ok<AtisResponse>, BadRequest<ErrorResponse>>> (
            string icao,
            WeatherService weatherService) =>
        {
            var normalized = icao.ToUpperInvariant();
            if (!IcaoRegex().IsMatch(normalized))
                return TypedResults.BadRequest(new ErrorResponse("Invalid airport"));

            var report = await weatherService.GetAirportWeatherAsync(normalized).ConfigureAwait(false);
            return TypedResults.Ok(report);
        })
        .WithName("GetAtis")
        .WithTags("Weather");

        return app;
    }
}
