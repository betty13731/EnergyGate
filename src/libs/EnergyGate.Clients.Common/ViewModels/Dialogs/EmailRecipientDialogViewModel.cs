using System.Net.Mail;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EnergyGate.Clients.Common.ViewModels.Dialogs;

public partial class EmailRecipientDialogViewModel : DialogViewModelBase
{
    [ObservableProperty] private string recipientEmail = string.Empty;
    [ObservableProperty] private string validationMessage = string.Empty;

    public EmailRecipientDialogViewModel()
    {
        Title = "Отправка отчёта";
        OkButtonText = "Отправить";
        CancelButtonText = "Отмена";
        CanResize = false;
        WindowWidth = 420;
    }

    protected override void Accept()
    {
        if (!MailAddress.TryCreate(RecipientEmail.Trim(), out var address))
        {
            ValidationMessage = "Введите корректный email-адрес.";
            return;
        }

        RecipientEmail = address.Address;
        Close(true);
    }

    partial void OnRecipientEmailChanged(string value) => ValidationMessage = string.Empty;
}
