using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class SteampowerReportServiceRegistrationExtensions
{
    public static IServiceCollection AddSteampowerReportServices(this IServiceCollection services)
    {
        services.AddSingleton<ISteampowerReportExportService, ExcelExportService>();
        services.AddSingleton<IReportPdfExportService, PdfReportExportService>();
        // Email отправка временно отключена.
        // services.AddSingleton<IReportEmailService, EmailReportService>();
        return services;
    }
}
