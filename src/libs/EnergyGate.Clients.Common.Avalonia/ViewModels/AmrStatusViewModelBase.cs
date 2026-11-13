using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Abstractions;

namespace EnergyGate.Clients.Common.Avalonia.ViewModels;

public abstract class AmrStatusViewModelBase : ObservableObject
{
    private string pollModeText = "Режим: None";

    public ObjectStatus StatusAMR { get; } = new();

    public string ServiceStatusText => StatusAMR.ToString();

    public string PollModeText
    {
        get => pollModeText;
        private set => SetProperty(ref pollModeText, value);
    }

    protected void UpdateServiceStatus(ServiceStatusItem item)
    {
        StatusAMR.Change(item.ServiceStatus, item.Message);
        OnPropertyChanged(nameof(StatusAMR));
        OnPropertyChanged(nameof(ServiceStatusText));
        PollModeText = $"Режим: {item.PollType}";
    }
}