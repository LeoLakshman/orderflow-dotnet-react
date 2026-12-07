using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;

namespace OrderFlow.Api.Services;

public interface ICacheService
{
    long Hits { get; }
    long Misses { get; }
    double HitRatio { get; }
    Task<string> GetCacheVersionAsync(CancellationToken cancellationToken = default);
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default);
    Task InvalidateAllAsync(CancellationToken cancellationToken = default);
    Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default);
}

public class CacheService : ICacheService
{
    private const string VersionKey = "orderflow:cache_version";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IDistributedCache _cache;
    private readonly TimeSpan _defaultTtl;
    private readonly ILogger<CacheService> _logger;
    private long _hits;
    private long _misses;

    public CacheService(IDistributedCache cache, IConfiguration configuration, ILogger<CacheService> logger)
    {
        _cache = cache;
        _logger = logger;
        var ttlSeconds = int.TryParse(configuration["CACHE_TTL_SECONDS"], out var parsed) ? parsed : 45;
        _defaultTtl = TimeSpan.FromSeconds(Math.Clamp(ttlSeconds, 5, 3600));
    }

    public long Hits => Interlocked.Read(ref _hits);
    public long Misses => Interlocked.Read(ref _misses);

    public double HitRatio
    {
        get
        {
            var h = Hits;
            var total = h + Misses;
            return total == 0 ? 0.0 : Math.Round((double)h / total, 4);
        }
    }

    public async Task<string> GetCacheVersionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var existing = await _cache.GetStringAsync(VersionKey, cancellationToken);
            if (!string.IsNullOrEmpty(existing))
            {
                return existing;
            }

            var initial = "1";
            await _cache.SetStringAsync(
                VersionKey,
                initial,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(7) },
                cancellationToken
            );
            return initial;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cache version read failed; falling back to unversioned key");
            return "1";
        }
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await _cache.GetStringAsync(key, cancellationToken);
            if (string.IsNullOrEmpty(json))
            {
                Interlocked.Increment(ref _misses);
                return default;
            }

            Interlocked.Increment(ref _hits);
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cache read failed for key {CacheKey}", key);
            Interlocked.Increment(ref _misses);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(value, JsonOptions);
            await _cache.SetStringAsync(
                key,
                json,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = ttl ?? _defaultTtl
                },
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cache write failed for key {CacheKey}", key);
        }
    }

    public async Task InvalidateAllAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var newVersion = Guid.NewGuid().ToString("N")[..12];
            await _cache.SetStringAsync(
                VersionKey,
                newVersion,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(7) },
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Cache invalidation failed");
        }
    }

    public async Task<bool> HealthCheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _cache.SetStringAsync(
                "orderflow:health_ping",
                "ok",
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10) },
                cancellationToken
            );
            var val = await _cache.GetStringAsync("orderflow:health_ping", cancellationToken);
            return val == "ok";
        }
        catch
        {
            return false;
        }
    }
}
