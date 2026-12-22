using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Command;
using EnergyGate.DeviceFactory.Implementation.Factory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace EnergyGate.Clients.Common.HostBuilderExtensions;
/// <summary>
/// Регистрация фабрик и реализаций команд для DI.
/// </summary>
public static class AddFactoriesHostBuilderExtensions
{  
    /// <summary>
    /// Добавляет фабрики и реализации команд в контейнер хоста.
    /// </summary>
    /// <param name="host">Хост билдер.</param>
    /// <returns>Переданный хост билдер для цепочки вызовов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="host"/> равен null.</exception>
    public static IHostBuilder AddFactories(this IHostBuilder host)
    {
        if (host is null) throw new ArgumentNullException(nameof(host));

        host.ConfigureServices((_, services) => ConfigureFactories(services));
        
        return host;
    }

    /// <summary>
    /// Добавляет фабрики и реализации команд в <see cref="IServiceCollection"/>.
    /// Полезно, если нужно регистрировать сервисы вне хост‑билдера (например в тестах).
    /// </summary>
    /// <param name="services">Коллекция сервисов.</param>
    /// <returns>Переданная коллекция сервисов для цепочки вызовов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="services"/> равен null.</exception>
    public static void ConfigureFactories(this IServiceCollection services)
    {
        if (services is null) throw new ArgumentNullException(nameof(services));

        // Регистрация фабрик (конкретные типы — можно заменить на интерфейсы, если они есть в проекте)
        services.AddScoped<EnergyDeviceFactory>();
        services.AddScoped<AccPointFactory>();
        services.AddScoped<PCommandFactory>();
        services.AddScoped<ConnectFactory>();

        // Регистрация множества реализаций IPCommands.
        // TryAddEnumerable предотвращает повторную регистрацию тех же реализаций при повторном вызове.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPCommands, Mercury201Commands>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPCommands, Mercury230Commands>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPCommands, Mercury234Commands>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IPCommands, SetPschCommands>());
    }
}
