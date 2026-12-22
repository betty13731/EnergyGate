using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using System.Data;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

public interface IArchiveDataService
{
    Task<bool?> GetArchiveProtectionAsync(ArchivePeriod choice, DateTime date, CancellationToken cancellationToken);
    Task SetArchiveFrozenAsync(ArchivePeriod choice, DateTime date, bool frozen, CancellationToken cancellationToken);
    Task<bool> ArchiveExistsAsync(ArchivePeriod choice, DateTime date, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ArchiveTreeDataDto>> GetCurrentTreeAsync(bool templatesOnly, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ArchiveTreeDataDto>> GetArchivedTreeAsync(ArchivePeriod choice, DateTime date, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TreeSchemaDto>> GetTreeSchemaAsync(DocumentType? documentType = null, CancellationToken cancellationToken = default);
    Task<TreeSchemaDto?> GetTreeSchemaByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<TreeSchemaDto?> GetTreeSchemaByDocumentAndIdAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TreeSchemaDto>> GetTreeSchemaChildrenAsync(DocumentType documentType, int parentId, CancellationToken cancellationToken = default);
    Task<TResult> ExecuteTreeSchemaTransactionAsync<TResult>(
        Func<ITreeSchemaDataSession, CancellationToken, Task<TResult>> operation,
        IsolationLevel isolationLevel = IsolationLevel.ReadCommitted,
        CancellationToken cancellationToken = default);
    Task SaveArchiveSnapshotAsync(ArchivePeriod choice, DateTime date, IReadOnlyList<ArchiveTreeDataDto> rows, CancellationToken cancellationToken = default);
    Task ReplaceArchiveTreeAsync(ArchivePeriod choice, DateTime date, IReadOnlyList<ArchiveTreeDataDto> rows, CancellationToken cancellationToken = default);
    Task<int> DeleteArchiveSnapshotAsync(ArchivePeriod choice, DateTime date, CancellationToken cancellationToken = default);
}

public interface ITreeSchemaDataSession
{
    Task<TreeSchemaDto?> GetByDocumentAndIdAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TreeSchemaDto>> GetChildrenAsync(DocumentType documentType, int parentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<int, int?>> GetParentMapAsync(DocumentType documentType, CancellationToken cancellationToken = default);
    Task<int> GetNextIdAsync(DocumentType documentType, CancellationToken cancellationToken = default);
    void Add(TreeSchemaDto node);
    Task UpdateAsync(TreeSchemaDto node, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default);
}
