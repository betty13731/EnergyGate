using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using EnergyGate.Clients.Common.Models;
using Steampower.Wpf.Converters;

namespace Steampower.Wpf.Services;

public static class TreeReportPrintService
{
    public static void ShowPreview(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows, Action<string> showWarning)
    {
        var document = CreateDocument(title, columns, rows);
        ShowDocumentPreview(title, document, showWarning);
    }

    public static void ShowPreviewWithIcons(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows, Action<string> showWarning)
    {
        var document = CreateDocument(title, columns, rows);
        ShowDocumentPreview(title, document, showWarning);
    }

    private static void ShowDocumentPreview(string title, FlowDocument document, Action<string> showWarning)
    {
        var reader = new FlowDocumentReader
        {
            Document = document,
            IsFindEnabled = true,
            ViewingMode = FlowDocumentReaderViewingMode.Page,
            IsPageViewEnabled = true,
            IsTwoPageViewEnabled = true,
            IsScrollViewEnabled = true
        };

        ShowWindow(title, reader, () =>
        {
            var dialog = new PrintDialog();
            SetA4Landscape(dialog);
            if (dialog.ShowDialog() == true)
            {
                SetA4Landscape(dialog);

                // Синхронизируем размер документа с фактической печатной областью принтера
                if (dialog.PrintableAreaWidth > 0 && dialog.PrintableAreaHeight > 0)
                {
                    document.PageWidth = dialog.PrintableAreaWidth;
                    document.PageHeight = dialog.PrintableAreaHeight;
                }

                var basePaginator = ((IDocumentPaginatorSource)document).DocumentPaginator;
                if (dialog.PrintableAreaWidth > 0 && dialog.PrintableAreaHeight > 0)
                {
                    basePaginator.PageSize = new Size(dialog.PrintableAreaWidth, dialog.PrintableAreaHeight);
                }

                var paginator = new ReportDocumentPaginator(basePaginator, title);
                dialog.PrintDocument(paginator, title);
            }
        }, showWarning);
    }

    private static void SetA4Landscape(PrintDialog dialog)
    {
        var ticket = dialog.PrintTicket ?? new PrintTicket();
        ticket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4);
        ticket.PageOrientation = PageOrientation.Landscape;
        dialog.PrintTicket = ticket;
    }

    private static void ShowWindow(string title, UIElement content, Action print, Action<string> showWarning)
    {
        var printButton = CreatePrintButton(print, showWarning);
        var layout = new DockPanel();
        DockPanel.SetDock(printButton, Dock.Top);
        layout.Children.Add(printButton);
        layout.Children.Add(content);
        new Window
        {
            Title = $"Предпросмотр: {title}",
            Width = 1100,
            Height = 750,
            Owner = Application.Current.MainWindow,
            Content = layout
        }.ShowDialog();
    }

    private static Button CreatePrintButton(Action print, Action<string> showWarning)
    {
        var button = new Button
        {
            Style = Application.Current.FindResource("IconButtonStyle") as Style,
            ToolTip = "Печать",
            Content = new Viewbox
            {
                Child = new Path
                {
                    Data = Application.Current.TryFindResource("PrintIcon") as Geometry
                        ?? Geometry.Parse("M4,7 L4,2 L16,2 L16,7 M4,14 L4,19 L16,19 L16,14 M2,7 L18,7 L18,14 L2,14 Z M6,10 L14,10"),
                    Stroke = Brushes.Gray,
                    StrokeThickness = 1.4
                }
            }
        };
        button.Click += (_, _) =>
        {
            try
            {
                print();
            }
            catch (Exception exception)
            {
                showWarning($"Ошибка печати: {exception.Message}");
            }
        };
        return button;
    }

    private static FlowDocument CreateDocument(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows)
        => CreateDocumentCore(title, columns, rows.Select(values => (Values: values, IconRow: (ReportPreviewRow?)null)));

    private static FlowDocument CreateDocument(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows)
        => CreateDocumentCore(title, columns, rows.Select(row => (Values: row.Values, IconRow: (ReportPreviewRow?)row)));

    private static FlowDocument CreateDocumentCore(
        string title,
        IReadOnlyList<(string Header, double Width)> columns,
        IEnumerable<(IReadOnlyList<string> Values, ReportPreviewRow? IconRow)> rows)
    {
        const double pageWidth = 1122.52;
        const double pageHeight = 793.70;
        var table = new Table { CellSpacing = 0, BorderBrush = Brushes.Gray, BorderThickness = new Thickness(0.5) };
        foreach (var column in columns)
            table.Columns.Add(new TableColumn { Width = new GridLength(column.Width) });

        var headerGroup = new TableRowGroup();
        var header = new TableRow { FontWeight = FontWeights.Bold, Background = new SolidColorBrush(Color.FromRgb(235, 238, 240)) };
        foreach (var column in columns)
            header.Cells.Add(CreateCell(column.Header));
        headerGroup.Rows.Add(header);
        table.RowGroups.Add(headerGroup);

        var body = new TableRowGroup();
        foreach (var rowData in rows)
        {
            var row = new TableRow();
            for (var index = 0; index < columns.Count; index++)
            {
                var value = index < rowData.Values.Count ? rowData.Values[index] : string.Empty;
                row.Cells.Add(rowData.IconRow is { } iconRow && index == iconRow.IconColumnIndex
                    ? CreateIconCell(value, iconRow)
                    : CreateCell(value));
            }
            body.Rows.Add(row);
        }
        table.RowGroups.Add(body);

        var document = new FlowDocument
        {
            PageWidth = pageWidth,
            PageHeight = pageHeight,
            PagePadding = new Thickness(24),
            FontFamily = new FontFamily("Arial"),
            FontSize = 10
        };
        document.Blocks.Add(new Paragraph(new Run(title))
        {
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12)
        });
        document.Blocks.Add(table);
        return document;
    }

    private static TableCell CreateCell(string text) => new(new Paragraph(new Run(text)))
    {
        Padding = new Thickness(4, 3, 4, 3),
        BorderBrush = Brushes.LightGray,
        BorderThickness = new Thickness(0.5)
    };

    private static TableCell CreateIconCell(string text, ReportPreviewRow row)
    {
        var paragraph = new Paragraph
        {
            Margin = new Thickness(row.TreeLevel * 18, 0, 0, 0)
        };
        var icon = new Image
        {
            Source = TemplateNodeIconConverter.GetImageSource(row.IconSign, row.IsExpanded),
            Width = 16,
            Height = 16,
            Margin = new Thickness(0, 0, 6, 0)
        };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        paragraph.Inlines.Add(new InlineUIContainer(icon));
        paragraph.Inlines.Add(new Run(text));
        return new TableCell(paragraph)
        {
            Padding = new Thickness(4, 3, 4, 3),
            BorderBrush = Brushes.LightGray,
            BorderThickness = new Thickness(0.5)
        };
    }
}
