using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Abstractions;
public interface IDbCommandContext
{
    object[]? Parameters { get; }
    DbCommandType CommandType { get; }
}
public class ResponsePointResult
{
    public bool Status { get; set; } = false;
    public string Message { get; set; }= String.Empty;
    public List<IDbCommandContext> Data { get; set; } = new();
    public void SetStatus(bool pStatus, string? pMessage = null)
    {
        Status = pStatus;
        if (pMessage != null) { Message = pMessage; }
    }
}