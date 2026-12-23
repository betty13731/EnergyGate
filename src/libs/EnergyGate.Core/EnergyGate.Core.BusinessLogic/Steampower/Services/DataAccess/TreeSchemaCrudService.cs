using System.Data;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Services;

public class TreeSchemaConflictException(string message) : InvalidOperationException(message);

/// <summary>Изменяет tree_schema, сохраняя целостность дерева и уникальность ID документа.</summary>
public class TreeSchemaCrudService(IArchiveDataService archiveDataService) : ITreeSchemaCrudService
{
    public Task<IReadOnlyList<TreeSchemaDto>> GetAllAsync(DocumentType? documentType = null, CancellationToken cancellationToken = default) =>
        archiveDataService.GetTreeSchemaAsync(documentType, cancellationToken);

    public Task<TreeSchemaDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        archiveDataService.GetTreeSchemaByIdAsync(id, cancellationToken);

    public Task<TreeSchemaDto?> GetByDocumentAndIdAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default) =>
        archiveDataService.GetTreeSchemaByDocumentAndIdAsync(documentType, id, cancellationToken);

    public Task<IReadOnlyList<TreeSchemaDto>> GetChildrenAsync(DocumentType documentType, int parentId, CancellationToken cancellationToken = default) =>
        archiveDataService.GetTreeSchemaChildrenAsync(documentType, parentId, cancellationToken);

    public Task<TreeSchemaDto> CreateAsync(CreateTreeSchemaDto request, CancellationToken cancellationToken = default)
    {
        // Serializable и execution strategy защищают инкремент ID от параллельных добавлений.
        ValidateRequest(request.DocId, request.ParentId);
        return archiveDataService.ExecuteTreeSchemaTransactionAsync(async (session, token) =>
        {
            await EnsureUnifiedRootAsync(session, request.DocId, request.ParentId, request.Type, token);
            await EnsureParentAsync(session, request.DocId, request.ParentId, token);
            var source = request.SourceNodeId is int sourceId
                ? await session.GetByDocumentAndIdAsync(request.DocId, sourceId, token)
                : null;
            if (request.SourceNodeId.HasValue && source is null) throw new TreeSchemaConflictException("Исходный узел не найден в указанном документе.");
            var entity = new TreeSchemaDto
            {
                Id = await session.GetNextIdAsync(request.DocId, token),
                DocId = request.DocId,
                Parent = request.ParentId == 0 ? null : request.ParentId,
                Name = request.Name.Trim(),
                Type = request.Type,
                Sign = request.Sign,
                TypeId = request.TypeId ?? source?.TypeId,
                TypeIdT = request.TypeIdT ?? source?.TypeIdT,
                Koe = request.Koe ?? source?.Koe,
                Tag = request.Tag ?? source?.Tag,
                IsChart = request.IsChart || source?.IsChart == true,
                Kod1C = request.Kod1C ?? source?.Kod1C
            };
            session.Add(entity);
            return entity;
        }, IsolationLevel.Serializable, cancellationToken);
    }

    public Task<TreeSchemaDto?> UpdateAsync(UpdateTreeSchemaDto request, CancellationToken cancellationToken = default)
    {
        if (request.ParentId < 0) throw new ArgumentOutOfRangeException(nameof(request.ParentId));
        return archiveDataService.ExecuteTreeSchemaTransactionAsync<TreeSchemaDto?>(async (session, token) =>
        {
            var entity = await session.GetByDocumentAndIdAsync(request.DocId, request.Id, token);
            if (entity is null) return null;
            if (request.ParentId == request.Id || await IsDescendantAsync(session, entity.DocId, request.ParentId, request.Id, token))
                throw new TreeSchemaConflictException("Нельзя переместить узел внутрь самого себя или его потомка.");
            await EnsureUnifiedRootAsync(session, request.DocId, request.ParentId, request.Type, token, request.Id);
            await EnsureParentAsync(session, entity.DocId, request.ParentId, token, request.Id);
            entity.Parent = request.ParentId == 0 ? null : request.ParentId;
            entity.Name = request.Name.Trim();
            entity.Type = request.Type;
            entity.Sign = request.Sign;
            entity.TypeId = request.TypeId;
            entity.TypeIdT = request.TypeIdT;
            entity.Koe = request.Koe;
            entity.Tag = request.Tag;
            entity.IsChart = request.IsChart;
            entity.Kod1C = request.Kod1C;
            await session.UpdateAsync(entity, token);
            return entity;
        }, request.DocId == DocumentType.BalanceTotal ? IsolationLevel.Serializable : IsolationLevel.ReadCommitted,
            cancellationToken);
    }

    public Task<bool> DeleteAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default)
    {
        // Узел удаляется только без потомков, чтобы не потерять ветку дерева.
        return archiveDataService.ExecuteTreeSchemaTransactionAsync(async (session, token) =>
        {
            var entity = await session.GetByDocumentAndIdAsync(documentType, id, token);
            if (entity is null) return false;
            if (documentType == DocumentType.BalanceTotal && entity.Parent is null)
                throw new TreeSchemaConflictException("Нельзя удалить корень единого шаблона.");
            var children = await session.GetChildrenAsync(documentType, id, token);
            if (children.Count > 0)
            {
                var references = string.Join(Environment.NewLine, children.Select(item => $"ID {item.Id}: {item.Name}"));
                throw new TreeSchemaConflictException($"Нельзя удалить узел {id}: на него ссылаются записи через Parent:{Environment.NewLine}{references}");
            }
            return await session.DeleteAsync(documentType, id, token);
        }, IsolationLevel.Serializable, cancellationToken);
    }

    private static async Task EnsureUnifiedRootAsync(
        ITreeSchemaDataSession session,
        DocumentType documentType,
        int parentId,
        ObjectType type,
        CancellationToken cancellationToken,
        int? currentId = null)
    {
        if (documentType != DocumentType.BalanceTotal) return;

        var parents = await session.GetParentMapAsync(documentType, cancellationToken);
        var roots = parents.Where(item => item.Value is null).Select(item => item.Key).ToArray();
        var currentIsRoot = currentId.HasValue && parents.TryGetValue(currentId.Value, out var currentParent) && currentParent is null;
        if (roots.Length > 1)
            throw new TreeSchemaConflictException("В едином шаблоне уже есть несколько корневых узлов.");
        if (roots.Length == 0 && parentId != 0)
            throw new TreeSchemaConflictException("Сначала создайте корень единого шаблона.");
        if (roots.Length == 1 && roots[0] != currentId)
        {
            var root = await session.GetByDocumentAndIdAsync(documentType, roots[0], cancellationToken);
            if (root?.Type != ObjectType.Object)
                throw new TreeSchemaConflictException("Корнем единого шаблона может быть только объект.");
        }
        if (currentIsRoot && parentId != 0)
            throw new TreeSchemaConflictException("Корень единого шаблона нельзя перемещать.");
        if (parentId != 0) return;
        if (type != ObjectType.Object)
            throw new TreeSchemaConflictException("Корнем единого шаблона может быть только объект.");
        if (roots.Any(rootId => rootId != currentId))
            throw new TreeSchemaConflictException("В едином шаблоне уже есть корневой объект.");
    }

    private static async Task EnsureParentAsync(
        ITreeSchemaDataSession session,
        DocumentType documentType,
        int parentId,
        CancellationToken cancellationToken,
        int? currentId = null)
    {
        if (parentId == 0) return;
        if (currentId == parentId || await session.GetByDocumentAndIdAsync(documentType, parentId, cancellationToken) is null)
            throw new TreeSchemaConflictException("Родительский узел не найден в том же документе.");
    }

    private static async Task<bool> IsDescendantAsync(
        ITreeSchemaDataSession session,
        DocumentType documentType,
        int candidateId,
        int ancestorId,
        CancellationToken cancellationToken)
    {
        var parents = await session.GetParentMapAsync(documentType, cancellationToken);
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
}
