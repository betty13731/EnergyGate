using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Extensions;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;

namespace EnergyGate.Core.BusinessLogic.Services;

public class ArchiveDataService : IArchiveDataService
{
    private readonly IDbContextFactory<ArchivesContext> contextFactory;
    private readonly ILogger<ArchiveDataService> logger;

    public ArchiveDataService(
        IDbContextFactory<ArchivesContext> contextFactory,
        ILogger<ArchiveDataService> logger)
    {
        this.contextFactory = contextFactory;
        this.logger = logger;
    }

    public Task<DatabaseAvailabilityDto> CheckAvailabilityAsync(
        string name,
        string server,
        int port,
        CancellationToken cancellationToken = default) =>
        contextFactory.CheckAvailabilityAsync(name, server, port, cancellationToken, logger);

    public async Task<bool> ArchiveExistsAsync(
        ArchivePeriod choice,
        DateTime date,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.ArchTreeSchema.AsNoTracking()
            .AnyAsync(item => item.Choice == choice && item.Date == date.Date, cancellationToken);
    }

    public async Task<IReadOnlyList<ArchiveTreeDataDto>> GetCurrentTreeAsync(
        bool templatesOnly,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.TreeSchema.AsNoTracking();
        if (templatesOnly)
            query = query.Where(item => item.DocId == DocumentType.BalanceTemplate || item.DocId == DocumentType.SppTemplate);

        return await query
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
                Tag = item.Tag,
                Koe = item.Koe
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TreeSchemaDto>> GetTreeSchemaAsync(
        DocumentType? documentType = null,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var query = context.TreeSchema.AsNoTracking();
        if (documentType is not null)
            query = query.Where(item => item.DocId == documentType.Value);

        return await query
            .OrderBy(item => item.DocId).ThenBy(item => item.Parent).ThenBy(item => item.Id)
            .Select(item => new TreeSchemaDto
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
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<TreeSchemaDto?> GetTreeSchemaByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.TreeSchema.AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new TreeSchemaDto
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
            })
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
            .Select(item => new TreeSchemaDto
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
            })
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TreeSchemaDto>> GetTreeSchemaChildrenAsync(
        DocumentType documentType,
        int parentId,
        CancellationToken cancellationToken = default)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.TreeSchema.AsNoTracking()
            .Where(item => item.DocId == documentType && item.Parent == parentId)
            .OrderBy(item => item.Id)
            .Select(item => new TreeSchemaDto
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
            })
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

    public Task SaveArchiveSnapshotAsync(
        ArchivePeriod choice,
        DateTime date,
        IReadOnlyList<ArchiveTreeDataDto> rows,
        CancellationToken cancellationToken = default) =>
        ExecuteArchiveTransactionAsync(async context =>
        {
            var archiveExists = await context.Archs.AnyAsync(
                item => item.Choice == choice && item.Date == date.Date,
                cancellationToken);
            if (!archiveExists)
                context.Archs.Add(new Arch { Choice = choice, Date = date.Date, DateF = DateTime.Now });

            foreach (var level in rows.OrderBy(item => item.Level).GroupBy(item => item.Level))
            {
                context.ArchTreeSchema.AddRange(level.Select(item => ToEntity(item, choice, date)));
                await context.SaveChangesAsync(cancellationToken);
            }
        }, cancellationToken);

    public Task ReplaceArchiveTreeAsync(
        ArchivePeriod choice,
        DateTime date,
        IReadOnlyList<ArchiveTreeDataDto> rows,
        CancellationToken cancellationToken = default) =>
        ExecuteArchiveTransactionAsync(async context =>
        {
            var archiveExists = await context.Archs.AsNoTracking().AnyAsync(
                item => item.Choice == choice && item.Date == date.Date,
                cancellationToken);
            if (!archiveExists)
                throw new InvalidOperationException("Для периода нет записи в archs. Сначала сформируйте расчёт через кнопку проверки архива.");

            await DeleteArchiveTreeRowsAsync(context, choice, date, cancellationToken);
            foreach (var level in rows.OrderBy(item => item.Level).GroupBy(item => item.Level))
            {
                context.ArchTreeSchema.AddRange(level.Select(item => ToEntity(item, choice, date)));
                await context.SaveChangesAsync(cancellationToken);
            }
        }, cancellationToken);

    public async Task<int> DeleteArchiveSnapshotAsync(
        ArchivePeriod choice,
        DateTime date,
        CancellationToken cancellationToken = default)
    {
        var deleted = 0;
        await ExecuteArchiveTransactionAsync(async context =>
        {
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
                .Where(item => item.DocId == documentType && item.Parent == parentId)
                .OrderBy(item => item.Id)
                .Select(item => new TreeSchemaDto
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
                })
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyDictionary<int, int?>> GetParentMapAsync(
            DocumentType documentType,
            CancellationToken cancellationToken = default) =>
            await context.TreeSchema.AsNoTracking()
                .Where(item => item.DocId == documentType)
                .Select(item => new { item.Id, item.Parent })
                .ToDictionaryAsync(item => item.Id, item => item.Parent, cancellationToken);

        public async Task<int> GetNextIdAsync(DocumentType documentType, CancellationToken cancellationToken = default) =>
            (await context.TreeSchema.Where(item => item.DocId == documentType)
                .MaxAsync(item => (int?)item.Id, cancellationToken) ?? 0) + 1;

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

    private static TreeSchemaDto ToTreeSchemaDto(TreeSchema item) => new()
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
}