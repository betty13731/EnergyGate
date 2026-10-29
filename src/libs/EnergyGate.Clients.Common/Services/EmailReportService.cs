/* Email sending is temporarily disabled.
using System.Runtime.InteropServices;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace EnergyGate.Clients.Common.Services;

public class EmailReportService : IReportEmailService
{
    public Task SendAsync(string recipient, string subject, string attachmentPath)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Отправка через профиль Outlook поддерживается только в Windows.");

        var outlookType = Type.GetTypeFromProgID("Outlook.Application", throwOnError: false)
            ?? throw new InvalidOperationException("Классический Microsoft Outlook не найден. Установите его и настройте профиль Outlook.");

        object? outlookApplication = null;
        object? mailItem = null;
        object? attachments = null;
        object? attachment = null;
        try
        {
            outlookApplication = Activator.CreateInstance(outlookType)
                ?? throw new InvalidOperationException("Не удалось запустить Microsoft Outlook.");
            dynamic outlook = outlookApplication;
            mailItem = outlook.CreateItem(0);
            dynamic mail = mailItem;
            mail.To = recipient;
            mail.Subject = subject;
            mail.Body = $"Отчёт {subject} приложен к письму.";
            attachments = mail.Attachments;
            dynamic attachmentCollection = attachments;
            attachment = attachmentCollection.Add(attachmentPath);
            mail.Send();
        }
        finally
        {
            ReleaseComObject(attachment);
            ReleaseComObject(attachments);
            ReleaseComObject(mailItem);
            ReleaseComObject(outlookApplication);
        }

        return Task.CompletedTask;
    }

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
            Marshal.ReleaseComObject(value);
    }
}
*/
