using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.ViewModels.Dialogs;

public abstract partial class DialogViewModelBase : ObservableObject, IDialogViewModel
{
    [ObservableProperty] private string title = string.Empty;
    [ObservableProperty] private string okButtonText = "OK";
    [ObservableProperty] private string cancelButtonText = "Отмена";
    [ObservableProperty] private bool showOkButton = true;
    [ObservableProperty] private bool showCancelButton = true;
    [ObservableProperty] private bool canResize = false;
    [ObservableProperty] private double windowWidth = double.NaN;
    [ObservableProperty] private double windowHeight = double.NaN;
    [ObservableProperty] private double minWindowWidth = 0;
    [ObservableProperty] private double minWindowHeight = 0;

    public bool HasStandardButtons => ShowOkButton || ShowCancelButton;
    public virtual bool CanClose => true;

    public event Action<bool?>? CloseRequested;

    public void Close(bool? result = null) => CloseRequested?.Invoke(result);

    [RelayCommand]
    protected virtual void Accept() => Close(true);

    [RelayCommand]
    protected virtual void Cancel() => Close(false);

    IRelayCommand IDialogViewModel.AcceptCommand => AcceptCommand;
    IRelayCommand IDialogViewModel.CancelCommand => CancelCommand;

    partial void OnShowOkButtonChanged(bool value) => OnPropertyChanged(nameof(HasStandardButtons));
    partial void OnShowCancelButtonChanged(bool value) => OnPropertyChanged(nameof(HasStandardButtons));
}
