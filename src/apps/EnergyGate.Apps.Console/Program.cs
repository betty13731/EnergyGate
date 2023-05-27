using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using EnergyGate.Apps.ConsoleClient;
using EnergyGate.Configurations;
using EnergyGate.DeviceFactory.Implementation.Command;
using EnergyGate.DeviceFactory.Implementation.Factory;
using EnergyGate.Apps.ConsoleClient.Configurations;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Services;

var app = Host.CreateDefaultBuilder()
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
         .AddScoped<IPollService,PollService>()
         .AddScoped<EnergyDeviceFactory>()
         .AddScoped<AccPointFactory>()
         .AddScoped<PCommandFactory>()
         .AddSingleton<IPCommands, Mercury201Commands>()
         .AddSingleton<IPCommands, Mercury230Commands>()
         .AddSingleton<IPCommands, Mercury234Commands>()
         .AddSingleton<IPCommands, SetPschCommands>()
         .AddSingleton<ITimeService,TimeService>()
         .AddHostedService<TimeService>();
     })     
    .Build();

var console = app.Services.GetRequiredService<IConsoleService>();
console.Run();