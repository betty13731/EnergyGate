using Microsoft.Extensions.Hosting;

namespace EnergyGate.Core.BusinessLogic.Abstractions;
public interface ITimeService : IHostedService
{
    event EventHandler<PollTimeArgs> OnTimeTriggered;
}
public sealed class PollTimeArgs:EventArgs
{
    public DateTime PollTime { get; set; }
}
