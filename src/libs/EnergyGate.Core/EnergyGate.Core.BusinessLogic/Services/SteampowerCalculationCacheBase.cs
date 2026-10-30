using System.Text.Json;
using EnergyGate.Core.BusinessLogic.Abstractions;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Общая реализация сериализации и доступа к кэшу расчётов.</summary>
public abstract class SteampowerCalculationCacheBase : ISteampowerCalculationCache
{
    public Task<T?> TryGetAsync<T>(string key, TimeSpan lifetime, CancellationToken cancellationToken) =>
        TryGetCoreAsync<T>(key, lifetime, cancellationToken);

    public Task<T?> TryGetPermanentAsync<T>(string key, CancellationToken cancellationToken) =>
        TryGetCoreAsync<T>(key, null, cancellationToken);

    private async Task<T?> TryGetCoreAsync<T>(string key, TimeSpan? lifetime, CancellationToken cancellationToken)
    {
        var entry = await ReadAsync(key, cancellationToken);
        if (entry is null) return default;

        var createdUtc = DateTimeOffset.FromUnixTimeMilliseconds(entry.CreatedUtc);
        if (lifetime.HasValue && DateTimeOffset.UtcNow - createdUtc > lifetime.Value)
            return default;

        try
        {
            return Deserialize<T>(entry.Payload);
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidCastException)
        {
            return default;
        }
    }

    public async Task StoreAsync<T>(string key, T value, CancellationToken cancellationToken)
    {
        var payload = Serialize(value);
        if (payload is null) return;
        var entry = new CacheEntry(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), payload);
        await WriteAsync(key, entry, cancellationToken);
    }

    public abstract Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken);
    public abstract Task ClearAllAsync(CancellationToken cancellationToken);

    protected abstract Task<CacheEntry?> ReadAsync(string key, CancellationToken cancellationToken);
    protected abstract Task WriteAsync(string key, CacheEntry entry, CancellationToken cancellationToken);
    protected abstract T Deserialize<T>(object payload);
    protected abstract object? Serialize<T>(T value);

    protected sealed record CacheEntry(long CreatedUtc, object Payload);
}
