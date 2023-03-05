namespace EnergyGate.DeviceFactory.Abstractions;

public interface IAccPointDevice
{
    public Task<bool> GetLiveDataAsync(CancellationToken Cancel = default);
    public Task<bool> GetHistoryDataAsync(CancellationToken Cancel = default);
}
