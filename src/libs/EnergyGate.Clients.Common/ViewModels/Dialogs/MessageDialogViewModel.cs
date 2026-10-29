namespace EnergyGate.Clients.Common.ViewModels.Dialogs;

public class MessageDialogViewModel : DialogViewModelBase
{
    public string Message { get; }
    public bool IsWarning { get; }

    public MessageDialogViewModel(string title, string message, bool isWarning = false, bool isConfirmation = false)
    {
        Title = title;
        Message = message;
        IsWarning = isWarning;
        OkButtonText = isConfirmation ? "Да" : "Закрыть";
        CancelButtonText = "Нет";
        ShowOkButton = true;
        ShowCancelButton = isConfirmation;
        WindowWidth = 480;
        MinWindowHeight = 150;
    }
}