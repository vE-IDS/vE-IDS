using System.Text.Json;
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
    private readonly IHubContext<AtisHub> _hubContext;
    private readonly TtlCache<string> _metarCache;
    private readonly TtlCache<string> _airportCache;
    private readonly TtlCache<Dictionary<string, List<AtisEntry>>> _feedCache;

    private readonly Lock _snapshotLock = new();
    private Dictionary<string, string> _previousSerialized = new(StringComparer.Ordinal);

    public WeatherService(IHttpClientFactory httpClientFactory, IHubContext<AtisHub> hubContext)
    {
        _httpClientFactory = httpClientFactory;
        _hubContext = hubContext;
        _metarCache = new TtlCache<string>(TimeSpan.FromSeconds(120), LoadMetarAsync);
        _airportCache = new TtlCache<string>(TimeSpan.FromHours(24), LoadAirportNameAsync);
        _feedCache = new TtlCache<Dictionary<string, List<AtisEntry>>>(TimeSpan.FromSeconds(29), LoadFeedAsync);
    }

    public Task<Dictionary<string, List<AtisEntry>>?> RefreshFeedAsync() => _feedCache.GetOrLoadAsync("all");

    public async Task<AtisResponse> GetAirportWeatherAsync(string icao)
    {
        var feedTask = _feedCache.GetOrLoadAsync("all");
        var metarTask = _metarCache.GetOrLoadAsync(icao);
        var airportTask = _airportCache.GetOrLoadAsync(icao);

        await Task.WhenAll(feedTask, metarTask, airportTask).ConfigureAwait(false);

        var feed = await feedTask;
        var entries = feed is not null && feed.TryGetValue(icao, out var list)
            ? list
            : [];

        return new AtisResponse(
            Icao: icao,
            AtisEntries: entries,
            FeedAvailable: feed is not null,
            Metar: await metarTask ?? string.Empty,
            AirportName: await airportTask);
    }

    private async Task<string?> LoadMetarAsync(string icao)
    {
        var client = _httpClientFactory.CreateClient("upstream");
        using var response = await client.GetAsync(MetarUrlPrefix + Uri.EscapeDataString(icao)).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsStringAsync().ConfigureAwait(false)).Trim();
    }

    private async Task<string?> LoadAirportNameAsync(string icao)
    {
        var client = _httpClientFactory.CreateClient("upstream");
        using var response = await client.GetAsync(AirportUrlPrefix + Uri.EscapeDataString(icao)).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);
        if (doc.RootElement.TryGetProperty("airport_data", out var airportData) &&
            airportData.ValueKind == JsonValueKind.Object &&
            airportData.TryGetProperty("airport_name", out var nameProp) &&
            nameProp.ValueKind == JsonValueKind.String)
        {
            return nameProp.GetString();
        }
        return null;
    }

    private async Task<Dictionary<string, List<AtisEntry>>?> LoadFeedAsync(string _)
    {
        var client = _httpClientFactory.CreateClient("upstream");
        using var response = await client.GetAsync(VatsimDataUrl).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);

        var next = new Dictionary<string, List<AtisEntry>>(StringComparer.Ordinal);
        if (doc.RootElement.TryGetProperty("atis", out var atisArray) &&
            atisArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in atisArray.EnumerateArray())
            {
                if (!item.TryGetProperty("callsign", out var callsignProp) ||
                    callsignProp.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var callsign = callsignProp.GetString()!;
                var atisCode = item.TryGetProperty("atis_code", out var codeProp) &&
                               codeProp.ValueKind == JsonValueKind.String
                    ? codeProp.GetString()
                    : null;

                string[]? textAtis = null;
                if (item.TryGetProperty("text_atis", out var textProp) &&
                    textProp.ValueKind == JsonValueKind.Array)
                {
                    textAtis = textProp.EnumerateArray()
                        .Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() ?? string.Empty : string.Empty)
                        .ToArray();
                }

                var id = callsign.Split('_', 2)[0];
                if (!next.TryGetValue(id, out var bucket))
                {
                    bucket = [];
                    next[id] = bucket;
                }
                bucket.Add(new AtisEntry(callsign, atisCode, textAtis));
            }
        }

        var nextSerialized = new Dictionary<string, string>(next.Count, StringComparer.Ordinal);
        foreach (var (id, entries) in next)
            nextSerialized[id] = JsonSerializer.Serialize(entries);

        var changed = new List<string>();
        lock (_snapshotLock)
        {
            var keys = new HashSet<string>(_previousSerialized.Keys, StringComparer.Ordinal);
            keys.UnionWith(nextSerialized.Keys);

            foreach (var id in keys)
            {
                _previousSerialized.TryGetValue(id, out var prevValue);
                nextSerialized.TryGetValue(id, out var nextValue);
                if (!string.Equals(prevValue, nextValue, StringComparison.Ordinal))
                    changed.Add(id);
            }

            _previousSerialized = nextSerialized;
        }

        if (changed.Count > 0)
            await _hubContext.Clients.All.SendAsync("atis:changed", changed).ConfigureAwait(false);

        return next;
    }
}
