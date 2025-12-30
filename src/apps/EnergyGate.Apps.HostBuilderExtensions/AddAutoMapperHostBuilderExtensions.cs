using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.Core.BusinessLogic.Mappings;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Apps.HostBuilderExtensions;

public static class AddAutoMapperHostBuilderExtensions
{
    public static IHostBuilder AddAutoMapper(this IHostBuilder host)
    {
        host.ConfigureServices((context,services) =>
        {
            var factory = (ILoggerFactory)services
         .Last(s => s.ServiceType == typeof(ILoggerFactory))
         .ImplementationInstance;

            services.AddSingleton<IMapper>(new Mapper(Configuration(factory)));
        });

        return host;
    }
    private static MapperConfiguration Configuration(ILoggerFactory loggerFactory)
    {
        var configuration = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<AccPointMappingsProfile>();
            cfg.AddProfile<VirtualPortMappingsProfile>();
            cfg.AddProfile<DevTypeMappingsProfile>();
            cfg.AddProfile<ParamMappingsProfile>();
        }, new LoggerFactory() );

        try
        {
            configuration.AssertConfigurationIsValid();
        }
        catch (Exception ex)
        { }
        return configuration;
    }
}
