using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Messaging;
using MaterialDesignThemes.Wpf;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using MQTTnet.Server;
using Microsoft.Extensions.Options;
using MQTTnet.Client;
using MQTTnet;
using MQTTnet.Diagnostics;
using MQTTnet.Internal;
using MQTTnet.Protocol;
using MQTTnet.AspNetCore;
using System.Text;
using Microsoft.AspNetCore.Builder.Extensions;
using System.Net.Sockets;
using System.Net;
using Microsoft.AspNetCore.Hosting.Server;
using System.Runtime.Versioning;
using EnergyGate.Apps.CommunityWpfClient.ViewModels;
using System.Text.Json;
using EnergyGate.Configurations;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Services;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Implementation.Command;
using EnergyGate.DeviceFactory.Implementation.Factory;
using EnergyGate.DeviceFactory.Services;
using EnergyGate.Apps.CommunityWpfClient.Services;

namespace EnergyGate.Apps.CommunityWpfClient;

public static class MqttNetConsoleLogger
{
    static readonly object _lock = new object();

    public static void ForwardToConsole(MqttNetEventLogger logger)
    {
        if (logger == null) throw new ArgumentNullException(nameof(logger));

        logger.LogMessagePublished -= PrintToConsole;
        logger.LogMessagePublished += PrintToConsole;
    }

    public static void PrintToConsole(string message, ConsoleColor color)
    {
        lock (_lock)
        {
            var backupColor = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.Write(message);
            Console.ForegroundColor = backupColor;
        }
    }

    static void PrintToConsole(object sender, MqttNetLogMessagePublishedEventArgs e)
    {
        var output = new StringBuilder();
        output.AppendLine($">> [{e.LogMessage.Timestamp:O}] [{e.LogMessage.ThreadId}] [{e.LogMessage.Source}] [{e.LogMessage.Level}]: {e.LogMessage.Message}");
        if (e.LogMessage.Exception != null)
        {
            output.AppendLine(e.LogMessage.Exception.ToString());
        }

        var color = ConsoleColor.Red;
        switch (e.LogMessage.Level)
        {
            case MqttNetLogLevel.Error:
                color = ConsoleColor.Red;
                break;
            case MqttNetLogLevel.Warning:
                color = ConsoleColor.Yellow;
                break;
            case MqttNetLogLevel.Info:
                color = ConsoleColor.Green;
                break;
            case MqttNetLogLevel.Verbose:
                color = ConsoleColor.Gray;
                break;
        }

        PrintToConsole(output.ToString(), color);
    }
}
public interface IService
{
    void Start();
    void Stop();
}
public class MqttService : IService
{
    private CancellationTokenSource? wtoken;
    private MqttServer? _mqttServer;
    public MqttService() { }
    public async void Start()
    {
        wtoken = new CancellationTokenSource();
        await DoReceiveAsync(wtoken.Token);
    }

    public void Stop()
    {
        using (wtoken)
        {
            wtoken?.Cancel();
        }
        wtoken = null;
    }

    private async Task DoReceiveAsync( CancellationToken cancelToken)
    {
        var logger = new MqttNetEventLogger();
        MqttNetConsoleLogger.ForwardToConsole(logger);
     
        var factory = new MqttFactory(logger);
        _mqttServer = factory.CreateMqttServer(new MqttServerOptionsBuilder().WithDefaultEndpoint().Build());
        _mqttServer.StartedAsync += args =>
        {
            _ = Task.Run(async () =>
            {
                var mqttApplicationMessage = new MqttApplicationMessageBuilder()
                    .WithPayload(JsonSerializer.Serialize(new { message = "Hi Mqtt", sent = DateTime.UtcNow }))
                    .WithTopic("$SYS/broker/uptime")
                    .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.ExactlyOnce)
                   //.WithRetainFlag(true)
                   ;

                while (true)
                {
                    try
                    {
                        
                        await _mqttServer.InjectApplicationMessage(new InjectedMqttApplicationMessage(mqttApplicationMessage.Build())
                        {
                            SenderClientId = "server"
                        });
                        mqttApplicationMessage.WithPayload(JsonSerializer.Serialize(new { message = "Hi Mqtt", sent = DateTime.UtcNow }));
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine(e);
                    }
                    finally
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1));
                    }
                }
            });

            return Task.CompletedTask;
        };
        _mqttServer.ClientConnectedAsync += args =>
        {
            var clients = _mqttServer.GetClientsAsync().Result;
            Console.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + $">>>客户端'{args.ClientId}'已成功连接！当前客户端连接数：{clients?.Count}个。");
            return Task.CompletedTask;
        };
        await _mqttServer.StartAsync();
        await Task.Delay(Timeout.Infinite,cancelToken);
    }
}
public partial class App : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        using IHost host = CreateHostBuilder(args).Build();
        host.Start();
     //   var poll = host.Services.GetRequiredService<DevicesService>();
        //   await StartMqttServer();
        var mqtt = host.Services.GetRequiredService<MqttService>();
        mqtt?.Start();
        App app = new();
        app.InitializeComponent();
        app.MainWindow = host.Services.GetRequiredService<MainWindow>();
        app.MainWindow.Visibility = Visibility.Visible;
        app.Run();
    }
   
    //private static async Task StartMqttServer()
    //{
    //    var logger = new MqttNetEventLogger();
    //    MqttNetConsoleLogger.ForwardToConsole(logger);

    //    var factory = new MqttFactory(logger);
    //    var server = factory.CreateMqttServer(new MqttServerOptionsBuilder().Build());
    //    var client = factory.CreateMqttClient();

    //    await server.StartAsync();
    //}
    public static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureAppConfiguration((hostBuilderContext, configurationBuilder)
            => configurationBuilder.AddUserSecrets(typeof(App).Assembly))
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
            services
             .AddSingleton<IMessenger>(StrongReferenceMessenger.Default)
             .AddSingleton<IHostedService,DevicesService>()
             .AddHostedService<DevicesService>()
            .AddScoped<IPollService, PollService>()
            .AddScoped<EnergyDeviceFactory>()
            .AddScoped<AccPointFactory>()
            .AddScoped<PCommandFactory>()
            .AddSingleton<IPCommands, Mercury201Commands>()
            .AddSingleton<IPCommands, Mercury230Commands>()
            .AddSingleton<IPCommands, Mercury234Commands>()
            .AddSingleton<IPCommands, SetPschCommands>()
            .AddSingleton<ITimeService, TimeService>()
            .AddHostedService<TimeService>()
            .AddSingleton<MainWindow>()
            .AddSingleton<MainWindowViewModel>()
           
            .AddSingleton<MqttService>()
            .AddSingleton<IService, MqttService>(provider => provider.GetRequiredService<MqttService>())
            .AddSingleton(_ => Current.Dispatcher)
            .AddTransient<ISnackbarMessageQueue>(provider =>
            {
                Dispatcher dispatcher = provider.GetRequiredService<Dispatcher>();
                return new SnackbarMessageQueue(TimeSpan.FromSeconds(3.0), dispatcher);
            });
        });
}