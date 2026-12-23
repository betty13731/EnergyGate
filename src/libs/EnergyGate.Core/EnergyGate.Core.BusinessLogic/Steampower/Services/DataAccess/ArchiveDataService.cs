using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using System.Data;
using System.Linq.Expressions;

namespace EnergyGate.Core.BusinessLogic.Services;

public class ArchivePeriodNotFoundException() : InvalidOperationException(
    "Архив за выбранный период не найден.");

public class ArchiveFrozenException() : InvalidOperationException("Архив защищён. Сначала снимите защиту.");

public class ArchiveSaveNotConfirmedException(Exception innerException) : InvalidOperationException(
    "Сохранение не подтверждено. Проверьте архив.", innerException);

public class ArchiveDataService : IArchiveDataService
{
    private static readonly Expression<Func<TreeSchema, TreeSchemaDto>> TreeSchemaDtoProjection = item => new TreeSchemaDto
    {
        Id = item.Id,
        Name = item.Name,
        Type = item.Type,
        Parent = item.Parent,
        Sign = item.Sign,
        TypeId = item.TypeId,
        TypeIdT = item.TypeIdT,
        DocId = item.DocId,
        Koe = item.Koe,
        Tag = item.Tag,
        IsChart = item.IsChart,
        Kod1C = item.Kod1C
    };
    private static readonly Func<TreeSchema, TreeSchemaDto> TreeSchemaDtoMapper = TreeSchemaDtoProjection.Compile();

    private readonly IDbContextFactory<ArchivesContext> contextFactory;
    private readonly ILogger<ArchiveDataService> logger;

    public ArchiveDataService(
        IDbContextFactory<ArchivesContext> contextFactory,
        ILogger<ArchiveDataService> logger)
    {
        this.contextFactory = contextFactory;
        this.logger = logger;
    }

    public async Task<bool> ArchiveExistsAsync(
        ArchivePeriod choice,
        DateTime date,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.ArchTreeSchema.AsNoTracking()
            .AnyAsync(item => item.Choice == choice && item.Date == date.Date, cancellationToken);
    }

    public async Task<(bool IsFrozen, DateTime? DateF)?> GetArchiveHeaderAsync(
        ArchivePeriod choice, DateTime date, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var header = await context.Archs.AsNoTracking()
            .Where(row => row.Choice == choice && row.Date == date.Date)
            .Select(row => new { IsFrozen = row.Frozen != "", row.DateF })
            .SingleOrDefaultAsync(cancellationToken);
        return header is null ? null : (header.IsFrozen, header.DateF);
    }

