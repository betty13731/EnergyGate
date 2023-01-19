using System.Drawing;
using H.NotifyIcon.Core;
using System;
using System.IO;
using EnergyGate.EntityFramework;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using EnergyGate.Apps.ConsoleClient;
using EnergyGate.Domen;
using Microsoft.Extensions.Logging;
using Pomelo.EntityFrameworkCore.MySql;

var host = Host.CreateDefaultBuilder()
    .UseContentRoot(Directory.GetCurrentDirectory())
     .ConfigureLogging(logging =>
     {
         // Add any 3rd party loggers like NLog or Serilog
     })
     .ConfigureAppConfiguration(cfg =>
     {
         cfg.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables();
     })
     .ConfigureServices((_, services) =>
     {
         services.AddDbContext<ApplicationContext>(options =>
         {
             options.UseMySql(_.Configuration.GetConnectionString("ApplicationContext"), new MySqlServerVersion(new Version(5, 7, 33)),
                  mysqlOptions =>
                  {
                      mysqlOptions.MaxBatchSize(100);
                      mysqlOptions.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
                      
                  })
             .LogTo(Console.WriteLine, LogLevel.Information)
        .EnableSensitiveDataLogging()
        .EnableDetailedErrors();
         })
         .AddSingleton<IApplicationContext, ApplicationContext>()
         .AddScoped<IConsoleService, ConsoleService>();
     })
    .Build();
var console = host.Services.GetRequiredService<IConsoleService>();
console.Run();
