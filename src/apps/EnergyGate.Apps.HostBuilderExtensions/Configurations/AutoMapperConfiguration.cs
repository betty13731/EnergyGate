using AutoMapper;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.Core.BusinessLogic.Mappings;

namespace EnergyGate.Configurations;
public static class AutoMapperConfiguration
{
    public static IServiceCollection ConfigureMapper(this IServiceCollection serviceCollection)
    {
        serviceCollection.AddSingleton<IMapper>(new Mapper(Configuration()));
        return serviceCollection;
    }

    private static MapperConfiguration Configuration()
    {
        var configuration = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<AccPointMappingsProfile>();
            cfg.AddProfile<VirtualPortMappingsProfile>();
            cfg.AddProfile<DevTypeMappingsProfile>();
            cfg.AddProfile<ParamMappingsProfile>();
        });

        try
        {
            configuration.AssertConfigurationIsValid();
        }
        catch (Exception ex)
        { }
        return configuration;
    }
}
