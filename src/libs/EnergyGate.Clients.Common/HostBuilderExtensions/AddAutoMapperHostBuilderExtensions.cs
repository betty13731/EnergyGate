using EnergyGate.Core.BusinessLogic.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class AddAutoMapperHostBuilderExtensions
{
    public static IHostBuilder AddAutoMapper(this IHostBuilder host)
    {
        host.ConfigureServices((_, services) => ConfigureMapper(services));
        return host;
    }
    public static void ConfigureMapper(IServiceCollection services)
    {
        services.AddEnergyGateAutoMapper();
    }
}
