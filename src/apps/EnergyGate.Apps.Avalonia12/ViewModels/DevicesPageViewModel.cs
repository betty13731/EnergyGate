using EnergyGate.Clients.Common.ViewModels;
using Avalonia.Threading;

namespace EnergyGate.Apps.Avalonia12.Client.ViewModels;

public class DevicesPageViewModel : IPageViewModel
{
    public DevicesPageViewModel() { }

    public AMRViewModel AMRContext { get; } = new(action => Dispatcher.UIThread.Post(action));
  
    public string Title => "Опрос электросчетчиков";
}
