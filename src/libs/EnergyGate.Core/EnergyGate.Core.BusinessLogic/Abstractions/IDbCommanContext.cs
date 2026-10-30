using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
namespace EnergyGate.Core.BusinessLogic.Abstractions;
/// <summary>Описывает команду записи показаний в базу данных.</summary>
public interface IDbCommandContext
{
    object[]? Parameters { get; }
    DbCommandType CommandType { get; }
}
/// <summary>Содержит статус выполнения и команды пакетной записи.</summary>
public class ResponseUnitResult
{
    public ObjectStatus ResponseStatus { get; set; } = new() {ObjStatus = Status.Failed}; 
    public List<IDbCommandContext> Data { get; set; } = new();
   
   
    public ResponseUnitResult() { }
    public ResponseUnitResult(Status? pStatus, string? pMessage)
    {
        ResponseStatus.Change(pStatus, pMessage);
    }
    public ResponseUnitResult(bool expr, string? pMessage)
    {
        ResponseStatus.Change(expr ? Status.Success :Status.Failed, pMessage);
    }
    
    public Status GetStatus() => ResponseStatus.ObjStatus;
}