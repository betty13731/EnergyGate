using EnergyGate.EntityFramework;
using EnergyGate.Common.Options;
namespace EnergyGate.DeviceFactory.Abstractions;

public interface IAccPointDevice
{
    PointsFamily Family { get; }
    Task<IEnumerable<PointDbCommandContext>> GetLiveData(DateTime? date = null,CancellationToken token= default);
    Task<IEnumerable<PointDbCommandContext>> GetHistoryData(CancellationToken token = default);
    void AddCommands(IPCommands? mCommands);
}
public class ResponsePointResult
{
    public StatusOptions Options { get; init; } = new();
    public List<PointDbCommandContext>? Data { get; set; }=new();
}
