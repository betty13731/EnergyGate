using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Clients.Common.ViewModels.Dialogs;

namespace EnergyGate.Clients.Common.ViewModels.Steampower.Dialogs;

/// <summary>Представляет результаты сверки состояния приборов с архивом.</summary>
public partial class PointStateAuditViewModel : DialogViewModelBase
{
    private readonly PointStateAuditReport _report;
    private readonly IReadOnlyList<PointStateAuditRow> _allRows;
    private readonly IClipboardService? _clipboardService;

    [ObservableProperty] private string filterText = string.Empty;
    [ObservableProperty] private string copyStatus = string.Empty;
    [ObservableProperty] private IReadOnlyList<PointStateAuditRow> filteredRows = Array.Empty<PointStateAuditRow>();

    public string PeriodInfo { get; }
    public int DifferencesCount { get; }
    public int WarningsCount { get; }
    public int TotalCount { get; }

    public string DifferencesText => $"Расхождений: {DifferencesCount}";
    public string WarningsText => $"Предупреждений: {WarningsCount}";
    public string TotalText => $"Всего записей: {TotalCount}";

    public bool HasDifferences => DifferencesCount > 0;
    public bool HasWarnings => WarningsCount > 0;

    public PointStateAuditViewModel(PointStateAuditReport report, IClipboardService? clipboardService = null)
    {
        _report = report;
        _allRows = report.Rows;
        _clipboardService = clipboardService;

        Title = "Сверка состояния точек с архивом";
        ShowOkButton = false;
        ShowCancelButton = true;
        CancelButtonText = "Закрыть";
        CanResize = true;
        WindowWidth = 980;
        WindowHeight = 640;
        MinWindowWidth = 720;
        MinWindowHeight = 420;

        DifferencesCount = _allRows.Count(row => row.IsDifference);
        WarningsCount = _allRows.Count - DifferencesCount;
        TotalCount = _allRows.Count;

        PeriodInfo = report.ArchiveFound
            ? $"Период: {report.PeriodChoice}, {report.PeriodDate:yyyy-MM-dd} | Проверено: {report.CheckedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}"
            : $"Архив за период {report.PeriodChoice}, {report.PeriodDate:yyyy-MM-dd} не найден | Проверено: {report.CheckedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}";

        filteredRows = _allRows;
    }

    [RelayCommand]
    private void ClearFilter()
    {
        FilterText = string.Empty;
    }

    /// <summary>Копирует текущий отфильтрованный отчет сверки в буфер обмена.</summary>
    [RelayCommand]
    private async Task CopyToClipboardAsync()
    {
        try
        {
            var builder = new StringBuilder();
            builder.AppendLine("ID\tТочка учёта\tПоле\tВ архиве\tСейчас\tСтатус");
            foreach (var row in FilteredRows)
            {
                builder.AppendLine($"{row.PointId}\t{row.PointName}\t{row.Field}\t{row.ArchivedValue}\t{row.CurrentValue}\t{row.Status}");
            }

            if (_clipboardService is not null) await _clipboardService.SetTextAsync(builder.ToString());
            CopyStatus = "Скопировано в буфер обмена";
        }
        catch (Exception ex)
        {
            CopyStatus = $"Ошибка копирования: {ex.Message}";
        }
    }

    partial void OnFilterTextChanged(string value) => ApplyFilter(value);

    private void ApplyFilter(string? filter)
    {
        var trimmed = filter?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            FilteredRows = _allRows;
            return;
        }

        FilteredRows = _allRows.Where(row =>
            row.PointId.ToString().Contains(trimmed, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(row.PointName) && row.PointName.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(row.Field) && row.Field.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(row.ArchivedValue) && row.ArchivedValue.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(row.CurrentValue) && row.CurrentValue.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrEmpty(row.Status) && row.Status.Contains(trimmed, StringComparison.OrdinalIgnoreCase))).ToList();
    }
}

