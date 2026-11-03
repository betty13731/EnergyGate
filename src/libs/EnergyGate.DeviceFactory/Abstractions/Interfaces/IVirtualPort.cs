using EnergyGate.Common.Enums;
namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

/// <summary>Описывает виртуальный порт, соединение и подключённые приборы.</summary>
public interface IVirtualPort : IBaseDevice
{
    PortsFamily Family { get; }
    string? CoordinatesJson { get; }
    Intervals ReqInterval { get; }
    IVirtualPortConnect Connect { get; }
    Task<Status> Poll(DateTime? energyDate, IEnumerable<(int, DateTime)>? powerDates, CancellationToken Cancel = default);
    IEnumerable<IAccPointDevice>? AccPoints { get; }
    void AddPoints(IEnumerable<IAccPointDevice>? range);
}