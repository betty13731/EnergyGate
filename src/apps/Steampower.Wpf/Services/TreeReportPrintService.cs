using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using EnergyGate.Clients.Common.Models;
using Steampower.Wpf.Converters;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using Steampower.Wpf.ViewModels.Dialogs;

namespace Steampower.Wpf.Services;

/// <summary>Создаёт WPF-предпросмотр и отправляет документ на печать.</summary>
public static class TreeReportPrintService
{
    /// <summary>Асинхронно формирует и показывает предпросмотр обычной таблицы.</summary>
    /// <param name="title">Заголовок окна и печатного документа.</param>
    /// <param name="columns">Заголовки и ширины колонок.</param>
    /// <param name="rows">Строки табличного отчёта.</param>
    /// <param name="showWarning">Показ предупреждения при ошибке печати.</param>
    public static async Task ShowPreviewAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<IReadOnlyList<string>> rows, IDialogService dialogs, Func<string, Task> showWarning)
    {
        await ShowDocumentPreviewAsync(title, columns, rows.Select(values => new PreviewRow(values)), false, dialogs, showWarning);
    }

    /// <summary>Строит постраничный документ из модели отчета и открывает его предпросмотр.</summary>
    public static async Task ShowPreviewAsync(ReportLayout layout, ReportDocument report, IDialogService dialogs, Func<string, Task> showWarning)
    {
        try
        {
            var pageSize = new Size(1122.52, 793.70);
            var document = await CreateReportDocumentAsync(layout, report, pageSize);
            var paginator = new ReportDocumentPaginator(document.DocumentPaginator, layout.Title);
            var fixedDocument = await CreateFixedDocumentAsync(paginator, pageSize);
            var preview = new ReportPreviewViewModel(
                layout.Title,
                fixedDocument,
                () => PrintAsync(document.DocumentPaginator, layout.Title, showWarning));
            await dialogs.ShowDialogAsync(preview);
        }
        catch (Exception exception)
        {
            await showWarning($"Ошибка формирования предпросмотра: {exception.Message}");
        }
    }

    /// <summary>Асинхронно формирует и показывает иерархический предпросмотр с иконками.</summary>
    /// <param name="title">Заголовок окна и печатного документа.</param>
    /// <param name="columns">Заголовки и ширины колонок.</param>
    /// <param name="rows">Строки отчёта с уровнями дерева и параметрами иконок.</param>
    /// <param name="showWarning">Показ предупреждения при ошибке печати.</param>
    public static async Task ShowPreviewWithIconsAsync(string title, IReadOnlyList<(string Header, double Width)> columns, IEnumerable<ReportPreviewRow> rows, IDialogService dialogs, Func<string, Task> showWarning)
    {
        await ShowDocumentPreviewAsync(title, columns, rows.Select(row => new PreviewRow(row.Values, row)), true, dialogs, showWarning);
    }

    private static async Task ShowDocumentPreviewAsync(
        string title,
        IReadOnlyList<(string Header, double Width)> columns,
        IEnumerable<PreviewRow> rows,
        bool showIcons,
        IDialogService dialogs,
        Func<string, Task> showWarning)
    {
        try
        {
            var pageSize = new Size(1122.52, 793.70);
            var document = await CreateReportDocumentAsync(columns, rows, showIcons, pageSize);
            var reportPaginator = new ReportDocumentPaginator(document.DocumentPaginator, title);
            var fixedDocument = await CreateFixedDocumentAsync(reportPaginator, pageSize);

            var preview = new ReportPreviewViewModel(
                title,
                fixedDocument,
                () => PrintAsync(document.DocumentPaginator, title, showWarning));
            await dialogs.ShowDialogAsync(preview);
        }
        catch (Exception exception)
        {
            await showWarning($"Ошибка формирования предпросмотра: {exception.Message}");
        }
    }

    private static async Task<FixedDocument> CreateFixedDocumentAsync(DocumentPaginator paginator, Size pageSize)
    {
        var document = new FixedDocument();
        document.DocumentPaginator.PageSize = pageSize;
        for (var pageNumber = 0; pageNumber < paginator.PageCount; pageNumber++)
        {
            var sourcePage = paginator.GetPage(pageNumber);
            var fixedPage = new FixedPage { Width = pageSize.Width, Height = pageSize.Height };
            fixedPage.Children.Add(new Border
            {
                Width = pageSize.Width,
                Height = pageSize.Height,
                Background = new VisualBrush(sourcePage.Visual)
                {
                    Stretch = Stretch.Fill
                }
            });
            var pageContent = new PageContent { Child = fixedPage };
            document.Pages.Add(pageContent);

            if ((pageNumber + 1) % 4 == 0)
                await Dispatcher.Yield(DispatcherPriority.Background);
        }

        return document;
    }

    private static async Task<FixedDocument> CreateReportDocumentAsync(ReportLayout layout, ReportDocument report, Size pageSize)
    {
        var document = new FixedDocument();
        document.DocumentPaginator.PageSize = pageSize;

        for (var sheetIndex = 0; sheetIndex < layout.Sheets.Count; sheetIndex++)
        {
            var sheet = layout.Sheets[sheetIndex];
            var sheetData = report.Sheets[sheetIndex];
            var columns = sheet.Columns.Select(column => (column.Header, column.Width)).ToArray();
            var rows = sheetData.Rows.Select((row, rowIndex) =>
            {
                var previewRow = sheetData.PreviewRows?[rowIndex];
                var values = previewRow?.Values ?? sheet.Columns
                    .Select((column, columnIndex) => ReportCellFormatter.Format(row[columnIndex], column.Format))
                    .ToArray();
                return new PreviewRow(values, previewRow);
            });
            var sheetDocument = await CreateReportDocumentAsync(columns, rows, sheetData.PreviewRows is not null, pageSize, 54);

            for (var pageIndex = 0; pageIndex < sheetDocument.Pages.Count; pageIndex++)
            {
                var sourcePage = sheetDocument.Pages[pageIndex].Child;
                var fixedPage = new FixedPage { Width = pageSize.Width, Height = pageSize.Height };
                fixedPage.Children.Add(new Border
                {
                    Width = pageSize.Width,
                    Height = pageSize.Height,
                    Background = new VisualBrush(sourcePage) { Stretch = Stretch.Fill }
                });
                if (pageIndex == 0)
                {
                    var sheetTitle = new TextBlock
                    {
                        Text = sheet.Name,
                        FontFamily = new FontFamily("Arial"),
                        FontSize = 16,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = Application.Current.TryFindResource("AccentBrush") as Brush ?? Brushes.Black
                    };
                    FixedPage.SetLeft(sheetTitle, 24);
                    FixedPage.SetTop(sheetTitle, 27);
                    fixedPage.Children.Add(sheetTitle);
                }
                fixedPage.Measure(pageSize);
                fixedPage.Arrange(new Rect(pageSize));
                document.Pages.Add(new PageContent { Child = fixedPage });

                if ((pageIndex + 1) % 4 == 0)
                    await Dispatcher.Yield(DispatcherPriority.Background);
            }
        }

        return document;
    }

    private static async Task<FixedDocument> CreateReportDocumentAsync(
        IReadOnlyList<(string Header, double Width)> columns,
        IEnumerable<PreviewRow> rows,
        bool showIcons,
        Size pageSize,
        double topOffset = 32)
    {
        const double margin = 24;
        const double rowHeight = 26;
        const double headerHeight = 30;
        var contentWidth = pageSize.Width - margin * 2;
        var contentHeight = pageSize.Height - topOffset - margin;
        var rowsPerPage = Math.Max(1, (int)((contentHeight - headerHeight) / rowHeight));
        var allRows = rows.ToList();
        var pageCount = Math.Max(1, (allRows.Count + rowsPerPage - 1) / rowsPerPage);
        var totalColumnWidth = columns.Sum(column => column.Width);
        var widthScale = totalColumnWidth > contentWidth ? contentWidth / totalColumnWidth : 1;
        var document = new FixedDocument();
        document.DocumentPaginator.PageSize = pageSize;

        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++)
        {
            var pageRows = allRows.Skip(pageIndex * rowsPerPage).Take(rowsPerPage).ToList();
            var grid = CreatePreviewGrid(columns, pageRows, showIcons, widthScale);
            grid.Width = contentWidth;
            grid.Height = contentHeight;

            var fixedPage = new FixedPage { Width = pageSize.Width, Height = pageSize.Height };
            FixedPage.SetLeft(grid, margin);
            FixedPage.SetTop(grid, topOffset);
            fixedPage.Children.Add(grid);
            fixedPage.Measure(pageSize);
            fixedPage.Arrange(new Rect(pageSize));
            document.Pages.Add(new PageContent { Child = fixedPage });

            if ((pageIndex + 1) % 4 == 0)
                await Dispatcher.Yield(DispatcherPriority.Background);
        }

        return document;
    }

    private static DataGrid CreatePreviewGrid(
        IReadOnlyList<(string Header, double Width)> columns,
        IReadOnlyList<PreviewRow> rows,
        bool showIcons,
        double widthScale)
    {
        var grid = new DataGrid
        {
            ItemsSource = rows.Select(row => row.ToGridItem()).ToList(),
            AutoGenerateColumns = false,
            IsReadOnly = true,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            RowHeaderWidth = 0,
            RowHeight = 26,
            FontFamily = new FontFamily("Arial"),
            FontSize = 14,
            AlternationCount = 2,
            CanUserReorderColumns = false,
            CanUserResizeColumns = false,
            CanUserSortColumns = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            var columnWidth = new DataGridLength(column.Width * widthScale, DataGridLengthUnitType.Pixel);
            if (showIcons && index == 0)
            {
                grid.Columns.Add(new DataGridTemplateColumn
                {
                    Header = column.Header,
                    Width = columnWidth,
                    CellTemplate = CreateContentTemplate(index)
                });
                continue;
            }

            var textColumn = new DataGridTextColumn
            {
                Header = column.Header,
                Binding = new System.Windows.Data.Binding($"Values[{index}]"),
                Width = columnWidth,
                ElementStyle = FindTextStyle(column.Header),
                HeaderStyle = FindHeaderStyle(column.Header)
            };
            if (column.Header is "ID/CA" or "Код 1С")
                textColumn.HeaderStyle = Application.Current.TryFindResource("CenteredHeaderStyle") as Style;
            grid.Columns.Add(textColumn);
        }

        var rowStyle = Application.Current.TryFindResource(typeof(DataGridRow)) as Style;
        var style = new Style(typeof(DataGridRow), rowStyle);
        style.Setters.Add(new Setter(DataGridRow.HeightProperty, 26d));
        style.Triggers.Add(new Trigger
        {
            Property = ItemsControl.AlternationIndexProperty,
            Value = 1,
            Setters = { new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(243, 247, 250))) }
        });
        style.Triggers.Add(new DataTrigger
        {
            Binding = new System.Windows.Data.Binding(nameof(PreviewGridItem.IsEmphasized)),
            Value = true,
            Setters = { new Setter(Control.FontWeightProperty, FontWeights.SemiBold) }
        });
        style.Triggers.Add(new DataTrigger
        {
            Binding = new System.Windows.Data.Binding(nameof(PreviewGridItem.IsPoint)),
            Value = true,
            Setters = { new Setter(Control.ForegroundProperty, new SolidColorBrush(Color.FromRgb(5, 116, 175))) }
        });
        grid.RowStyle = style;
        return grid;
    }

    private static Style? FindTextStyle(string header) => header switch
    {
        "ID/CA" or "Код 1С" => Application.Current.TryFindResource("CenteredTextCellStyle") as Style,
        "Дата" => CreateTextStyle(centered: true, accent: true),
        "Содержание" or "Точка учета" or "Данные" or "Порт" => CreateTextStyle(leftAligned: true),
        "Расчёт" or "Расчёт, кВт" or "Баланс, кВт" or "Итого, кВт" => CreateTextStyle(bold: true),
        _ => Application.Current.TryFindResource("NumericCellStyle") as Style
    };

    private static Style CreateTextStyle(bool leftAligned = false, bool centered = false, bool bold = false, bool accent = false)
    {
        var baseStyle = Application.Current.TryFindResource(
            leftAligned || centered ? "CenteredCellStyle" : "NumericCellStyle") as Style;
        var style = new Style(typeof(TextBlock), baseStyle);
        if (centered)
            style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Center));
        if (leftAligned)
        {
            style.Setters.Add(new Setter(TextBlock.FontSizeProperty, 16d));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
        }
        if (accent)
            style.Setters.Add(new Setter(TextBlock.ForegroundProperty, Application.Current.TryFindResource("AccentBrush") as Brush ?? Brushes.Black));
        if (bold)
        {
            style.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Bold));
            style.Setters.Add(new Setter(TextBlock.ForegroundProperty, Brushes.Black));
        }
        return style;
    }

    private static Style? FindHeaderStyle(string header) => header is "ID/CA" or "Код 1С"
        ? Application.Current.TryFindResource("CenteredHeaderStyle") as Style
        : null;

    private static DataTemplate CreateContentTemplate(int valueIndex)
    {
        var content = new FrameworkElementFactory(typeof(StackPanel));
        content.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        content.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding(nameof(PreviewGridItem.TreeLevel))
        {
            Converter = new TreeLevelIndentConverter()
        });

        var toggle = new FrameworkElementFactory(typeof(Button));
        toggle.SetValue(FrameworkElement.WidthProperty, 20d);
        toggle.SetValue(FrameworkElement.HeightProperty, 20d);
        toggle.SetValue(Control.MarginProperty, new Thickness(0));
        toggle.SetValue(Control.PaddingProperty, new Thickness(0));
        toggle.SetValue(Control.BackgroundProperty, Brushes.Transparent);
        toggle.SetValue(Control.BorderThicknessProperty, new Thickness(0));
        toggle.SetValue(UIElement.FocusableProperty, false);
        toggle.SetValue(Button.IsTabStopProperty, false);
        toggle.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(PreviewGridItem.HasChildren))
        {
            Converter = new BooleanToHiddenVisibilityConverter()
        });

        var arrow = new FrameworkElementFactory(typeof(Path));
        arrow.SetValue(Path.DataProperty, Geometry.Parse("M 0 0 L 14 10 L 0 20 Z"));
        arrow.SetValue(Shape.FillProperty, Application.Current.TryFindResource("InkBrush") as Brush ?? Brushes.Gray);
        arrow.SetValue(UIElement.RenderTransformOriginProperty, new Point(0.5, 0.5));
        arrow.SetBinding(UIElement.RenderTransformProperty, new System.Windows.Data.Binding(nameof(PreviewGridItem.IsExpanded))
        {
            Converter = new TreeExpandArrowTransformConverter()
        });
        toggle.AppendChild(arrow);
        content.AppendChild(toggle);

        var image = new FrameworkElementFactory(typeof(Image));
        image.SetValue(FrameworkElement.WidthProperty, 20d);
        image.SetValue(FrameworkElement.HeightProperty, 20d);
        image.SetValue(Control.MarginProperty, new Thickness(0, 1, 8, 1));
        image.SetValue(RenderOptions.BitmapScalingModeProperty, BitmapScalingMode.HighQuality);
        var iconBinding = new System.Windows.Data.MultiBinding { Converter = new TemplateNodeIconConverter() };
        iconBinding.Bindings.Add(new System.Windows.Data.Binding(nameof(PreviewGridItem.IconSign)));
        iconBinding.Bindings.Add(new System.Windows.Data.Binding(nameof(PreviewGridItem.HasChildren)));
        iconBinding.Bindings.Add(new System.Windows.Data.Binding(nameof(PreviewGridItem.IsExpanded)));
        image.SetBinding(Image.SourceProperty, iconBinding);
        content.AppendChild(image);

        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding($"Values[{valueIndex}]"));
        text.SetValue(Control.FontSizeProperty, 16d);
        text.SetValue(Control.PaddingProperty, new Thickness(4, 0, 4, 0));
        content.AppendChild(text);

        return new DataTemplate(typeof(PreviewGridItem)) { VisualTree = content };
    }

    private sealed record PreviewRow(IReadOnlyList<string> Values, ReportPreviewRow? Icon = null)
    {
        public PreviewGridItem ToGridItem() => new(
            Values,
            Icon?.IconSign ?? string.Empty,
            Icon?.IsExpanded == true,
            Icon?.TreeLevel ?? 0,
            Icon is not null && Icon.IsExpanded,
            Icon?.IsPoint == true,
            Icon?.IsEmphasized == true);
    }

    private sealed record PreviewGridItem(
        IReadOnlyList<string> Values,
        string IconSign,
        bool IsExpanded,
        int TreeLevel,
        bool HasChildren,
        bool IsPoint,
        bool IsEmphasized);

    private static void SetA4Landscape(PrintDialog dialog)
    {
        var ticket = dialog.PrintTicket ?? new PrintTicket();
        ticket.PageMediaSize = new PageMediaSize(PageMediaSizeName.ISOA4);
        ticket.PageOrientation = PageOrientation.Landscape;
        dialog.PrintTicket = ticket;
    }

    private static async Task PrintAsync(DocumentPaginator paginator, string title, Func<string, Task> showWarning)
    {
        try
        {
            var dialog = new PrintDialog();
            SetA4Landscape(dialog);
            if (dialog.ShowDialog() == true)
            {
                SetA4Landscape(dialog);
                dialog.PrintDocument(new ReportDocumentPaginator(paginator, title), title);
            }
        }
        catch (Exception exception)
        {
            await showWarning($"Ошибка печати: {exception.Message}");
        }
    }

}
