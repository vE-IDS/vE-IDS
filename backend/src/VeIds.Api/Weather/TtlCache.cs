namespace VeIds.Api.Weather;

/// <summary>
/// Thread-safe TTL cache that deduplicates concurrent in-flight loads
/// and caches null on upstream failure for the TTL window.
/// </summary>
public sealed class TtlCache<T>(TimeSpan ttl, Func<string, Task<T?>> load, int maxEntries = 1000)
    where T : class
{
    private readonly Lock _gate = new();
    private readonly OrderedDictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);

    public Task<T?> GetOrLoadAsync(string key)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var hit) && hit.Expires > now)
                return hit.Value;

            _entries.Remove(key);
            if (_entries.Count >= maxEntries)
                _entries.RemoveAt(0);

            var task = LoadSafeAsync(key);
            _entries[key] = new CacheEntry(now + ttl, task);
            return task;
        }
    }

    private async Task<T?> LoadSafeAsync(string key)
    {
        try
        {
            return await load(key).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private sealed record CacheEntry(DateTimeOffset Expires, Task<T?> Value);
}
