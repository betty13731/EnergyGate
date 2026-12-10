using EnergyGate.Core.BusinessLogic.Steampower;

namespace EnergyGate.Core.BusinessLogic.Services;

/// <summary>
/// Единый источник имён категорий кэша Steampower: версии хранятся здесь один раз,
/// чтобы запись (workspace/precheck/snapshot/audit) и чтение использовали один и тот же ключ.
/// </summary>
internal static class SteampowerCacheKeys
{
    private const string CurrentTreeWorkspaceDataType = "current-tree-workspace-v2";
    private const string ArchivedWorkspaceDataType = "archived-workspace-v5";
    private const string CalculatedWorkspaceDataType = "calculated-workspace-v5";
    private const string DailyMeasurementsDataType = "daily-v2";
    private const string PointStateAuditDataType = "point-state-audit";
    private const string AuditDataType = "audit-v2";

    public static string Get(string dataType, ReportPeriod period) =>
        $"{dataType}:{period.Choice}:{period.Date:yyyy-MM-dd}";

    public static string GetAudit(ReportPeriod period) => Get(AuditDataType, period);

    public static string CurrentTreeWorkspace(ReportPeriod period) => Get(CurrentTreeWorkspaceDataType, period);

    public static string ArchivedWorkspace(ReportPeriod period) => Get(ArchivedWorkspaceDataType, period);

    public static string CalculatedWorkspace(ReportPeriod period) => Get(CalculatedWorkspaceDataType, period);

    public static string DailyMeasurements(ReportPeriod period) => Get(DailyMeasurementsDataType, period);

    public static string PointStateAudit(ReportPeriod period) => Get(PointStateAuditDataType, period);
}