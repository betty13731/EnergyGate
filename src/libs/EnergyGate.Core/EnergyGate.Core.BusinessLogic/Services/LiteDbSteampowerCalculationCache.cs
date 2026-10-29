using LiteDB;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Локальное хранилище снимков расчёта и сверок в LiteDB.</summary>
public class LiteDbSteampowerCalculationCache : SteampowerCalculationCacheBase, IDisposable
{
    private readonly LiteDatabase database;
    private readonly ILiteCollection<BsonDocument> collection;

    public LiteDbSteampowerCalculationCache()
    {
        LiteDBPragmas.I_AM_AWARE_MY_DATABASE_BREAKS_WHEN_I_USE_THIS();
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnergyGate");
        Directory.CreateDirectory(directory);
        database = new LiteDatabase(Path.Combine(directory, "steampower-cache.db"));
        collection = database.GetCollection("calculation_cache_bson");
    }

    protected override Task<CacheEntry?> ReadAsync(string key, CancellationToken cancellationToken) => Task.Run(() =>
    {
        try
        {
            var document = collection.FindById(key);
            return document is null
                ? null
                : new CacheEntry(document["created_utc"].AsInt64, document["payload"].AsString);
        }
        catch (Exception exception) when (exception is LiteException or IOException)
        {
            return null;
        }
    }, cancellationToken);

    protected override Task WriteAsync(string key, CacheEntry entry, CancellationToken cancellationToken) => Task.Run(() =>
    {
        try
        {
            collection.Upsert(new BsonDocument
            {
                ["_id"] = key,
                ["created_utc"] = entry.CreatedUtc,
                ["payload"] = (string)entry.Payload
            });
        }
        catch (Exception exception) when (exception is LiteException or IOException)
        {
        }
    }, cancellationToken);

    protected override T Deserialize<T>(object payload)
    {
        try
        {
            return JsonSerializer.Deserialize<T>((string)payload)!;
        }
        catch (LiteException)
        {
            return default!;
        }
    }

    protected override object? Serialize<T>(T value)
    {
        try
        {
            return JsonSerializer.Serialize(value);
        }
        catch (LiteException)
        {
            return null;
        }
    }

    public override Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken) => Task.Run(() =>
    {
        foreach (var key in keys)
            collection.Delete(key);
    }, cancellationToken);

    public override Task ClearAllAsync(CancellationToken cancellationToken) => Task.Run(() =>
    {
        collection.DeleteAll();
    }, cancellationToken);

    public void Dispose() => database.Dispose();
}
