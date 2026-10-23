using System.Reflection;
using AutoMapper;
using EnergyGate.Core.BusinessLogic.Mappings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;

public static class AddAutoMapperHostBuilderExtensions
{
    public static IHostBuilder AddAutoMapper(this IHostBuilder host)
    {
        host.ConfigureServices(ConfigureMapper); 
        return host;
    }
    public static void ConfigureMapper(IServiceCollection services)
    {
        // Базовые маркерные типы, содержащие ваши профили
        var baseMarkers = new List<Type>
            {
                typeof(AccPointMappingsProfile),
                typeof(VirtualPortMappingsProfile),
                typeof(DevTypeMappingsProfile),
                typeof(ParamMappingsProfile),
                typeof(ArchMappingsProfile)
            };


        // Получаем уникальные сборки для сканирования; при отсутствии маркеров - fallback на текущую сборку
        var assemblies = baseMarkers
            .Where(t => t != null)
            .Select(t => t.Assembly)
            .Where(a => a != null)
            .Distinct()
            .ToList();

        if (!assemblies.Any())
        {
            assemblies.Add(Assembly.GetExecutingAssembly());
        }

        // Регистрируем AutoMapper и логируем найденные сборки (если доступен ILogger)
        services.AddAutoMapper((sp, cfg) =>
        {
            var loggerFactory = sp.GetService<ILoggerFactory>();
            var logger = loggerFactory?.CreateLogger("AutoMapperSetup");
            logger?.LogDebug("Registering AutoMapper profiles from assemblies: {Assemblies}", assemblies.Select(a => a.FullName));
        }, assemblies.ToArray());

        // Hosted service для валидации конфигурации при старте приложения.
        // Используем TryAddEnumerable чтобы избежать дубликатов при повторном вызове ConfigureServices.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, AutoMapperValidationHostedService>());
    }
    // Hosted service для валидации конфигурации AutoMapper при старте приложения.
    private sealed class AutoMapperValidationHostedService : IHostedService
    {
        private readonly IMapper _mapper;
        private readonly ILogger<AutoMapperValidationHostedService> _logger;

        public AutoMapperValidationHostedService(IMapper mapper, ILogger<AutoMapperValidationHostedService> logger)
        {
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            try
            {
                _mapper.ConfigurationProvider.AssertConfigurationIsValid();
                _logger.LogInformation("AutoMapper configuration validated successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AutoMapper configuration validation failed.");
                // Лучше остановить запуск приложения, чем работать с некорректными маппингами
                throw;
            }

            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
