using CommunityToolkit.Mvvm.ComponentModel;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;

namespace EnergyGate.Clients.Common.ViewModels.Dialogs;

/// <summary>Подпись и формат одного варианта экспорта отчета.</summary>
public record ReportProviderOption(ReportProvider Provider, string DisplayName);

/// <summary>Хранит выбранный пользователем формат экспорта отчета.</summary>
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
