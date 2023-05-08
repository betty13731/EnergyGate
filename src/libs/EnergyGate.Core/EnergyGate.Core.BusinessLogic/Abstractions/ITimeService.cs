using Microsoft.Extensions.Hosting;

namespace EnergyGate.Core.BusinessLogic.Abstractions;
public interface ITimeService : IHostedService
{
    event Action<DateTime> OnTimeTriggered;
}
