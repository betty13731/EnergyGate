using System.Text.Json;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;

namespace EnergyGate.Clients.Common.Services;

public sealed class ReportLayoutProvider : IReportLayoutProvider
{
    private const string ResourceName = "EnergyGate.Clients.Common.Assets.ReportLayouts.json";
    private readonly IReadOnlyDictionary<string, ReportLayout> layouts;

    public ReportLayoutProvider()
    {
        using var stream = typeof(ReportLayoutProvider).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Встроенный файл конфигурации {ResourceName} не найден.");
        var reportLayouts = JsonSerializer.Deserialize<ReportLayout[]>(stream, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new InvalidDataException("Конфигурация структур отчётов пуста или содержит некорректный JSON.");

        foreach (var layout in reportLayouts)
        {
            if (string.IsNullOrWhiteSpace(layout.Id) || string.IsNullOrWhiteSpace(layout.Title) || layout.Sheets.Count == 0)
                throw new InvalidDataException("Каждая структура отчёта должна иметь ID, заголовок и листы.");

            foreach (var sheet in layout.Sheets)
            {
                if (string.IsNullOrWhiteSpace(sheet.Name) || sheet.Columns.Count == 0
                    || sheet.Columns.Any(column => string.IsNullOrWhiteSpace(column.Header) || column.Width <= 0))
                    throw new InvalidDataException($"Некорректная структура листа в отчёте {layout.Id}.");
            }
        }

        layouts = reportLayouts.ToDictionary(layout => layout.Id, StringComparer.Ordinal);
    }

    public ReportLayout Get(string layoutId) => layouts.TryGetValue(layoutId, out var layout)
        ? layout
        : throw new KeyNotFoundException($"Структура отчёта '{layoutId}' не найдена в JSON-конфигурации.");
}