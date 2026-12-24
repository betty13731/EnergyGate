using System.Globalization;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Common.Enums;

namespace Steampower.Avalonia.Services;

/// <summary>Сохраняет шаблоны Avalonia одной колонкой в том же виде, что и дерево на экране.</summary>
public class AvaloniaReportExportWorkflow : IReportExportWorkflow, IReportLayoutProvider
{
    private readonly IReportLayoutProvider sourceLayoutProvider;
    private readonly ReportExportWorkflow workflow;

    public AvaloniaReportExportWorkflow(
        IReportLayoutProvider sourceLayoutProvider,
        IEnumerable<IReportExporter> exporters,
        IReportExportDialogService dialogs)
    {
        this.sourceLayoutProvider = sourceLayoutProvider;
        workflow = new ReportExportWorkflow(this, exporters, dialogs);
    }

    public ReportLayout Get(string layoutId)
    {
        var layout = sourceLayoutProvider.Get(layoutId);
        if (!IsTemplateLayout(layoutId)) return layout;

        return layout with
        {
            Sheets = layout.Sheets
                .Select(sheet => sheet with
                {
                    Columns = [new ReportColumnDefinition("Содержание", 1000)]
                })
                .ToArray()
        };
    }

    public Task<string?> SaveAndPreviewAsync(ReportDocument document)
    {
        if (document.LayoutId == "unified-calculation")
            return workflow.SaveAndPreviewAsync(document with
            {
                Sheets = document.Sheets.Select(sheet => sheet with
                {
                    PreviewRows = sheet.PreviewRows?.Select(row => row with
                    {
                        CompactTree = true,
                        MatchCalculationColors = true
                    }).ToArray()
                }).ToArray()
            });

        if (!IsTemplateLayout(document.LayoutId))
            return workflow.SaveAndPreviewAsync(document);

        var sourceLayout = sourceLayoutProvider.Get(document.LayoutId);
        ReportDocumentValidator.Validate(sourceLayout, document);
        var contentDocument = CreateContentDocument(document, sourceLayout);
        ReportDocumentValidator.Validate(Get(document.LayoutId), contentDocument);
        return workflow.SaveAndPreviewAsync(contentDocument);
    }

    private static ReportDocument CreateContentDocument(ReportDocument document, ReportLayout layout)
    {
        var sheets = document.Sheets.Select((sheet, sheetIndex) =>
        {
            var definition = layout.Sheets[sheetIndex];
            var rows = new List<IReadOnlyList<object?>>(sheet.Rows.Count);
            var previewRows = sheet.PreviewRows is null
                ? null
                : new List<ReportPreviewRow>(sheet.PreviewRows.Count);

            for (var rowIndex = 0; rowIndex < sheet.Rows.Count; rowIndex++)
            {
                var (content, nameLength) = CreateTemplateText(sheet.PreviewRows?[rowIndex].Values ?? sheet.Rows[rowIndex], definition.Columns);
                rows.Add([content]);

                if (previewRows is not null)
                {
                    var preview = sheet.PreviewRows![rowIndex];
                    previewRows.Add(preview with
                    {
                        Values = [content],
                        IconColumnIndex = 0,
                        CompactTree = true,
                        TemplateNameLength = nameLength
                    });
                }
            }

            return new ReportSheetData(rows, previewRows);
        }).ToArray();

        return new ReportDocument(document.LayoutId, sheets);
    }

    private static (string Content, int NameLength) CreateTemplateText(
        IReadOnlyList<object?> row,
        IReadOnlyList<ReportColumnDefinition> columns)
    {
        var name = GetValue(row, columns, "Содержание");
        var typeLabel = GetValue(row, columns, "Тип");
        var typeName = Enum.GetValues<ObjectType>()
            .Where(type => string.Equals(type.GetDescription(), typeLabel, StringComparison.CurrentCulture))
            .Select(type => type.ToString())
            .FirstOrDefault() ?? typeLabel;
        var id = GetValue(row, columns, "ID");
        var parentId = GetValue(row, columns, "Родитель");

        return ($"{name}    Type: {typeName} | Node: {id} | Parent: {parentId}", name.Length);
    }

    private static string GetValue(
        IReadOnlyList<object?> row,
        IReadOnlyList<ReportColumnDefinition> columns,
        string header)
    {
        var index = -1;
        for (var columnIndex = 0; columnIndex < columns.Count; columnIndex++)
        {
            if (string.Equals(columns[columnIndex].Header, header, StringComparison.Ordinal))
            {
                index = columnIndex;
                break;
            }
        }

        if (index < 0 || index >= row.Count)
            throw new InvalidDataException($"В шаблоне отсутствует колонка «{header}».");

        return Convert.ToString(row[index], CultureInfo.CurrentCulture) ?? string.Empty;
    }

    private static bool IsTemplateLayout(string layoutId) =>
        layoutId is "unified-template" or "balance-template" or "spp-template";
}
