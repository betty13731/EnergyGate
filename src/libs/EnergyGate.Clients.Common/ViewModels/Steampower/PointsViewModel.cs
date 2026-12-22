using EnergyGate.Core.BusinessLogic.Contracts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Common.Enums;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.Models.Steampower;
using EnergyGate.Clients.Common.Formatting.Steampower;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using OxyPlot;

namespace EnergyGate.Clients.Common.ViewModels.Steampower;

/// <summary>Предоставляет список приборов, дневную расшифровку и график точки.</summary>
public partial class PointsViewModel : WorkspaceViewModel
{
    private const int DeviceOrderFactor = 10000;
    private readonly IReportExportService excelExportService;
    private readonly IReportFileDialogService saveDialogService;
    private PlotModel? chartModel;
    private bool chartModelIsCurrent;

    public PointsViewModel(MainViewModel owner, IReportExportService excelExportService, IReportFileDialogService saveDialogService) : base(owner)
    {
        this.excelExportService = excelExportService;
        this.saveDialogService = saveDialogService;
    }

    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        switch (propertyName)
        {
            case nameof(MainViewModel.SelectedNode):
                RefreshChartData();
                break;
            case nameof(MainViewModel.PointNodes):
                OnPropertyChanged(nameof(Rows));
                break;
            case nameof(MainViewModel.SelectedDailyMeasurements):
                OnPropertyChanged(nameof(SelectedDailyRows));
                OnPropertyChanged(nameof(PeriodSummaryText));
                RefreshChartData();
                break;
            case nameof(MainViewModel.SelectedPeriod):
                OnPropertyChanged(nameof(PeriodSummaryText));
                RefreshChartData();
                break;
        }
    }

    public IReadOnlyList<string> SortOptions { get; } = ["По умолчанию", "ID", "CA", "Название", "Данные"];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string sortBy = "По умолчанию";

    [ObservableProperty]
    private bool sortDescending;

    private IReadOnlyList<WorkspaceNodeViewModel> auditOnly = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rows))]
    private bool onlyAuditChanges;

    internal void ApplyAudit(IReadOnlyList<WorkspaceNodeViewModel> points, CalculationAuditReport? report, bool saved, IReadOnlyList<WorkspaceNodeViewModel> unified)
    {
        OnlyAuditChanges = false;
        auditOnly = BindAuditRows(points, report, saved, unified);
    }

    public static IReadOnlyList<WorkspaceNodeViewModel> BindAuditRows(
        IReadOnlyList<WorkspaceNodeViewModel> points, CalculationAuditReport? report, bool saved,
        IReadOnlyList<WorkspaceNodeViewModel>? unified = null)
    {
        var audit = report is { ArchiveFound: true } ? report : null;
        var changes = (audit?.Rows ?? []).Where(row => row.HasChanged)
            .Select(row => (row.IsPoint, Detail: new PointStateAuditRow(row.NodeId, row.NodeName, row.Field switch
            {
                "Ap" => "кВт",
                "ApP" => "Расчёт",
                "ApPPlus" => "Расчёт +",
                "ApPMinus" => "Расчёт −",
                "BalP" => "Баланс",
                "PowerProfile" => "Профиль Power",
                "PowerStart" => "Начало периода Power",
                "PowerEnd" => "Конец периода Power",
                "EnergyStart" => "Начало Energy",
                "EnergyEnd" => "Конец Energy",
                "Accounting" => "Учёт",
                "ApC" => "Корректировка",
                _ => row.Field
            }, row.ArchivedValue?.ToString("0.########") ?? "нет данных",
               row.RecalculatedValue?.ToString("0.########") ?? "нет данных", row.IsWarning))).ToLookup(item => item.IsPoint, item => item.Detail);
        var pointChanges = changes[true]
            .Concat(audit?.PointStateChanges ?? []).ToLookup(row => row.PointId);
        var ids = points.Select(point => point.Id).ToHashSet();
        var extra = pointChanges.Where(group => !ids.Contains(group.Key))
            .Select(group => new WorkspaceNodeViewModel(new WorkspaceNodeModel
            {
                Id = group.Key, Type = ObjectType.Point, DocId = DocumentType.Points,
                Name = group.First().PointName + " (только сверка)"
            })).ToArray();
        foreach (var point in points.Concat(extra))
        {
            point.AuditRows = pointChanges[point.Id].ToArray();
            point.AuditBeforeReplacement = saved && audit != null;
        }
        if (unified != null)
        {
            var calculations = changes[false].ToLookup(row => row.PointId);
            foreach (var node in unified)
            {
                var own = calculations[node.Id];
                var source = node.TypeId != 0 ? node.TypeId : node.TypeIdT;
                node.AuditRows = node.IsPoint && source != 0
                    ? own.Concat(pointChanges[source]).ToArray()
                    : own.ToArray();
                node.AuditBeforeReplacement = saved && audit != null;
            }
        }
        return extra;
    }

    public IReadOnlyList<WorkspaceNodeViewModel> Rows
    {
        get
        {
            var search = SearchText.Trim();
            IEnumerable<WorkspaceNodeViewModel> rows = Owner.PointNodes.Concat(auditOnly);
            if (OnlyAuditChanges) rows = rows.Where(point => point.HasAuditChanges);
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

    public PlotModel? ChartModel
    {
        get
        {
            if (chartModelIsCurrent) return chartModel;
            chartModelIsCurrent = true;
            if (SelectedNode is not WorkspaceNodeViewModel point || point.Data is not (DataType.Power or DataType.Energy)
                || Owner.SelectedPeriod is not { } period) return chartModel = null;

            var data = DailyChartDataFactory.Create(
                point.Name,
                GetPeriodStart(period),
                period.Date,
                GetSelectedPeriodRows(period));
            return chartModel = data is null ? null : DailyChartPlotModelFactory.Create(data);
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

    internal void RefreshChartData()
    {
        chartModelIsCurrent = false;
        OnPropertyChanged(nameof(ChartModel));
    }

    public string PeriodSummaryText
    {
        get
        {
            var period = Owner.SelectedPeriod;
            if (period is null || SelectedNode is not WorkspaceNodeViewModel point) return string.Empty;
            var total = GetSelectedPeriodRows(period).OrderBy(row => row.Date).Select(row => row.PeriodTotal).FirstOrDefault();
            return total.HasValue
                ? $"{(point.Data == DataType.Power ? "Σ" : "Δ")} {NumberFormat.Format(total.Value, 0)}"
                : string.Empty;
        }
    }

    private IEnumerable<DailyMeasurementViewModel> GetSelectedPeriodRows(ReportPeriod period)
    {
        var periodStart = GetPeriodStart(period);
        return SelectedDailyRows.Where(row => row.Date >= periodStart && row.Date <= period.Date);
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

