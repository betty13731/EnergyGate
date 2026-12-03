namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

/// <summary>Запрашивает у пользователя путь сохранения отчета.</summary>
public interface IReportFileDialogService
{
    Task<string?> SelectFileAsync(string fileName);
}
