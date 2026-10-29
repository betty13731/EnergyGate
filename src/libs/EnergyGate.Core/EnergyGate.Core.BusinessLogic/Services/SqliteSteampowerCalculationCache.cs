using System.Text.Json;
using EnergyGate.Core.BusinessLogic.Abstractions;
using Microsoft.Data.Sqlite;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Локальное хранилище снимков расчёта и сверок без изменения MySQL.</summary>
public class SqliteSteampowerCalculationCache : SteampowerCalculationCacheBase
{
    private readonly string connectionString;
    private readonly SemaphoreSlim schemaLock = new(1, 1);
    private bool schemaInitialized;

    public SqliteSteampowerCalculationCache()
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnergyGate");
        Directory.CreateDirectory(directory);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "steampower-cache.sqlite")
        }.ToString();
    }

    protected override async Task<CacheEntry?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT created_utc, payload FROM calculation_cache WHERE cache_key = $key";
            command.Parameters.AddWithValue("$key", key);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken)) return null;
            return new CacheEntry(reader.GetInt64(0), reader.GetString(1));
        }
        catch (Exception exception) when (exception is SqliteException or IOException)
        {
            return null;
        }
    }

    protected override async Task WriteAsync(string key, CacheEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO calculation_cache(cache_key, created_utc, payload) VALUES($key, $created, $payload) ON CONFLICT(cache_key) DO UPDATE SET created_utc = excluded.created_utc, payload = excluded.payload";
            command.Parameters.AddWithValue("$key", key);
            command.Parameters.AddWithValue("$created", entry.CreatedUtc);
            command.Parameters.AddWithValue("$payload", (string)entry.Payload);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is SqliteException or IOException)
        {
        }
    }

    protected override T Deserialize<T>(object payload) => JsonSerializer.Deserialize<T>((string)payload)!;

    protected override string Serialize<T>(T value) => JsonSerializer.Serialize(value);

    public override async Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 0) return;
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        var parameters = keys.Select((_, index) => $"$key{index}").ToArray();
        command.CommandText = $"DELETE FROM calculation_cache WHERE cache_key IN ({string.Join(",", parameters)})";
        for (var index = 0; index < keys.Count; index++)
            command.Parameters.AddWithValue(parameters[index], keys[index]);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public override async Task ClearAllAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM calculation_cache";
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            if (!schemaInitialized)
            {
                await schemaLock.WaitAsync(cancellationToken);
                try
                {
                    if (!schemaInitialized)
                    {
                        await using var command = connection.CreateCommand();
                        command.CommandText = "CREATE TABLE IF NOT EXISTS calculation_cache (cache_key TEXT PRIMARY KEY, created_utc INTEGER NOT NULL, payload TEXT NOT NULL)";
                        await command.ExecuteNonQueryAsync(cancellationToken);
                        schemaInitialized = true;
                    }
                }
                finally
                {
                    schemaLock.Release();
                }
            }
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
