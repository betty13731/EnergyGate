using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

/// <summary>Описывает прибор точки учёта и получение его данных через виртуальный порт.</summary>
public interface IAccPointDevice:IBaseDevice
{
    //event EventHandler PointStatusChanged;
    bool IsUpdated { get; }
    AccPointDto AccPointDto { get; }
    PointsFamily Family { get; }
    Task<IEnumerable<DevicePollingResult>> GetDataFromDevice(IVirtualPortConnect virtualPortConnect,
        DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default);
    void AddCommands(IPCommands? mCommands);  
}

