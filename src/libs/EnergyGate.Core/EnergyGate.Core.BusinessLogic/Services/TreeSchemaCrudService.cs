using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.DataAccess.Context;
using EnergyGate.Core.Domen.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>Изменяет tree_schema, сохраняя целостность дерева и уникальность ID документа.</summary>
public class TreeSchemaCrudService(IDbContextFactory<ArchivesContext> archivesFactory) : ITreeSchemaCrudService
{
    public async Task<IReadOnlyList<TreeSchemaDto>> GetAllAsync(DocumentType? documentType = null, CancellationToken cancellationToken = default)
    {
        await using var db = await archivesFactory.CreateDbContextAsync(cancellationToken);
        var query = db.TreeSchema.AsNoTracking();
        if (documentType is not null) query = query.Where(item => item.DocId == documentType.Value);
        return await query.OrderBy(item => item.DocId).ThenBy(item => item.Parent).ThenBy(item => item.Id)
            .Select(ToDtoExpression).ToListAsync(cancellationToken);
    }

    public async Task<TreeSchemaDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        await using var db = await archivesFactory.CreateDbContextAsync(cancellationToken);
        return await db.TreeSchema.AsNoTracking().Where(item => item.Id == id).Select(ToDtoExpression).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<TreeSchemaDto?> GetByDocumentAndIdAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default)
    {
        await using var db = await archivesFactory.CreateDbContextAsync(cancellationToken);
        return await db.TreeSchema.AsNoTracking().Where(item => item.Id == id && item.DocId == documentType)
            .Select(ToDtoExpression).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TreeSchemaDto>> GetChildrenAsync(DocumentType documentType, int parentId, CancellationToken cancellationToken = default)
    {
        await using var db = await archivesFactory.CreateDbContextAsync(cancellationToken);
        return await db.TreeSchema.AsNoTracking()
            .Where(item => item.DocId == documentType && item.Parent == parentId)
            .OrderBy(item => item.Id)
            .Select(ToDtoExpression)
            .ToListAsync(cancellationToken);
    }

    public async Task<TreeSchemaDto> CreateAsync(CreateTreeSchemaDto request, CancellationToken cancellationToken = default)
    {
        // Serializable и execution strategy защищают инкремент ID от параллельных добавлений.
        ValidateRequest(request.DocId, request.ParentId);
        await using var strategyContext = await archivesFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        TreeSchemaDto? result = null;
        await strategy.ExecuteAsync(async () =>
        {
            await using var db = await archivesFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            await EnsureParentAsync(db, request.DocId, request.ParentId, cancellationToken);
            var source = request.SourceNodeId is int sourceId
                ? await db.TreeSchema.AsNoTracking().SingleOrDefaultAsync(item => item.Id == sourceId && item.DocId == request.DocId, cancellationToken)
                : null;
            if (request.SourceNodeId.HasValue && source is null) throw new InvalidOperationException("Исходный узел не найден в указанном документе.");
            var id = (await db.TreeSchema.Where(item => item.DocId == request.DocId).MaxAsync(item => (int?)item.Id, cancellationToken) ?? 0) + 1;
            var entity = new TreeSchema { Id = id, DocId = request.DocId, Parent = request.ParentId == 0 ? null : request.ParentId, Name = request.Name.Trim(), Type = request.Type, Sign = request.Sign, TypeId = request.TypeId ?? source?.TypeId, TypeIdT = request.TypeIdT ?? source?.TypeIdT, Koe = request.Koe ?? source?.Koe, Tag = request.Tag ?? source?.Tag, IsChart = request.IsChart || source?.IsChart == true, Kod1C = request.Kod1C ?? source?.Kod1C };
            db.TreeSchema.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            result = ToDto(entity);
        });
        return result!;
    }

    public async Task<TreeSchemaDto?> UpdateAsync(UpdateTreeSchemaDto request, CancellationToken cancellationToken = default)
    {
        if (request.ParentId < 0) throw new ArgumentOutOfRangeException(nameof(request.ParentId));
        await using var db = await archivesFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.TreeSchema.SingleOrDefaultAsync(item => item.Id == request.Id && item.DocId == request.DocId, cancellationToken);
        if (entity is null) return null;
        if (request.ParentId == request.Id || await IsDescendantAsync(db, entity.DocId, request.ParentId, request.Id, cancellationToken)) throw new InvalidOperationException("Нельзя переместить узел внутрь самого себя или его потомка.");
        await EnsureParentAsync(db, entity.DocId, request.ParentId, cancellationToken, request.Id);
        entity.Parent = request.ParentId == 0 ? null : request.ParentId;
        entity.Name = request.Name.Trim(); entity.Type = request.Type; entity.Sign = request.Sign; entity.TypeId = request.TypeId; entity.TypeIdT = request.TypeIdT; entity.Koe = request.Koe; entity.Tag = request.Tag; entity.IsChart = request.IsChart; entity.Kod1C = request.Kod1C;
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(entity);
    }

    public async Task<bool> DeleteAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default)
    {
        // Узел удаляется только без потомков, чтобы не потерять ветку дерева.
        await using var strategyContext = await archivesFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        var deleted = false;
        await strategy.ExecuteAsync(async () =>
        {
            await using var db = await archivesFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var entity = await db.TreeSchema.SingleOrDefaultAsync(item => item.Id == id && item.DocId == documentType, cancellationToken);
            if (entity is null) return;
            var children = await db.TreeSchema.AsNoTracking()
                .Where(item => item.DocId == documentType && item.Parent == id)
                .OrderBy(item => item.Id)
                .Select(item => new { item.Id, item.Name })
                .ToListAsync(cancellationToken);
            if (children.Count > 0)
            {
                var references = string.Join(Environment.NewLine, children.Select(item => $"ID {item.Id}: {item.Name}"));
                throw new InvalidOperationException($"Нельзя удалить узел {id}: на него ссылаются записи через Parent:{Environment.NewLine}{references}");
            }
            db.TreeSchema.Remove(entity);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            deleted = true;
        });
        return deleted;
    }

    private static async Task EnsureParentAsync(ArchivesContext db, DocumentType documentType, int parentId, CancellationToken cancellationToken, int? currentId = null)
    {
        if (parentId == 0) return;
        if (currentId == parentId || !await db.TreeSchema.AnyAsync(item => item.Id == parentId && item.DocId == documentType, cancellationToken)) throw new InvalidOperationException("Родительский узел не найден в том же документе.");
    }

    private static async Task<bool> IsDescendantAsync(ArchivesContext db, DocumentType documentType, int candidateId, int ancestorId, CancellationToken cancellationToken)
    {
        var parents = await db.TreeSchema.AsNoTracking().Where(item => item.DocId == documentType)
            .Select(item => new { item.Id, item.Parent }).ToDictionaryAsync(item => item.Id, item => item.Parent, cancellationToken);
        var visited = new HashSet<int>();
        var currentId = candidateId;
        while (currentId != 0 && visited.Add(currentId) && parents.TryGetValue(currentId, out var parentId))
        {
            if (currentId == ancestorId) return true;
            currentId = parentId ?? 0;
        }
        return false;
    }

    private static void ValidateRequest(DocumentType? documentType, int parentId)
    {
        if (documentType is not null && !Enum.IsDefined(documentType.Value)) throw new ArgumentOutOfRangeException(nameof(documentType));
        if (parentId < 0) throw new ArgumentOutOfRangeException(nameof(parentId));
    }

    private static TreeSchemaDto ToDto(TreeSchema item) => new() { Id = item.Id, Name = item.Name, Type = item.Type, Parent = item.Parent, Sign = item.Sign, TypeId = item.TypeId, TypeIdT = item.TypeIdT, DocId = item.DocId, Koe = item.Koe, Tag = item.Tag, IsChart = item.IsChart, Kod1C = item.Kod1C };
    private static readonly System.Linq.Expressions.Expression<Func<TreeSchema, TreeSchemaDto>> ToDtoExpression = item => new TreeSchemaDto { Id = item.Id, Name = item.Name, Type = item.Type, Parent = item.Parent, Sign = item.Sign, TypeId = item.TypeId, TypeIdT = item.TypeIdT, DocId = item.DocId, Koe = item.Koe, Tag = item.Tag, IsChart = item.IsChart, Kod1C = item.Kod1C };
}
