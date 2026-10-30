using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class SteampowerReportServiceRegistrationExtensions
{
    public static IServiceCollection AddSteampowerReportServices(this IServiceCollection services)
    {
        services.AddSingleton<ExcelExportService>();
        services.AddSingleton<ISteampowerReportExportService>(provider => provider.GetRequiredService<ExcelExportService>());
        services.AddSingleton<IReportExporter>(provider => provider.GetRequiredService<ExcelExportService>());
        services.AddSingleton<PdfReportExportService>();
        services.AddSingleton<IReportPdfExportService>(provider => provider.GetRequiredService<PdfReportExportService>());
        services.AddSingleton<IReportExporter>(provider => provider.GetRequiredService<PdfReportExportService>());
        services.AddSingleton<IReportLayoutProvider, ReportLayoutProvider>();
        // Email отправка временно отключена.
        // services.AddSingleton<IReportEmailService, EmailReportService>();
        return services;
    }
}
