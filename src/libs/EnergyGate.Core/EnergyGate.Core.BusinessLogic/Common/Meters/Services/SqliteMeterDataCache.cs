using System.Text.Json;
using EnergyGate.Core.BusinessLogic.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Core.BusinessLogic.Services;

// Одна запись на источник, месяц и прибор. Пропущенные часы не заполняются нулями.
internal class SqliteMeterDataCache(ILogger logger)
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);
    private bool disabled;

    private static SqliteConnection Open()
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnergyGate");
        Directory.CreateDirectory(directory);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "meter-data.sqlite"), DefaultTimeout = 30
        }.ToString());
        try
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS power_hourly(
                    source TEXT, month INTEGER, meter INTEGER, created INTEGER, payload BLOB,
                    PRIMARY KEY(source,month,meter));
                CREATE TABLE IF NOT EXISTS energy_daily(
                    source TEXT, month INTEGER, meter INTEGER, created INTEGER, payload BLOB,
                    PRIMARY KEY(source,month,meter));
                """;
            command.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    internal async Task<(PowerReadingDto[] Power, EnergyReadingDto[] Energy)> LoadAsync(
        string source, DateTime month, int[] ids,
        Func<int[], Task<(PowerReadingDto[] Power, EnergyReadingDto[] Energy)>> load,
        CancellationToken token, bool refresh)
    {
        await Gate.WaitAsync(token);
        try
        {
            if (disabled) return await load(ids);
            var pending = ids.ToHashSet();
            var power = new List<PowerReadingDto>();
            var energy = new List<EnergyReadingDto>();
            var created = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            SqliteConnection? connection = null;
            SqliteTransaction? writer = null;
            try
            {
                // BEGIN IMMEDIATE сериализует заполнение и очистку общего файла между процессами.
                connection = Open();
                writer = connection.BeginTransaction(deferred: false);
                if (!refresh)
                {
                    using var query = connection.CreateCommand();
                    query.Transaction = writer;
                    query.CommandText = """
                        SELECT p.meter,p.payload,e.payload FROM power_hourly p
                        JOIN energy_daily e USING(source,month,meter)
                        WHERE p.source=$source AND p.month=$month AND p.created>$cut AND e.created=p.created
                        """;
                    query.Parameters.AddWithValue("$source", source);
                    query.Parameters.AddWithValue("$month", month.Ticks);
                    query.Parameters.AddWithValue("$cut", created - (long)Lifetime.TotalSeconds);
                    using var reader = query.ExecuteReader();
                    while (reader.Read())
                    {
                        token.ThrowIfCancellationRequested();
                        if (!pending.Remove(reader.GetInt32(0))) continue;
                        power.AddRange(JsonSerializer.Deserialize<PowerReadingDto[]>((byte[])reader[1]) ?? throw new JsonException());
                        energy.AddRange(JsonSerializer.Deserialize<EnergyReadingDto[]>((byte[])reader[2]) ?? throw new JsonException());
                    }
                }
            }
            catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or JsonException)
            {
                writer?.Dispose();
                connection?.Dispose();
                logger.LogWarning(ex, "Ошибка чтения кэша показаний");
                return await load(ids);
            }
            catch
            {
                writer?.Dispose();
                connection?.Dispose();
                throw;
            }
            using var opened = connection;
            using var transaction = writer;
            if (pending.Count == 0) return (power.ToArray(), energy.ToArray());
            var fresh = await load(pending.ToArray());
            power.AddRange(fresh.Power);
            energy.AddRange(fresh.Energy);
            try
            {
                var hours = fresh.Power.ToLookup(r => r.AccPointId);
                var days = fresh.Energy.ToLookup(r => r.AccPointId);
                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText = """
                    INSERT OR REPLACE INTO power_hourly VALUES($source,$month,$id,$created,$power);
                    INSERT OR REPLACE INTO energy_daily VALUES($source,$month,$id,$created,$energy);
                    """;
                insert.Parameters.AddWithValue("$source", source);
                insert.Parameters.AddWithValue("$month", month.Ticks);
                insert.Parameters.AddWithValue("$created", created);
                var meter = insert.Parameters.Add("$id", SqliteType.Integer);
                var profile = insert.Parameters.Add("$power", SqliteType.Blob);
                var boundaries = insert.Parameters.Add("$energy", SqliteType.Blob);
                foreach (var id in pending)
                {
                    token.ThrowIfCancellationRequested();
                    meter.Value = id;
                    profile.Value = JsonSerializer.SerializeToUtf8Bytes(hours[id]);
                    boundaries.Value = JsonSerializer.SerializeToUtf8Bytes(days[id]);
                    insert.ExecuteNonQuery();
                }
                transaction.Commit();
            }
            catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Ошибка записи кэша показаний");
            }
            return (power.ToArray(), energy.ToArray());
        }
        finally { Gate.Release(); }
    }

    internal async Task InvalidateAsync(string source, int[] ids, HashSet<DateTime> months, bool energy)
    {
        await Gate.WaitAsync();
        try
        {
            if (disabled) return;
            using var db = Open();
            using var transaction = db.BeginTransaction();
            using var command = db.CreateCommand();
            command.Transaction = transaction;
            // Показание может переноситься на последующие месяцы без измерений.
            const string filter = """
                WHERE source=$source AND meter IN (SELECT value FROM json_each($ids))
                AND ($history OR month IN (SELECT value FROM json_each($months)) OR ($energy AND month >= $first))
                """;
            command.CommandText = "DELETE FROM power_hourly " + filter + " RETURNING month";
            command.Parameters.AddWithValue("$history", months.Count == 0);
            command.Parameters.AddWithValue("$energy", energy);
            command.Parameters.AddWithValue("$first", months.Count == 0 ? 0 : months.Min().AddMonths(-1).Ticks);
            command.Parameters.AddWithValue("$months", JsonSerializer.Serialize(months.Select(d => d.Ticks)));
            command.Parameters.AddWithValue("$source", source);
            command.Parameters.AddWithValue("$ids", JsonSerializer.Serialize(ids));
            using (var reader = command.ExecuteReader())
                while (reader.Read()) months.Add(new DateTime(reader.GetInt64(0)));
            command.CommandText = "DELETE FROM energy_daily " + filter;
            command.ExecuteNonQuery();
            transaction.Commit();
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException)
        {
            disabled = true;
            logger.LogWarning(ex, "Кэш показаний отключён после ошибки очистки");
        }
        finally { Gate.Release(); }
    }
}
