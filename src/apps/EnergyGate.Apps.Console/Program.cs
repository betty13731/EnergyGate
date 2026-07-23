using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using EnergyGate.Clients.Common.HostBuilderExtensions;

using EnergyGate.Apps.Console.Client.Services;
using EnergyGate.Apps.Console.Client.Interfaces;

var app = Host.CreateDefaultBuilder()
     .UseContentRoot(Directory.GetCurrentDirectory())   
     .AddConfiguration()
     .AddLogger()
     .AddDbContext()
     .AddAutoMapper()
     .AddServices()
     .AddFactories()
     .ConfigureServices(services =>
     {
         services.AddScoped<IConsoleService, ConsoleService>();
     })     
    .Build();

var console = app.Services.GetRequiredService<IConsoleService>();
console.Run();