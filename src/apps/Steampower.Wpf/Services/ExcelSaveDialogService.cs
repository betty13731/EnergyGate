using Microsoft.Win32;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace Steampower.Wpf.Services;

public class ExcelSaveDialogService : IReportFileDialogService
{
    public Task<string?> SelectFileAsync(string fileName) => Task.FromResult(SelectFile(fileName));

    private static string? SelectFile(string fileName)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "Excel workbook (*.xlsx)|*.xlsx",
            FileName = $"{fileName}.xlsx",
            AddExtension = true
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
