using System.Windows;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using EnergyGate.Apps.HostBuilderExtensions;
using EnergyGate.Apps.Wpf.HostBuilderExtensions;
using EnergyGate.Apps.CommunityWpfClient.Services;
using H.NotifyIcon;

using Microsoft.Extensions.Hosting;

namespace EnergyGate.Apps.CommunityWpfClient;

public partial class App : Application
{
    private TaskbarIcon? notifyIcon;
    private readonly IHost _host;

    public App()
    {
        _host = CreateHostBuilder().Build();
       // Default.ConfigureServices(_host.Services);
    }

    public static IHostBuilder CreateHostBuilder(string[] args = null)
    {
        return Host.CreateDefaultBuilder(args)
             .AddConfiguration()
             .AddLogger()
             .AddDbContext()
             .AddAutoMapper()
             .AddServices()
               .ConfigureServices(services =>
               {
                   services.AddHostedService<ScopedBackgroundService>()
                   .AddSingleton<IMessenger>(StrongReferenceMessenger.Default)
                   .AddScoped<IScopedProcessingService, DevicesProcessingService>();
               })
             .AddFactories()           
            .AddViewModels()
            .AddViews();
    }
    protected override void OnStartup(StartupEventArgs e)
    {
        _host.Start();

        MainWindow = _host.Services.GetRequiredService<MainWindow>();
        MainWindow.Show();

     
        //create the notifyicon (it's a resource declared in NotifyIconResources.xaml
     //   notifyIcon = (TaskbarIcon)FindResource("NotifyIcon");
     //   notifyIcon.ForceCreate(true);
        base.OnStartup(e);
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        await _host.StopAsync();
        _host.Dispose();
        notifyIcon?.Dispose();
        base.OnExit(e);
    }       
}    

