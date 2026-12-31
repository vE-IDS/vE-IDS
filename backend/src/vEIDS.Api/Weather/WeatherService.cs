using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using vEIDS.Api.Hubs;

namespace vEIDS.Api.Weather;

using Feed = Dictionary<string, AtisEntry[]>;

public sealed record AtisEntry(
    [property: JsonPropertyName("callsign")] string Callsign,
    [property: JsonPropertyName("atis_code")] string? AtisCode,
    [property: JsonPropertyName("text_atis")] string[]? TextAtis);

public sealed record AtisResponse(
    string Icao,
    IReadOnlyList<AtisEntry> AtisEntries,
    bool FeedAvailable,
    string Metar,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AirportName);

public sealed class WeatherService(IHttpClientFactory clients, IHubContext<AtisHub, IAtisClient> hub)
{
    private const string VatsimDataUrl = "https://data.vatsim.net/v3/vatsim-data.json";
    private const string MetarUrlPrefix = "https://aviationweather.gov/api/data/metar?ids=";
    private const string AirportUrlPrefix = "https://api-v2.aviationapi.com/v2/charts?airport=";

    private readonly TtlCache<string> _metars = new(TimeSpan.FromMinutes(2));
    private readonly TtlCache<string> _airports = new(TimeSpan.FromDays(1));
    private readonly TtlCache<Feed> _feed = new(TimeSpan.FromSeconds(29));
    private Dictionary<string, string> _snapshot = [];

    public Task<Feed?> GetFeedAsync() => _feed.GetOrLoadAsync("all", LoadFeedAsync);

    public async Task<AtisResponse> GetAirportWeatherAsync(string icao)
    {
        var feedTask = GetFeedAsync();
        var metar = _metars.GetOrLoadAsync(icao, LoadMetarAsync);
        var airport = _airports.GetOrLoadAsync(icao, LoadAirportNameAsync);

        var feed = await feedTask;
        return new(icao, feed?.GetValueOrDefault(icao) ?? [], feed != null, await metar ?? "", await airport);
    }

    private async Task<string?> LoadMetarAsync(string icao)
    {
        using var client = clients.CreateClient("upstream");
        var report = await client.GetStringAsync(MetarUrlPrefix + Uri.EscapeDataString(icao));
        return report.Trim();
    }

    private record AirportInfo([property: JsonPropertyName("airport_name")] string? Name);
    private record ChartData([property: JsonPropertyName("airport_data")] AirportInfo? Airport);
    private record VatsimData(AtisEntry?[]? Atis);

    private async Task<string?> LoadAirportNameAsync(string icao)
    {
        using var client = clients.CreateClient("upstream");
        var data = await client.GetFromJsonAsync<ChartData>(AirportUrlPrefix + Uri.EscapeDataString(icao));
        return data?.Airport?.Name;
    }

    private async Task<Feed?> LoadFeedAsync(string _)
    {
        using var client = clients.CreateClient("upstream");
        var data = await client.GetFromJsonAsync<VatsimData>(VatsimDataUrl);
        if (data?.Atis is null) return null;

        var feed = data.Atis.OfType<AtisEntry>()
            .Where(entry => !string.IsNullOrEmpty(entry.Callsign))
            .GroupBy(entry => entry.Callsign.Split('_', 2)[0])
            .ToDictionary(group => group.Key, group => group.ToArray());

        var snapshot = feed.ToDictionary(pair => pair.Key, pair => JsonSerializer.Serialize(pair.Value));
        var previous = Interlocked.Exchange(ref _snapshot, snapshot);
        var changed = snapshot.Keys.Union(previous.Keys)
            .Where(id => snapshot.GetValueOrDefault(id) != previous.GetValueOrDefault(id))
            .ToArray();

        if (changed.Length > 0)
            await hub.Clients.All.AtisChanged(changed);
        return feed;
    }
}
