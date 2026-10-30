using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaPdfiumViewer;
using DotPdfium.Abstractions;
using EnergyGate.Clients.Common.Models;
using Steampower.Avalonia.ViewModels.Dialogs;

namespace Steampower.Avalonia.Views.Dialogs;

public partial class ReportPreviewControl : UserControl
{
    private readonly PdfViewer pdfDocumentViewer;

    public ReportPreviewControl()
    {
        InitializeComponent();
        pdfDocumentViewer = this.FindControl<PdfViewer>("PdfDocumentViewer")
            ?? throw new InvalidOperationException("Не удалось создать PDF-предпросмотр.");
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += async (_, _) => await LoadPdfAsync();
        DetachedFromVisualTree += (_, _) => pdfDocumentViewer.Dispose();
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (DataContext is not ReportPreviewViewModel viewModel || !viewModel.ShowTabularPreview) return;

        var pageTabs = this.FindControl<TabControl>("PageTabs")
            ?? throw new InvalidOperationException("Не удалось создать предпросмотр таблиц.");
        pageTabs.Items.Clear();
        foreach (var page in viewModel.Pages)
        {
            pageTabs.Items.Add(new TabItem
            {
                Header = page.Header,
                Content = CreateGrid(page.Columns, page.Rows)
            });
        }
    }

    private async Task LoadPdfAsync()
    {
        if (DataContext is not ReportPreviewViewModel viewModel || !viewModel.ShowPdfViewer) return;

        pdfDocumentViewer.PrintService = viewModel.PdfPrintService;
        try
        {
            await pdfDocumentViewer.LoadAsync(viewModel.PdfPath);
            pdfDocumentViewer.FitWidth();
            viewModel.SetPdfDocument(pdfDocumentViewer.Document as IPdfDocument);
        }
        catch (Exception exception)
        {
            viewModel.SetPdfLoadError(exception);
        }
    }

    private static DataGrid CreateGrid(
        IReadOnlyList<ReportColumnDefinition> columns,
        IReadOnlyList<ReportPreviewItem> rows)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal
        };

        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            var columnIndex = index;
            var alignment = ReportColumnAlignment.GetAlignment(column);
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = column.Header,
                CellTemplate = new FuncDataTemplate<ReportPreviewItem>((row, _) =>
                    row is null ? null : new TextBlock
                    {
                        Text = row.Values[columnIndex],
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        TextAlignment = alignment switch
                        {
                            ReportCellAlignment.Center => TextAlignment.Center,
                            ReportCellAlignment.Right => TextAlignment.Right,
                            _ => TextAlignment.Left
                        },
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = alignment == ReportCellAlignment.Left ? new Thickness(0) : new Thickness(6, 0)
                    }),
                Width = new DataGridLength(Math.Max(55, column.Width), DataGridLengthUnitType.Pixel)
            });
        }

        grid.ItemsSource = rows;
        return grid;
    }

}
