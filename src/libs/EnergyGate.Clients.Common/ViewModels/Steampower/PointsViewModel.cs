using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Formatting.Steampower;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Предоставляет список приборов, дневную расшифровку и график точки.</summary>
public partial class PointsViewModel : WorkspaceViewModel
{
    private const int DeviceOrderFactor = 10000;
    private readonly IReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private readonly IReportPreviewService reportPreviewService;
    private DailyChartData? chartData;
    private bool chartDataIsCurrent;

    public PointsViewModel(MainViewModel owner, IReportExportService excelExportService, IReportFileDialogService saveDialogService, IReportPreviewService reportPreviewService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
        this.reportPreviewService = reportPreviewService;
    }

    public IReadOnlyList<string> SortOptions { get; } = ["По умолчанию", "ID", "CA", "Название", "Данные"];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string sortBy = "По умолчанию";

    [ObservableProperty]
    private bool sortDescending;

    public IReadOnlyList<WorkspaceNodeViewModel> Rows
    {
        get
        {
            var search = SearchText.Trim();
            IEnumerable<WorkspaceNodeViewModel> rows = Owner.PointNodes;
            if (search.Length > 0)
            {
                rows = rows.Where(point =>
                    point.Id.ToString().Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.Address.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.Caption.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                    || point.ComPort.Contains(search, StringComparison.CurrentCultureIgnoreCase));
            }

            var orderedRows = SortBy switch
            {
                "ID" => rows.OrderBy(point => point.Id),
                "CA" => rows.OrderBy(point => ParseAddress(point.Address)),
                "Название" => rows.OrderBy(point => point.Name, StringComparer.CurrentCultureIgnoreCase),
                "Данные" => rows.OrderBy(point => point.DataShort, StringComparer.CurrentCultureIgnoreCase),
                _ => rows.OrderBy(point => point.DevOrder / DeviceOrderFactor)
                    .ThenBy(point => point.ComPort, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(point => point.DevOrder % DeviceOrderFactor)
                    .ThenBy(point => point.Id)
            };
            return (SortDescending ? orderedRows.Reverse() : orderedRows).ToList();
        }
    }

    public IReadOnlyList<DailyMeasurementViewModel> SelectedDailyRows => Owner.SelectedDailyMeasurements;
    public DailyChartData? ChartData
    {
        get
        {
            if (chartDataIsCurrent) return chartData;
            chartDataIsCurrent = true;
            if (SelectedNode is not WorkspaceNodeViewModel point || point.Data is not (DataType.Power or DataType.Energy)
                || Owner.SelectedPeriod is not { } period) return chartData = null;

            var start = GetPeriodStart(period);
            var rowsByDate = SelectedDailyRows
                .Where(row => row.Date >= start && row.Date <= period.Date)
                .ToDictionary(row => row.Date.Date);
            var values = Enumerable.Range(0, (period.Date.Date - start).Days + 1)
                .Select(offset =>
                {
                    var date = start.AddDays(offset);
                    rowsByDate.TryGetValue(date, out var row);
                    return new DailyChartPoint(date, row?.ArchiveProfile, row?.MeterConsumption, row?.CalculatedConsumption);
                })
                .ToArray();
            if (values.Length == 0 || values.All(item => !item.ArchiveProfile.HasValue && !item.MeterConsumption.HasValue && !item.CalculatedConsumption.HasValue)) return chartData = null;

            return chartData = new DailyChartData(point.Name, values);
        }
    }

    [RelayCommand]
    private async Task ExportExcelAsync()
    {
        if (await SaveAndPreviewAsync(CreateReportDocument())) return;
        var path = await saveDialogService.SelectFileAsync("Точки учета");
        if (path is not null)
            await Task.Run(() => excelExportService.ExportPoints(path, Rows, SelectedDailyRows));
    }

    private ReportDocument CreateReportDocument()
    {
        var pointRows = Rows.Select(point => (IReadOnlyList<object?>)[
            point.IdAddressDisplay, point.Name, point.StartReading, point.EndReading, point.MeterConsumption,
            point.Klf, point.KlfConsumption, point.ArchiveProfile, point.Difference, point.ApC, point.Cnst,
            point.Coefficient, point.CalculatedConsumption, point.DataShort, point.ComPort
        ]).ToArray();
        var dailyRows = SelectedDailyRows.Select(row => (IReadOnlyList<object?>)[
            row.Date, row.StartValue, row.EndValue, row.MeterConsumption, row.KlfConsumption, row.ArchiveProfile,
            row.Difference, row.ConstantValue, row.ConstantPerHour, row.CalculatedConsumption
        ]).ToArray();
        return new ReportDocument("points", [new ReportSheetData(pointRows), new ReportSheetData(dailyRows)]);
    }

    private IReadOnlyList<(string Header, double Width)> PrintColumns { get; } =
    [
        ("ID/CA", 90), ("Точка учета", 180), ("Начало", 100), ("Конец", 100),
        ("Счётчик", 66), ("КП", 42), ("КП×сч.", 70), ("Архив", 65), ("+/−", 52),
        ("кВт/ч*24*дн.", 78), ("кВт/ч", 52), ("К-т", 45), ("Расчёт", 70), ("Данные", 50), ("Порт", 60)
    ];

    private IEnumerable<IReadOnlyList<string>> PrintRows => Rows.Select(point => (IReadOnlyList<string>)
    [
        point.IdAddressDisplay,
        point.Name,
        NumberFormat.Format(point.StartReading, 1),
        NumberFormat.Format(point.EndReading, 1),
        NumberFormat.Format(point.MeterConsumption, 0),
        NumberFormat.Format(point.Klf, 1),
        NumberFormat.Format(point.KlfConsumption, 0),
        NumberFormat.Format(point.ArchiveProfile, 0),
        NumberFormat.Format(point.Difference, 0),
        NumberFormat.Format(point.ApC, 0),
        NumberFormat.Format(point.Cnst, 2),
        NumberFormat.Format(point.Coefficient, 2),
        NumberFormat.Format(point.CalculatedConsumption, 0),
        point.DataShort,
        point.ComPort
    ]);

    [RelayCommand]
    private Task PreviewPointsAsync()
    {
        return reportPreviewService.ShowPreviewAsync("Точки учета электроэнергии", PrintColumns, PrintRows);
    }

    internal void RefreshChartData()
    {
        chartDataIsCurrent = false;
        _ = ChartData;
        OnPropertyChanged(nameof(ChartData));
    }

    public string PeriodSummaryText
    {
        get
        {
            var period = Owner.SelectedPeriod;
            if (period is null || SelectedNode is not WorkspaceNodeViewModel point) return string.Empty;
            var periodStart = GetPeriodStart(period);
            var rows = SelectedDailyRows.Where(row => row.Date >= periodStart && row.Date <= period.Date).OrderBy(row => row.Date).ToList();
            var total = rows.FirstOrDefault()?.PeriodTotal;
            return total.HasValue
                ? $"{(point.Data == DataType.Power ? "Σ" : "Δ")} {NumberFormat.Format(total.Value, 0)}"
                : string.Empty;
        }
    }

    private static DateTime GetPeriodStart(ReportPeriod period) => new(period.Date.Year, period.Date.Month, 1);

    partial void OnSearchTextChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnSortByChanged(string value) => OnPropertyChanged(nameof(Rows));
    partial void OnSortDescendingChanged(bool value) => OnPropertyChanged(nameof(Rows));

    private static int ParseAddress(string address) => int.TryParse(address, out var value) ? value : int.MaxValue;
}

/// <summary>Значения графика одной точки учета за календарный день.</summary>
public record DailyChartPoint(DateTime Date, double? ArchiveProfile, double? MeterConsumption, double? CalculatedConsumption);
/// <summary>Заголовок и точки графика дневной расшифровки.</summary>
public record DailyChartData(string Title, IReadOnlyList<DailyChartPoint> Points);

