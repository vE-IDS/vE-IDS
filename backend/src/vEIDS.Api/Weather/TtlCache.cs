namespace vEIDS.Api.Weather;

/// <summary>
/// Thread-safe TTL cache that deduplicates concurrent in-flight loads
/// and caches null on upstream failure for the TTL window.
/// </summary>
public sealed class TtlCache<T>(TimeSpan ttl, int maxEntries = 1000)
    where T : class
{
    private readonly Lock _gate = new();
    private readonly OrderedDictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);

    public Task<T?> GetOrLoadAsync(string key, Func<string, Task<T?>> load)
    {
        var now = DateTimeOffset.UtcNow;
        lock (_gate)
        {
            if (_entries.TryGetValue(key, out var hit) && hit.Expires > now)
                return hit.Value;

            _entries.Remove(key);
            if (_entries.Count >= maxEntries)
                _entries.RemoveAt(0);

            var task = LoadAsync();
            _entries[key] = new(now + ttl, task);
            return task;
        }

        async Task<T?> LoadAsync()
        {
            try { return await load(key); }
            catch { return null; }
        }
    }

    private sealed record CacheEntry(DateTimeOffset Expires, Task<T?> Value);
}
