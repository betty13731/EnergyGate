using EnergyGate.Common.Contracts.Http;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace EnergyGate.WebApi;

internal static class TreeSchemaEndpoints
{
    internal static void MapTreeSchema(this IEndpointRouteBuilder api)
    {
        var tree = api.MapGroup("/steampower/tree-schema").AddEndpointFilter(async (context, next) =>
        {
            try
            {
                return await next(context);
            }
            catch (TreeSchemaConflictException exception)
            {
                return Results.Conflict(new ApiErrorResponse("tree_schema_conflict", exception.Message, context.HttpContext.TraceIdentifier));
            }
        });

        tree.MapGet("/", ListAsync);
        tree.MapGet("/{id:int}", GetAsync);
        tree.MapPost("/", CreateAsync);
        tree.MapPut("/{id:int}", UpdateAsync);
        tree.MapDelete("/{id:int}", DeleteAsync);
    }

    private static async Task<IResult> ListAsync(DocumentType? documentType, int? parentId,
        ITreeSchemaCrudService service, HttpContext context, CancellationToken ct)
    {
        if (documentType.HasValue && !ValidDocument(documentType.Value))
            return Invalid(context, "Неизвестный документ.");
        if (parentId is null)
            return Results.Ok(await service.GetAllAsync(documentType, ct));
        if (documentType is null || parentId < 0)
            return Invalid(context, "Для чтения дочерних узлов укажите документ и неотрицательный ID родителя.");
        return Results.Ok(await service.GetChildrenAsync(documentType.Value, parentId.Value, ct));
    }

    private static async Task<IResult> GetAsync(int id, DocumentType? documentType,
        ITreeSchemaCrudService service, HttpContext context, CancellationToken ct)
    {
        if (id <= 0 || documentType.HasValue && !ValidDocument(documentType.Value))
            return Invalid(context, "Проверьте документ и ID узла.");
        var node = documentType.HasValue
            ? await service.GetByDocumentAndIdAsync(documentType.Value, id, ct)
            : await service.GetByIdAsync(id, ct);
        return node is null ? Missing(context) : Results.Ok(node);
    }

    private static async Task<IResult> CreateAsync(CreateTreeSchemaDto request,
        ITreeSchemaCrudService service, HttpContext context, CancellationToken ct)
    {
        if (request.SourceNodeId is <= 0)
            return Invalid(context, "ID исходного узла должен быть положительным.");
        if (Validate(context, request.DocId, request.ParentId, request.Name, request.Type, request.Koe) is { } error)
            return error;
        var node = await service.CreateAsync(request, ct);
        return Results.Created($"/api/steampower/tree-schema/{node.Id}", node);
    }

    private static async Task<IResult> UpdateAsync(int id, UpdateTreeSchemaDto request,
        ITreeSchemaCrudService service, HttpContext context, CancellationToken ct)
    {
        if (id <= 0 || id != request.Id)
            return Invalid(context, "ID узла в адресе и теле запроса должны совпадать и быть положительными.");
        if (Validate(context, request.DocId, request.ParentId, request.Name, request.Type, request.Koe) is { } error)
            return error;
        var node = await service.UpdateAsync(request, ct);
        return node is null ? Missing(context) : Results.Ok(node);
    }

    private static async Task<IResult> DeleteAsync(int id, DocumentType documentType,
        ITreeSchemaCrudService service, HttpContext context, CancellationToken ct)
    {
        if (id <= 0 || !ValidDocument(documentType))
            return Invalid(context, "Проверьте документ и ID узла.");
        return await service.DeleteAsync(documentType, id, ct) ? Results.NoContent() : Missing(context);
    }

    private static IResult? Validate(HttpContext context, DocumentType document, int parentId, string name, ObjectType type, double? koe)
    {
        if (!ValidDocument(document) || parentId < 0)
            return Invalid(context, "Проверьте документ и ID родителя.");
        if (string.IsNullOrWhiteSpace(name) || !Enum.IsDefined(type))
            return Invalid(context, "Укажите название и тип узла.");
        if (koe.HasValue && !double.IsFinite(koe.Value))
            return Invalid(context, "Коэффициент должен быть конечным числом.");
        return null;
    }

    private static bool ValidDocument(DocumentType document) => document != DocumentType.None && Enum.IsDefined(document);

    private static IResult Invalid(HttpContext context, string message) =>
        Results.BadRequest(new ApiErrorResponse("invalid_tree_schema", message, context.TraceIdentifier));

    private static IResult Missing(HttpContext context) =>
        Results.NotFound(new ApiErrorResponse("tree_schema_not_found", "Узел структуры не найден.", context.TraceIdentifier));
}
