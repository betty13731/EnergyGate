using EnergyGate.Common.Enums;
using EnergyGate.Common.Options;

namespace EnergyGate.Core.BusinessLogic.Abstractions;
public interface IDbCommandContext
{
    object[]? Parameters { get; }
    DbCommandType CommandType { get; }
}
public class ResponsePointResult
{
    public StatusOptions Options { get; init; } = new();
    public List<IDbCommandContext> Data { get; set; } = new();
}