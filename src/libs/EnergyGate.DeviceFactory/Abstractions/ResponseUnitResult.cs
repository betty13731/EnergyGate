using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Abstractions;

/// <summary>Содержит статус выполнения команды прибора и сформированные результаты опроса.</summary>
public class ResponseUnitResult
{
    public ObjectStatus ResponseStatus { get; set; } = new() { ObjStatus = Status.Failed };
    public List<DevicePollingResult> Results { get; set; } = new();

    public ResponseUnitResult() { }

    public ResponseUnitResult(Status? status, string? message)
    {
        ResponseStatus.Change(status, message);
    }

    public ResponseUnitResult(bool succeeded, string? message)
    {
        ResponseStatus.Change(succeeded ? Status.Success : Status.Failed, message);
    }

    public Status GetStatus() => ResponseStatus.ObjStatus;
}