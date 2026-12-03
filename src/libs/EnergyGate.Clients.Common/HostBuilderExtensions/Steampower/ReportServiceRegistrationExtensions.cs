using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Abstractions.Interfaces.Steampower;
using EnergyGate.Clients.Common.Services;
using EnergyGate.Clients.Common.Services.Steampower;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.HostBuilderExtensions.Steampower;

public static class ReportServiceRegistrationExtensions
{
    public static IServiceCollection AddSteampowerReportServices(this IServiceCollection services)
    {
        services.AddSingleton<ExcelExportService>();
        services.AddSingleton<IReportExportService>(provider => provider.GetRequiredService<ExcelExportService>());
        services.AddSingleton<IReportExporter>(provider => provider.GetRequiredService<ExcelExportService>());
        services.AddSingleton<PdfReportExportService>();
        services.AddSingleton<IReportPdfExportService>(provider => provider.GetRequiredService<PdfReportExportService>());
        services.AddSingleton<IReportExporter>(provider => provider.GetRequiredService<PdfReportExportService>());
        services.AddSingleton<IReportLayoutProvider, ReportLayoutProvider>();
        return services;
    }
}
