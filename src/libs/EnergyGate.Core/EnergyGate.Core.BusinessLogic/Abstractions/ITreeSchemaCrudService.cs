using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;

namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>CRUD-операции структуры шаблонов с проверкой родительских связей.</summary>
public interface ITreeSchemaCrudService
{
    Task<IReadOnlyList<TreeSchemaDto>> GetAllAsync(DocumentType? documentType = null, CancellationToken cancellationToken = default);
    Task<TreeSchemaDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<TreeSchemaDto?> GetByDocumentAndIdAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TreeSchemaDto>> GetChildrenAsync(DocumentType documentType, int parentId, CancellationToken cancellationToken = default);
    Task<TreeSchemaDto> CreateAsync(CreateTreeSchemaDto request, CancellationToken cancellationToken = default);
    Task<TreeSchemaDto?> UpdateAsync(UpdateTreeSchemaDto request, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(DocumentType documentType, int id, CancellationToken cancellationToken = default);
}