    public Task SetArchiveFrozenAsync(ArchivePeriod choice, DateTime date, bool frozen, CancellationToken cancellationToken) =>
        ExecuteArchiveTransactionAsync(async context =>
        {
            var header = await LockHeaderAsync(context, choice, date, cancellationToken)
                ?? throw new ArchivePeriodNotFoundException();
            if (!await context.ArchTreeSchema.AnyAsync(row => row.Choice == choice && row.Date == date.Date, cancellationToken))
                throw new ArchivePeriodNotFoundException();
            header.Frozen = frozen ? "Y" : "";
            await context.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

    private static async Task<Arch?> LockHeaderAsync(ArchivesContext context, ArchivePeriod choice, DateTime date,
        CancellationToken cancellationToken, bool requireWritable = false)
    {
        var query = context.Archs.Where(row => row.Choice == choice && row.Date == date.Date);
        if (context.Database.IsMySql())
        {
            var code = GetArchiveChoiceCode(choice);
            query = context.Archs.FromSql($"SELECT * FROM archs WHERE choice = {code} AND datetimestamp = {date.Date} FOR UPDATE");
        }
        var header = (await query.AsTracking().ToListAsync(cancellationToken)).SingleOrDefault();
        if (requireWritable && header is { Frozen.Length: > 0 }) throw new ArchiveFrozenException();
        return header;
    }

    private static string GetArchiveChoiceCode(ArchivePeriod choice) =>
        choice == ArchivePeriod.FirstDecade ? "d1" : choice == ArchivePeriod.SecondDecade ? "d2" : "m";

    public async Task<IReadOnlyList<ArchiveTreeDataDto>> GetCurrentTreeAsync(
        bool templatesOnly,
        CancellationToken cancellationToken = default)
    {
        var rows = await LoadSchemaAsync(cancellationToken);
        return rows.Where(item => !templatesOnly || item.DocId is DocumentType.BalanceTemplate
                or DocumentType.SppTemplate or DocumentType.BalanceTotal)
            .Select(item => new ArchiveTreeDataDto
            {
                Id = item.Id,
                Parent = item.Parent,
                DocId = item.DocId,
                Name = item.Name,
                Type = item.Type,
                Sign = item.Sign,
                TypeId = item.TypeId,
                TypeIdT = item.TypeIdT,
                Kod1C = item.Kod1C,
                Tag = item.Tag,
                Koe = item.Koe
            })
            .ToList();
    }

    // Один снимок на фабрику архивной БД. Изменяемые DTO расчёта создаются отдельно.
    private readonly SemaphoreSlim schemaGate = new(1, 1);
    private (string Version, List<TreeSchemaDto> Rows)? schema;

    private async Task<List<TreeSchemaDto>> LoadSchemaAsync(CancellationToken token)
    {
        await schemaGate.WaitAsync(token);
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(token);
            var query = context.TreeSchema.AsNoTracking().OrderBy(r => r.Parent).ThenBy(r => r.Id)
                .Select(TreeSchemaDtoProjection);
            if (context.Database.GetDbConnection() is not MySqlConnector.MySqlConnection)
                return await query.ToListAsync(token);

            // Проверяем также изменения, сделанные другим клиентом или напрямую в MySQL.
            Task<string> VersionAsync() => context.Database.SqlQueryRaw<string>("""
                SELECT COALESCE(SHA2(JSON_ARRAYAGG(JSON_ARRAY(id,name,type,parent,sign,type_id,
                    type_id_t,doc_id,koe,tag,chart,kod_1c)),256),'empty') AS `Value` FROM tree_schema
                """).SingleAsync(token);

            if (schema is { } cached && cached.Version == await VersionAsync()) return cached.Rows;
            return await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
                var version = await VersionAsync();
                var rows = await query.ToListAsync(token);
                await transaction.CommitAsync(token);
                schema = (version, rows);
                return rows;
            });
        }
        finally { schemaGate.Release(); }
    }

    public async Task<IReadOnlyList<TreeSchemaDto>> GetTreeSchemaAsync(
        DocumentType? documentType = null,
        CancellationToken cancellationToken = default)
    {
        var rows = await LoadSchemaAsync(cancellationToken);
        return rows.Where(item => documentType is null || item.DocId == documentType.Value)
            .OrderBy(item => item.DocId).Select(item => item.Copy()).ToList();
    }

    public async Task<TreeSchemaDto?> GetTreeSchemaByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.TreeSchema.AsNoTracking()
            .Where(item => item.Id == id)
            .Select(TreeSchemaDtoProjection)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<TreeSchemaDto?> GetTreeSchemaByDocumentAndIdAsync(
        DocumentType documentType,
        int id,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.TreeSchema.AsNoTracking()
            .Where(item => item.Id == id && item.DocId == documentType)
            .Select(TreeSchemaDtoProjection)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TreeSchemaDto>> GetTreeSchemaChildrenAsync(
        DocumentType documentType,
        int parentId,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.TreeSchema.AsNoTracking()
            .Where(item => item.DocId == documentType && item.Parent == (parentId == 0 ? (int?)null : parentId))
            .OrderBy(item => item.Id)
            .Select(TreeSchemaDtoProjection)
            .ToListAsync(cancellationToken);
    }

    public async Task<TResult> ExecuteTreeSchemaTransactionAsync<TResult>(
        Func<ITreeSchemaDataSession, CancellationToken, Task<TResult>> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        await using var strategyContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        var result = default(TResult)!;
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(isolationLevel, cancellationToken);
            result = await operation(new TreeSchemaDataSession(context), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
        return result;
    }

    public async Task<IReadOnlyList<ArchiveTreeDataDto>> GetArchivedTreeAsync(
        ArchivePeriod choice,
        DateTime date,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.ArchTreeSchema.AsNoTracking()
            .Where(item => item.Choice == choice && item.Date == date.Date)
            .OrderBy(item => item.Parent).ThenBy(item => item.Id)
            .Select(item => new ArchiveTreeDataDto
            {
                Id = item.Id,
                Parent = item.Parent,
                DocId = item.DocId,
                Name = item.Name,
                Type = item.Type,
                Sign = item.Sign,
                TypeId = item.TypeId,
                TypeIdT = item.TypeIdT,
                Kod1C = item.Kod1C,
                Data = item.Data,
                Auto = item.Auto,
                Addr = item.Addr,
                ComPort = item.ComPort,
                Tag = item.Tag,
                Koe = item.Koe,
                Ap = item.Ap,
                ApP = item.ApP,
                ApPPlus = item.ApPPlus,
                ApPMinus = item.ApPMinus,
                BalP = item.BalP,
                K = item.K,
                Klf = item.Klf,
                Cnst = item.Cnst,
                Ap1 = item.Ap1,
                Ap2 = item.Ap2,
                Ap3 = item.Ap3,
                ApC = item.ApC,
                Fl = item.Fl,
                ApPlus = item.ApPlus,
                ApMinus = item.ApMinus,
                Bal = item.Bal,
                Chart = item.Chart
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<DateTime> SaveArchiveSnapshotAsync(
        ArchivePeriod choice,
        DateTime date,
        IReadOnlyList<ArchiveTreeDataDto> rows,
        CancellationToken cancellationToken = default)
    {
        if (rows.Count == 0)
            throw new InvalidOperationException("Нет строк расчёта для сохранения в архив.");

        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = new ArchiveSaveExecutionStrategy(context);
        return await strategy.ExecuteAsync(async token =>
        {
            if (context.Database.GetDbConnection() is not MySqlConnection connection)
                return await WriteArchiveSnapshotAsync(context, choice, date, rows, token);

            // Блокировка по периоду действует и до появления строки в archs.
            await context.Database.OpenConnectionAsync(token);
            await using var guard = new MySqlCommand("SELECT GET_LOCK(SHA2(@key, 256), 10)", connection);
            var key = FormattableString.Invariant($"EnergyGate:{connection.Database}:archive:{GetArchiveChoiceCode(choice)}:{date:yyyyMMdd}");
            guard.Parameters.AddWithValue("@key", key);
            try
            {
                var acquired = await guard.ExecuteScalarAsync(token);
                if (acquired is null or DBNull || Convert.ToInt32(acquired) != 1)
                    throw new TimeoutException("Не получена блокировка записи архива за выбранный период.");

                return await WriteArchiveSnapshotAsync(context, choice, date, rows, token);
            }
            finally
            {
                if (connection.State == ConnectionState.Open)
                {
                    try
                    {
                        guard.CommandText = "SELECT RELEASE_LOCK(SHA2(@key, 256))";
                        await guard.ExecuteScalarAsync(CancellationToken.None);
                    }
                    catch (MySqlException exception)
                    {
                        logger.LogWarning(exception, "Не удалось освободить блокировку записи архива.");
                        await MySqlConnection.ClearPoolAsync(connection);
                    }
                }
            }
        }, cancellationToken);
    }

    private static async Task<DateTime> WriteArchiveSnapshotAsync(
        ArchivesContext context,
        ArchivePeriod choice,
        DateTime date,
        IReadOnlyList<ArchiveTreeDataDto> rows,
        CancellationToken cancellationToken)
    {
        await using var transaction = context.Database.IsMySql()
            ? await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            : await context.Database.BeginTransactionAsync(cancellationToken);
        var header = await LockHeaderAsync(context, choice, date, cancellationToken, requireWritable: true);
        if (header is null)
        {
            header = new Arch { Choice = choice, Date = date.Date };
            context.Archs.Add(header);
            await context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            await DeleteArchiveTreeRowsAsync(context, choice, date, cancellationToken);
        }

        foreach (var level in rows.OrderBy(item => item.Level).GroupBy(item => item.Level))
        {
            context.ArchTreeSchema.AddRange(level.Select(item => ToEntity(item, choice, date)));
            await context.SaveChangesAsync(cancellationToken);
        }

        header.DateF = DateTime.Now;
        await context.SaveChangesAsync(cancellationToken);
        var dateF = await context.Archs.AsNoTracking()
            .Where(item => item.Choice == choice && item.Date == date.Date)
            .Select(item => item.DateF)
            .SingleAsync(cancellationToken)
            ?? throw new InvalidOperationException("Дата записи архива не сохранена.");

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            throw new ArchiveSaveNotConfirmedException(exception);
        }
        return dateF;
    }

    private class ArchiveSaveExecutionStrategy(ArchivesContext context) : ExecutionStrategy(context, 0, TimeSpan.Zero)
    {
        protected override bool ShouldRetryOn(Exception exception) => false;
    }

    public async Task<int> DeleteArchiveSnapshotAsync(
        ArchivePeriod choice,
        DateTime date,
        CancellationToken cancellationToken = default)
    {
        var deleted = 0;
        await ExecuteArchiveTransactionAsync(async context =>
        {
            await LockHeaderAsync(context, choice, date, cancellationToken, requireWritable: true);
            deleted = await DeleteArchiveTreeRowsAsync(context, choice, date, cancellationToken);
            await context.Archs
                .Where(item => item.Choice == choice && item.Date == date.Date)
                .ExecuteDeleteAsync(cancellationToken);
        }, cancellationToken);
        return deleted;
    }

    private async Task ExecuteArchiveTransactionAsync(
        Func<ArchivesContext, Task> operation,
        CancellationToken cancellationToken)
    {
        await using var strategyContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await operation(context);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    private static async Task<int> DeleteArchiveTreeRowsAsync(
        ArchivesContext context,
        ArchivePeriod choice,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var remaining = await context.ArchTreeSchema
            .Where(item => item.Choice == choice && item.Date == date.Date)
            .Select(item => new { item.Id, item.Parent })
            .ToListAsync(cancellationToken);
        var count = remaining.Count;

        while (remaining.Count > 0)
        {
            var parentIds = remaining.Where(item => item.Parent.HasValue)
                .Select(item => item.Parent!.Value)
                .ToHashSet();
            var leaves = remaining.Where(item => !parentIds.Contains(item.Id))
                .Select(item => item.Id)
                .ToArray();
            if (leaves.Length == 0)
                throw new InvalidOperationException("В arch_tree_schema обнаружен цикл parent. Архив не удалён.");

            foreach (var batch in leaves.Chunk(500))
                await context.ArchTreeSchema
                    .Where(item => item.Choice == choice && item.Date == date.Date && batch.Contains(item.Id))
                    .ExecuteDeleteAsync(cancellationToken);
            var deletedIds = leaves.ToHashSet();
            remaining.RemoveAll(item => deletedIds.Contains(item.Id));
        }
        return count;
    }

    private static ArchTreeSchema ToEntity(ArchiveTreeDataDto row, ArchivePeriod choice, DateTime date) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Type = row.Type,
        Parent = row.Parent,
        Sign = row.Sign,
        TypeId = row.TypeId,
        TypeIdT = row.TypeIdT,
        DocId = row.DocId,
        Koe = row.Koe,
        Tag = row.Tag,
        Choice = choice,
        Date = date.Date,
        ApC = row.ApC,
        Fl = row.Fl,
        K = row.K,
        Addr = row.Addr,
        Ap = row.Ap,
        Cnst = row.Cnst,
        Klf = row.Klf,
        Auto = row.Auto,
        Data = row.Data,
        Ap1 = row.Ap1,
        Ap2 = row.Ap2,
        Ap3 = row.Ap3,
        ApPlus = row.ApPlus,
        ApMinus = row.ApMinus,
        Bal = row.Bal,
        ApP = row.ApP,
        ApPPlus = row.ApPPlus,
        ApPMinus = row.ApPMinus,
        BalP = row.BalP,
        Chart = row.Chart,
        ComPort = row.ComPort,
        Kod1C = row.Kod1C
    };

    private static TreeSchema ToTreeSchemaEntity(TreeSchemaDto row) => new()
    {
        Id = row.Id,
        Name = row.Name,
        Type = row.Type,
        Parent = row.Parent,
        Sign = row.Sign,
        TypeId = row.TypeId,
        TypeIdT = row.TypeIdT,
        DocId = row.DocId,
        Koe = row.Koe,
        Tag = row.Tag,
        IsChart = row.IsChart,
        Kod1C = row.Kod1C
    };

    private sealed class TreeSchemaDataSession(ArchivesContext context) : ITreeSchemaDataSession
    {
        private readonly Dictionary<(DocumentType DocumentType, int Id), TreeSchema> trackedNodes = [];

        public async Task<TreeSchemaDto?> GetByDocumentAndIdAsync(
            DocumentType documentType,
            int id,
            CancellationToken cancellationToken = default)
        {
            var entity = await FindTrackedNodeAsync(documentType, id, cancellationToken);
            return entity is null ? null : ToTreeSchemaDto(entity);
        }

        public async Task<IReadOnlyList<TreeSchemaDto>> GetChildrenAsync(
            DocumentType documentType,
            int parentId,
            CancellationToken cancellationToken = default) =>
            await context.TreeSchema.AsNoTracking()
                .Where(item => item.DocId == documentType && item.Parent == (parentId == 0 ? (int?)null : parentId))
                .OrderBy(item => item.Id)
                .Select(TreeSchemaDtoProjection)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyDictionary<int, int?>> GetParentMapAsync(
            DocumentType documentType,
            CancellationToken cancellationToken = default) =>
            await context.TreeSchema.AsNoTracking()
                .Where(item => item.DocId == documentType)
                .Select(item => new { item.Id, item.Parent })
                .ToDictionaryAsync(item => item.Id, item => item.Parent, cancellationToken);

        public async Task<int> GetNextIdAsync(DocumentType documentType, CancellationToken cancellationToken = default)
        {
            var next = (await context.TreeSchema.Where(item => item.DocId == documentType)
                .MaxAsync(item => (int?)item.Id, cancellationToken) ?? 0) + 1;
            // ID — общий ключ таблицы, даже если номера выделяются внутри документа.
            if (await context.TreeSchema.AnyAsync(item => item.Id == next, cancellationToken))
                next = await context.TreeSchema.MaxAsync(item => item.Id, cancellationToken) + 1;
            return next;
        }

        public void Add(TreeSchemaDto node) => context.TreeSchema.Add(ToTreeSchemaEntity(node));

        public async Task UpdateAsync(TreeSchemaDto node, CancellationToken cancellationToken = default)
        {
            var entity = await FindTrackedNodeAsync(node.DocId, node.Id, cancellationToken)
                ?? throw new InvalidOperationException("Узел структуры не найден.");
            entity.Parent = node.Parent;
            entity.Name = node.Name;
            entity.Type = node.Type;
            entity.Sign = node.Sign;
            entity.TypeId = node.TypeId;
            entity.TypeIdT = node.TypeIdT;
            entity.Koe = node.Koe;
            entity.Tag = node.Tag;
            entity.IsChart = node.IsChart;
            entity.Kod1C = node.Kod1C;
        }

        public async Task<bool> DeleteAsync(
            DocumentType documentType,
            int id,
            CancellationToken cancellationToken = default)
        {
            var entity = await FindTrackedNodeAsync(documentType, id, cancellationToken);
            if (entity is null)
                return false;
            context.TreeSchema.Remove(entity);
            return true;
        }

        private async Task<TreeSchema?> FindTrackedNodeAsync(
            DocumentType documentType,
            int id,
            CancellationToken cancellationToken)
        {
            if (trackedNodes.TryGetValue((documentType, id), out var cached))
                return cached;
            var entity = await context.TreeSchema.AsTracking()
                .SingleOrDefaultAsync(item => item.DocId == documentType && item.Id == id, cancellationToken);
            if (entity is not null)
                trackedNodes[(documentType, id)] = entity;
            return entity;
        }
    }

    private static TreeSchemaDto ToTreeSchemaDto(TreeSchema item) => TreeSchemaDtoMapper(item);
}
