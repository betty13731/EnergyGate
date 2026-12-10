using System.Globalization;

namespace EnergyGate.Core.BusinessLogic.Services;

internal static class SteampowerAuditValueFormatter
{
    public static string FormatAuditValue(double? value) =>
        value?.ToString("0.########", CultureInfo.InvariantCulture) ?? "∅";
}
