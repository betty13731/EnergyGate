using Microsoft.Extensions.Hosting;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;
public interface ITimeService : IHostedService
{
    event EventHandler<PollTimeArgs> OnTimeTriggered;
}
public sealed class PollTimeArgs:EventArgs
{
    public DateTime PollTime { get; set; }
}
