using System.Windows;
using EnergyGate.Clients.Common.Abstractions.Interfaces;

namespace Steampower.Wpf.Services;

public class WpfClipboardService : IClipboardService
{
    public void SetText(string text) => Clipboard.SetText(text);
}

