namespace EnergyGate.Clients.Common.Models;

public sealed record ReportPreviewRow(
    IReadOnlyList<string> Values,
    string IconSign,
    bool IsExpanded,
    int TreeLevel = 0,
    int IconColumnIndex = 0);
