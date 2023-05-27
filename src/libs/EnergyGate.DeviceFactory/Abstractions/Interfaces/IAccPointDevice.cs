using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Common.Enums;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

public interface IAccPointDevice:IBaseDevice
{
    event EventHandler PointStatusChanged;
    AccPointDto AccPointDto { get; }
    PointsFamily Family { get; }
    Task<IEnumerable<IDbCommandContext>> GetDataFromDevice(IVirtualPortConnect virtualPortConnect,
        DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default);
    // Task<IEnumerable<PointDbCommandContext>> GetHistoryData(DateTime? date = null, CancellationToken token = default);
    void AddCommands(IPCommands? mCommands);
}

