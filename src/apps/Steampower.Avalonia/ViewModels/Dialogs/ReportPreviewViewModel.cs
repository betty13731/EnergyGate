using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Models;

namespace Steampower.Avalonia.ViewModels.Dialogs;

public sealed class ReportPreviewViewModel : ObservableObject
{
    private string status = string.Empty;

    public string Title { get; }
    public IReadOnlyList<(string Header, double Width)> Columns { get; }
    public IReadOnlyList<ReportPreviewItem> Rows { get; }
    public IReadOnlyList<ReportPreviewPage> Pages { get; }
    public IAsyncRelayCommand SavePdfCommand { get; }
    public IAsyncRelayCommand PrintCommand { get; }

    public string Status
    {
        get => status;
        set => SetProperty(ref status, value);
    }

    public ReportPreviewViewModel(
        string title,
        IReadOnlyList<(string Header, double Width)> columns,
        IReadOnlyList<ReportPreviewItem> rows,
        Func<ReportPreviewViewModel, Task> savePdf,
        Func<ReportPreviewViewModel, Task> print)
    {
        Title = title;
        Columns = columns;
        Rows = rows;
        SavePdfCommand = new AsyncRelayCommand(() => savePdf(this));
        PrintCommand = new AsyncRelayCommand(() => print(this));

        var pageRows = rows.Chunk(24).ToArray();
        if (pageRows.Length == 0) pageRows = [[]];
        Pages = pageRows.Select((page, index) =>
            new ReportPreviewPage($"Страница {index + 1} из {pageRows.Length}", page)).ToArray();
    }
}

public sealed record ReportPreviewPage(string Header, IReadOnlyList<ReportPreviewItem> Rows);

public sealed class ReportPreviewItem
{
    public IReadOnlyList<string> Values { get; }
    public IReadOnlyList<ReportPreviewCell> Cells { get; }
    private readonly ReportPreviewRow? icon;

    public ReportPreviewItem(IReadOnlyList<string> values, ReportPreviewRow? icon = null)
    {
        Values = values;
        this.icon = icon;
        Cells = values.Select((value, index) =>
        {
            var cellIcon = icon is { } previewIcon && previewIcon.IconColumnIndex == index ? previewIcon : null;
            return new ReportPreviewCell(
                value,
                cellIcon is not null,
                cellIcon?.IconSign ?? string.Empty,
                cellIcon?.IsExpanded == true,
                cellIcon is null ? default : new Thickness(Math.Max(0, cellIcon.TreeLevel) * 18, 0, 0, 0));
        }).ToArray();
    }

    public string[] ToPdfValues()
    {
        return icon?.ToPdfValues() ?? Values.ToArray();
    }
}

public sealed record ReportPreviewCell(string Value, bool HasIcon, string IconSign, bool IsExpanded, Thickness Indent);
