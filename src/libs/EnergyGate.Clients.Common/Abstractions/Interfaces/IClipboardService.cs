namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IClipboardService
{
    void SetText(string text);
    Task SetTextAsync(string text)
    {
        SetText(text);
        return Task.CompletedTask;
    }
}

