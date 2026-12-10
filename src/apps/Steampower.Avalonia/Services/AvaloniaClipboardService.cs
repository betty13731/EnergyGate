using Avalonia.Controls;
using Avalonia.Input.Platform;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using Steampower.Avalonia;

namespace Steampower.Avalonia.Services;

public class AvaloniaClipboardService : IClipboardService
{
    public void SetText(string text) => throw new NotSupportedException("Используйте асинхронный буфер обмена.");

    public async Task SetTextAsync(string text)
    {
        var clipboard = TopLevel.GetTopLevel(App.MainWindow)?.Clipboard
            ?? throw new InvalidOperationException("Буфер обмена недоступен для главного окна.");
        await clipboard.SetTextAsync(text);
    }
}
