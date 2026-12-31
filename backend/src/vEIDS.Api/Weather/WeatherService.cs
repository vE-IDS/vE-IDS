using System.Text.Json;
using Feed = System.Collections.Generic.Dictionary<string, vEIDS.Api.Weather.AtisEntry[]>;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.SignalR;
using vEIDS.Api.Hubs;

namespace vEIDS.Api.Weather;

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

public sealed class WeatherService
{
    private const string VatsimDataUrl = "https://data.vatsim.net/v3/vatsim-data.json";
    private const string MetarUrlPrefix = "https://aviationweather.gov/api/data/metar?ids=";
    private const string AirportUrlPrefix = "https://api-v2.aviationapi.com/v2/charts?airport=";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHubContext<AtisHub, IAtisClient> _hubContext;
    private readonly TtlCache<string> _metarCache;
    private readonly TtlCache<string> _airportCache;
    private readonly TtlCache<Feed> _feedCache;

    private readonly Lock _snapshotLock = new();
    private Dictionary<string, string> _previousSerialized = new(StringComparer.Ordinal);

    public WeatherService(IHttpClientFactory httpClientFactory, IHubContext<AtisHub, IAtisClient> hubContext)
    {
        _httpClientFactory = httpClientFactory;
        _hubContext = hubContext;
        _metarCache = new(TimeSpan.FromSeconds(120), LoadMetarAsync);
        _airportCache = new(TimeSpan.FromHours(24), LoadAirportNameAsync);
        _feedCache = new(TimeSpan.FromSeconds(29), LoadFeedAsync);
    }

    public Task RefreshFeedAsync() => _feedCache.GetOrLoadAsync("all");

    public async Task<AtisResponse> GetAirportWeatherAsync(string icao)
    {
        var feedTask = _feedCache.GetOrLoadAsync("all");
        var metarTask = _metarCache.GetOrLoadAsync(icao);
        var airportTask = _airportCache.GetOrLoadAsync(icao);

        await Task.WhenAll(feedTask, metarTask, airportTask);

        var feed = await feedTask;
        return new AtisResponse(
            Icao: icao,
            AtisEntries: feed?.GetValueOrDefault(icao) ?? [],
            FeedAvailable: feed is not null,
            Metar: await metarTask ?? string.Empty,
            AirportName: await airportTask);
    }

    private async Task<string?> LoadMetarAsync(string icao)
    {
        var client = _httpClientFactory.CreateClient("upstream");
        using var response = await client.GetAsync(MetarUrlPrefix + Uri.EscapeDataString(icao));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsStringAsync()).Trim();
    }

    private record AirportInfo([property: JsonPropertyName("airport_name")] string? Name);
    private record ChartData([property: JsonPropertyName("airport_data")] AirportInfo? Airport);
    private record VatsimData(AtisEntry?[]? Atis);

    private async Task<string?> LoadAirportNameAsync(string icao)
    {
        var client = _httpClientFactory.CreateClient("upstream");
        var data = await client.GetFromJsonAsync<ChartData>(AirportUrlPrefix + Uri.EscapeDataString(icao));
        return data?.Airport?.Name;
    }

    private async Task<Feed?> LoadFeedAsync(string _)
    {
        var client = _httpClientFactory.CreateClient("upstream");
        var data = await client.GetFromJsonAsync<VatsimData>(VatsimDataUrl);
        if (data?.Atis is null) return null;

        var feed = data.Atis.OfType<AtisEntry>()
            .Where(entry => !string.IsNullOrEmpty(entry.Callsign))
            .GroupBy(entry => entry.Callsign.Split('_', 2)[0])
            .ToDictionary(group => group.Key, group => group.ToArray());

        var snapshot = feed.ToDictionary(pair => pair.Key, pair => JsonSerializer.Serialize(pair.Value));
        string[] changed;
        lock (_snapshotLock)
        {
            changed = snapshot.Keys.Union(_previousSerialized.Keys)
                .Where(id => snapshot.GetValueOrDefault(id) != _previousSerialized.GetValueOrDefault(id))
                .ToArray();
            _previousSerialized = snapshot;
        }

        if (changed.Length > 0)
            await _hubContext.Clients.All.AtisChanged(changed);
        return feed;
    }
}
