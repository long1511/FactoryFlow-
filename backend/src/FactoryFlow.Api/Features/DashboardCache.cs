using Microsoft.Extensions.Caching.Distributed;

namespace FactoryFlow.Api.Features;

/// <summary>Dashboard figures are cached (Redis in production, memory in dev) and dropped on every stock or order change.</summary>
public class DashboardCache(IDistributedCache cache)
{
    public const string Key = "dashboard:v1";

    public Task<string?> GetAsync(CancellationToken ct) => cache.GetStringAsync(Key, ct);

    public Task SetAsync(string json, CancellationToken ct) =>
        cache.SetStringAsync(Key, json, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) }, ct);

    public Task InvalidateAsync(CancellationToken ct = default) => cache.RemoveAsync(Key, ct);
}
