using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace Steampower.Wpf.Services;

public class EmailReportService(IConfiguration configuration) : IReportEmailService
{
    public async Task SendAsync(string recipient, string subject, string attachmentPath)
    {
        var host = configuration["Email:Smtp:Host"];
        var portValue = configuration["Email:Smtp:Port"];
        var sender = configuration["Email:Smtp:From"];
        var username = configuration["Email:Smtp:Username"];
        var password = Environment.GetEnvironmentVariable("STEAMPOWER_SMTP_PASSWORD");
        if (string.IsNullOrWhiteSpace(host) || !int.TryParse(portValue, out var port)
            || string.IsNullOrWhiteSpace(sender) || string.IsNullOrWhiteSpace(username)
            || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("SMTP не настроен. Задайте Email__Smtp__Host, Port, From, Username и STEAMPOWER_SMTP_PASSWORD.");
        }

        using var message = new MailMessage(sender, recipient)
        {
            Subject = subject,
            Body = $"Отчёт {subject} приложен к письму."
        };
        message.Attachments.Add(new Attachment(attachmentPath));

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = bool.TryParse(configuration["Email:Smtp:EnableSsl"], out var enableSsl) && enableSsl,
            Credentials = new NetworkCredential(username, password)
        };
        await client.SendMailAsync(message);
    }
}
