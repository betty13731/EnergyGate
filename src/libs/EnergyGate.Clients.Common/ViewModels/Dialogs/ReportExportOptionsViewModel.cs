using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Models;

namespace EnergyGate.Clients.Common.ViewModels.Dialogs;

public record ReportProviderOption(ReportProvider Provider, string DisplayName);

public partial class ReportExportOptionsViewModel : DialogViewModelBase
{
    public static IReadOnlyList<ReportProviderOption> Providers { get; } =
    [
        new(ReportProvider.Pdf, "PDF"),
        new(ReportProvider.Excel, "Excel (.xlsx)")
    ];

    public IReadOnlyList<ReportProviderOption> ProviderOptions => Providers;

    [ObservableProperty] private ReportProviderOption selectedProviderOption = Providers[1];

    public ReportExportOptionsViewModel()
    {
        OkButtonText = "ОК";
        WindowWidth = 420;
    }
}
