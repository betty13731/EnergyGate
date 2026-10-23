using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace Steampower.Wpf.Services;

/// <summary>
/// Пагинатор документа с добавлением верхнего и нижнего колонтитулов (название отчёта, дата, номер страницы).
/// Не объявляется sealed согласно регламенту проекта.
/// </summary>
public class ReportDocumentPaginator : DocumentPaginator
{
    private readonly DocumentPaginator _inner;
    private readonly string _title;
    private readonly string _dateString;
    private readonly Typeface _typeface;
    private readonly double _headerHeight;
    private readonly double _footerHeight;
    private readonly double _marginHorizontal;

    public ReportDocumentPaginator(DocumentPaginator inner, string title, double headerHeight = 24, double footerHeight = 20, double marginHorizontal = 24)
    {
        _inner = inner;
        _title = title;
        _dateString = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
        _typeface = new Typeface(new FontFamily("Arial"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        _headerHeight = headerHeight;
        _footerHeight = footerHeight;
        _marginHorizontal = marginHorizontal;
    }

    public override bool IsPageCountValid => _inner.IsPageCountValid;

    public override int PageCount => _inner.PageCount;

    public override Size PageSize
    {
        get => _inner.PageSize;
        set => _inner.PageSize = value;
    }

    public override IDocumentPaginatorSource Source => _inner.Source;

    public override DocumentPage GetPage(int pageNumber)
    {
        var page = _inner.GetPage(pageNumber);
        var container = new ContainerVisual();

        // Добавляем содержимое исходной страницы
        container.Children.Add(page.Visual);

        // Дорисовываем колонтитулы
        var drawingVisual = new DrawingVisual();
        using (var dc = drawingVisual.RenderOpen())
        {
            var pageWidth = page.Size.Width;
            var pageHeight = page.Size.Height;
            var dpi = 96.0;

            // Верхний колонтитул: Название отчёта (слева) и дата (справа)
            var titleFormatted = new FormattedText(
                _title,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                _typeface,
                9.0,
                Brushes.DimGray,
                dpi);

            var dateFormatted = new FormattedText(
                _dateString,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                _typeface,
                9.0,
                Brushes.DimGray,
                dpi);

            dc.DrawText(titleFormatted, new Point(_marginHorizontal, 8));
            dc.DrawText(dateFormatted, new Point(pageWidth - _marginHorizontal - dateFormatted.Width, 8));

            // Линия верхнего колонтитула
            dc.DrawLine(new Pen(Brushes.LightGray, 0.5), new Point(_marginHorizontal, 20), new Point(pageWidth - _marginHorizontal, 20));

            // Нижний колонтитул: Линия и "Стр. X из Y"
            var footerY = pageHeight - 18;
            dc.DrawLine(new Pen(Brushes.LightGray, 0.5), new Point(_marginHorizontal, footerY - 4), new Point(pageWidth - _marginHorizontal, footerY - 4));

            var pageCountText = IsPageCountValid ? PageCount.ToString() : "?";
            var pageNumFormatted = new FormattedText(
                $"Страница {pageNumber + 1} из {pageCountText}",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                _typeface,
                9.0,
                Brushes.DimGray,
                dpi);

            dc.DrawText(pageNumFormatted, new Point((pageWidth - pageNumFormatted.Width) / 2, footerY));
        }

        container.Children.Add(drawingVisual);

        return new DocumentPage(
            container,
            page.Size,
            page.BleedBox,
            page.ContentBox);
    }
}

