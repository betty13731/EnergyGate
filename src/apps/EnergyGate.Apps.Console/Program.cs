using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using EnergyGate.Apps.ConsoleClient;
using EnergyGate.Configurations;
using EnergyGate.DeviceFactory.Implementation.Command;
using EnergyGate.DeviceFactory.Implementation.Factory;
using EnergyGate.Apps.ConsoleClient.Configurations;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;

var host = Host.CreateDefaultBuilder()
     .UseContentRoot(Directory.GetCurrentDirectory())    
     .ConfigureAppConfiguration(cfg =>
     {
         cfg.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables();
     })
     .ConfigureServices((_, services) =>
     {
         LogConfiguration.ConfigureLogger(services, _.Configuration);
         DbConfiguration.ConfigureDbContexts(services, _.Configuration);
         AutoMapperConfiguration.ConfigureMapper(services);
         services.AddScoped<IConsoleService, ConsoleService>()
         .AddScoped<EnergyDeviceFactory>()
         .AddScoped<AccPointFactory>()
         .AddScoped<PCommandFactory>()
         .AddSingleton<IPCommands, Mercury201Commands>()
         .AddSingleton<IPCommands, Mercury230Commands>()
         .AddSingleton<IPCommands, SetPschCommands>();
     })     
    .Build();

var console = host.Services.GetRequiredService<IConsoleService>();
console.Run();