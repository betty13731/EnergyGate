using CommunityToolkit.Mvvm.Input;

namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IDialogViewModel
{
    string Title { get; }
    string OkButtonText { get; }
    string CancelButtonText { get; }
    bool ShowOkButton { get; }
    bool ShowCancelButton { get; }
    bool HasStandardButtons => ShowOkButton || ShowCancelButton;
    bool CanResize { get; }
    bool CanClose { get; }
    double WindowWidth { get; }
    double WindowHeight { get; }
    double MinWindowWidth { get; }
    double MinWindowHeight { get; }
    IRelayCommand AcceptCommand { get; }
    IRelayCommand CancelCommand { get; }
    event Action<bool?>? CloseRequested;
}
