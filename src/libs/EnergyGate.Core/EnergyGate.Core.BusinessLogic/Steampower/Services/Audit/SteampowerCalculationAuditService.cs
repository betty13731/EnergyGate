using System.Text;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Contracts;
using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

public class SteampowerCalculationAuditService(
    ISteampowerCalculationCache calculationCache,
    ISteampowerWorkspaceDataService workspaceDataService,
    ISteampowerArchivedWorkspaceRecalculationService archivedWorkspaceRecalculationService,
    ISteampowerArchiveComparisonService archiveComparisonService) : ISteampowerCalculationAuditService
{
    public async Task<PointStateAuditReport> AuditArchivePointStateAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default)
    {
        var nodes = await workspaceDataService.LoadArchivedTreeAsync(period, cancellationToken);
        var points = await workspaceDataService.LoadDevicePointsAsync(cancellationToken);
        var report = new PointStateAuditReport(
            period.Date,
            period.Choice.ToString(),
            nodes.Count > 0,
            nodes.Count > 0 ? archiveComparisonService.CompareArchivedPointState(nodes, points) : [],
            DateTime.UtcNow);
        await calculationCache.StoreAsync(SteampowerCacheKeys.PointStateAudit(period), report, cancellationToken);
        return report;
    }

    public async Task<CalculationAuditReport> AuditArchiveCalculationAsync(
        ReportPeriod period,
        CancellationToken cancellationToken = default,
        bool forceReload = false)
    {
        var cacheKey = SteampowerCacheKeys.GetAudit(period);
        if (!forceReload && await calculationCache.TryGetPermanentAsync<CalculationAuditReport>(cacheKey, cancellationToken) is { } cached)
            return cached with { PointStateChanges = null };

        var snapshot = await workspaceDataService.CreateCalculationRunSnapshotAsync(
            period, CalculationStructureChoice.ArchivedTree, cancellationToken);
        return await AuditArchiveCalculationFromSnapshotAsync(snapshot, cancellationToken);
    }

    public async Task<CalculationAuditReport> AuditArchiveCalculationFromSnapshotAsync(
        SteampowerCalculationRunSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        var period = snapshot.Period;
        var cacheKey = SteampowerCacheKeys.GetAudit(period);

        var process = new List<string> { $"Проверка периода {period.Choice} / {period.Date:yyyy-MM-dd}; режим только чтение." };
        var archived = snapshot.ArchiveFound;
        if (!archived)
        {
            process.Add("Архивный снимок отсутствует; для этой проверки загрузка структуры из tree_schema не заменяет архивный baseline.");
            var missing = new CalculationAuditReport(period.Date, period.Choice.ToString(), false, process, []);
            missing = await WriteAuditReportAsync(missing, cancellationToken);
            await calculationCache.StoreAsync(cacheKey, missing, cancellationToken);
            return missing;
        }
        if (!snapshot.MeasurementsLoaded)
            throw new InvalidOperationException("Показания расчётного запуска не загружены для сверки архива.");

        process.Add($"Загружена структура arch_tree_schema: {snapshot.ArchivedWorkspace.Count} строк.");
        var archivedWorkspace = new SteampowerWorkspaceCacheEntry(
            snapshot.ArchivedWorkspace.Select(SteampowerWorkspaceMapper.CloneNode).ToList());
        await calculationCache.StoreAsync(SteampowerCacheKeys.ArchivedWorkspace(period), archivedWorkspace, cancellationToken);
        var reconciliation = archivedWorkspaceRecalculationService.Reconcile(snapshot);
        var pointStateChanges = reconciliation.PointStateChanges;
        var pointStateReport = new PointStateAuditReport(period.Date, period.Choice.ToString(), true, pointStateChanges, DateTime.UtcNow);
        await calculationCache.StoreAsync(SteampowerCacheKeys.PointStateAudit(period), pointStateReport, cancellationToken);
        var pointStateDifferenceCount = pointStateChanges.Count(row => row.IsDifference);
        process.Add("Показания power и граничные energy загружены из источника данных; структура архива не изменялась.");
        process.Add("Пересчитаны значения счётчиков, баланса подстанции, SPP и итоговых строк по правилам расчёта.");
        process.Add($"Сверены показания Energy/Power точек: расхождений {reconciliation.Rows.Count(row => row.IsDifference && row.IsPointPeriodMeasurement)} из {reconciliation.Rows.Count(row => row.IsPointPeriodMeasurement)} полей.");
        await calculationCache.StoreAsync(
            SteampowerCacheKeys.CalculatedWorkspace(period),
            new SteampowerWorkspaceCacheEntry(reconciliation.CalculatedWorkspace),
            cancellationToken);

        var rows = reconciliation.Rows;
        process.Add($"Сверено {rows.Count} значений по счётчикам и расчётным строкам; расхождений: {rows.Count(row => row.IsDifference)}, предупреждений: {rows.Count(row => row.IsWarning)}.");
        process.Add($"Состояние точек: расхождений {pointStateDifferenceCount}, предупреждений {pointStateChanges.Count - pointStateDifferenceCount}.");
        var report = new CalculationAuditReport(period.Date, period.Choice.ToString(), true, process, rows, PointStateChanges: pointStateChanges);
        report = await WriteAuditReportAsync(report, cancellationToken);
        await calculationCache.StoreAsync(cacheKey, report with { PointStateChanges = null }, cancellationToken);
        return report;
    }

    private static async Task<CalculationAuditReport> WriteAuditReportAsync(
        CalculationAuditReport report,
        CancellationToken cancellationToken)
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnergyGate", "Steampower", "audits");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"calculation-{report.PeriodDate:yyyy-MM-dd}-{report.PeriodChoice}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.md");
        var markdown = new StringBuilder();
        markdown.AppendLine($"# Сверка расчёта Steampower за {report.PeriodDate:yyyy-MM}");
        markdown.AppendLine();
        markdown.AppendLine($"- Архив найден: `{report.ArchiveFound}`");
        markdown.AppendLine("- Режим: read-only для MySQL.");
        markdown.AppendLine("- Сравниваются сохранённые в снимке и повторно рассчитанные поля точек учёта, строк баланса, SPP и итогов.");
        markdown.AppendLine("- Разница = пересчитанное значение минус архивное; `∅` обозначает отсутствие значения, а не ноль.");
        markdown.AppendLine();
        markdown.AppendLine("## Этапы");
        foreach (var step in report.Process) markdown.AppendLine($"- {step}");
        markdown.AppendLine();
        markdown.AppendLine("## Поузловая сверка");
        markdown.AppendLine();
        markdown.AppendLine("| ID | Документ | Узел | Поле | Архив | Пересчитано | Разница | Статус |");
        markdown.AppendLine("|---:|---|---|---|---:|---:|---:|---|");
        foreach (var row in report.Rows)
        {
            markdown.AppendLine($"| {row.NodeId} | {row.DocumentType} | {row.NodeName.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ")} | {row.Field} | {SteampowerAuditValueFormatter.FormatAuditValue(row.ArchivedValue)} | {SteampowerAuditValueFormatter.FormatAuditValue(row.RecalculatedValue)} | {SteampowerAuditValueFormatter.FormatAuditValue(row.Difference)} | {row.Status} |");
        }
        await File.WriteAllTextAsync(path, markdown.ToString(), new UTF8Encoding(false), cancellationToken);
        return report with { ReportPath = path };
    }
}
