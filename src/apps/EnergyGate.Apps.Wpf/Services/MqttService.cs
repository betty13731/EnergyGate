using MQTTnet.Diagnostics;
using MQTTnet.Server;
using MQTTnet;
using System.Text;
using System.Text.Json;
using MQTTnet.Diagnostics.Logger;
using MQTTnet.Protocol;
namespace EnergyGate.Apps.Wpf.Client.Services;

/// <summary>Перенаправляет диагностические сообщения MQTT в цветной вывод консоли.</summary>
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
/// <summary>Контракт запуска и остановки вспомогательного сервиса.</summary>
public interface IService
{
    void Start();
    void Stop();
}
/// <summary>Запускает MQTT-брокер и публикует тестовые сообщения.</summary>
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

    private async Task DoReceiveAsync(CancellationToken cancelToken)
    {
        var logger = new MqttNetEventLogger();
        MqttNetConsoleLogger.ForwardToConsole(logger);

        var factory = new MqttServerFactory(logger);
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
        await Task.Delay(Timeout.Infinite, cancelToken);
    }
}
//[STAThread]
//public static void Main(string[] args)
//{
//    using IHost host = CreateHostBuilder(args).Build();
//    host.Start();
//    //   var poll = host.Services.GetRequiredService<DevicesService>();
//    //   await StartMqttServer();
//    //    var mqtt = host.Services.GetRequiredService<MqttService>();
//    //   mqtt?.Start();
//    App app = new();
//    app.InitializeComponent();
//    app.MainWindow = host.Services.GetRequiredService<MainWindow>();
//    app.MainWindow.Visibility = Visibility.Visible;
//    app.Run();
//}

//private static async Task StartMqttServer()
//{
//    var logger = new MqttNetEventLogger();
//    MqttNetConsoleLogger.ForwardToConsole(logger);

//    var factory = new MqttFactory(logger);
//    var server = factory.CreateMqttServer(new MqttServerOptionsBuilder().Build());
//    var client = factory.CreateMqttClient();

//    await server.StartAsync();
//}