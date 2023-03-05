using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using EnergyGate.Apps.ConsoleClient;
using EnergyGate.Configurations;
using EnergyGate.DeviceFactory.Implementation;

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
         services.AddScoped<IConsoleService, ConsoleService>()
         .AddSingleton<EnergyDeviceFactory>()
         .AddSingleton<Mercury201Commands>()
         .AddSingleton<SetPschCommands>()
         .AddSingleton<Mercury230Commands>(); 
     })     
    .Build();

var console = host.Services.GetRequiredService<IConsoleService>();
console.Run();
