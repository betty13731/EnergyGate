using EnergyGate.Clients.Common.ViewModels;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Apps.Avalonia12.Client.ViewModels;

public class DevicesPageViewModel : IPageViewModel
{
    public DevicesPageViewModel(ILogger<AMRViewModel> logger)
    {
        AMRContext = new(action => Dispatcher.UIThread.Post(action), logger);
    }

    public AMRViewModel AMRContext { get; }
  
    public string Title => "Опрос электросчетчиков";
}
