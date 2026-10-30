using AvaloniaPdfiumViewer;
using DotPdfium;
using DotPdfium.Abstractions;
using System.Diagnostics;

namespace Steampower.Avalonia.Services;

internal class AvaloniaPdfPrintService(string pdfPath, string title) : IPdfPrintService
{
    public Task PrintAsync(IPdfDocument document, PdfPrintOptions options, CancellationToken cancellationToken) =>
        PrintPagesAsync(document, options.FromPage, options.ToPage, cancellationToken);

    internal async Task PrintPagesAsync(
        IPdfDocument document,
        int fromPage,
        int toPage,
        CancellationToken cancellationToken)
    {
        if (fromPage < 1 || toPage < fromPage || toPage > document.PageCount)
            throw new ArgumentOutOfRangeException(nameof(fromPage), "Диапазон страниц PDF выходит за границы документа.");

        if (OperatingSystem.IsWindows())
        {
            using var printDocument = PdfiumServices.DocumentFactory.Open(pdfPath);
            await AvaloniaWindowsPrintService.PrintPdfAsync(title, printDocument, fromPage, toPage, cancellationToken);
            return;
        }

        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            await PrintWithCupsAsync(fromPage, toPage, cancellationToken);
            return;
        }

        throw new PlatformNotSupportedException("Печать PDF на этой платформе не поддерживается.");
    }

    private async Task PrintWithCupsAsync(int fromPage, int toPage, CancellationToken cancellationToken)
    {
        if (!File.Exists(pdfPath))
            throw new FileNotFoundException("Файл PDF для печати не найден.", pdfPath);

        var startInfo = new ProcessStartInfo("lp")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        startInfo.ArgumentList.Add("-P");
        startInfo.ArgumentList.Add(fromPage == toPage ? $"{fromPage}" : $"{fromPage}-{toPage}");
        startInfo.ArgumentList.Add(pdfPath);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить CUPS lp.");
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(cancellationToken);
        var error = await errorTask;

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"lp завершился с кодом {process.ExitCode}: {error.Trim()}");
    }
}