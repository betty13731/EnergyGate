using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.DeviceFactory.Implementation.Connect;
using EnergyGate.DeviceFactory.Implementation.Helper;
using EnergyGate.DeviceFactory.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace EnergyGate.Clients.Common.Services;
/// <summary>Инициализирует устройства и координирует их опрос по выбранному режиму.</summary>
public class
    DevicesProcessingService : IScopedProcessingService
{
    private readonly IMessenger _messenger;
    private readonly IServiceScopeFactory _factory;
    private readonly ITimeService _timeService;
    private readonly IDeviceDataGateway _deviceDataGateway;

    private List<IVirtualPort>? _virtualPorts;
    private readonly Stopwatch _stopWatch = new();
    private PollMode _pollType = PollMode.None;
    public PollMode PollType
    {
        get => _pollType;
        private set
        {
            lock (_sync)
            {
                _pollType = value;
                Message = $"Poll mode changed to: {value}";

                // Cancel ongoing linked operations so they can react quickly
                _linkedCts?.Cancel();

                StatusAMR = Status.Stopped;
            }
        }
    }

    private string _message = string.Empty;
    public string Message
    {
        get => _message;
        private set
        {
            _message = value;
            _logger?.LogInformation(_message);
            _messenger.Send(new ServiceStatusItemMessage(new ServiceStatusItem() { ServiceStatus = StatusAMR, Message = _message, PollType = PollType }));
        }
    }
        
    private Status _statusService = Status.Unknown;
    public Status StatusAMR 
    {
        get =>_statusService;
        private set 
        {
            _statusService = value;
            _message = $"DevicesProcessingService status changed to: {value}";
            _logger?.LogInformation(_message);
            _messenger.Send(new ServiceStatusItemMessage(new ServiceStatusItem() { ServiceStatus = value, Message = Message, PollType = PollType }));
        } 
    }   
  
// Cancellation token source linked to DoWorkAsync token to allow event handlers to cancel operations
    private CancellationTokenSource? _linkedCts;
    private TaskCompletionSource<bool>? _resumeTcs;
    private readonly object _sync = new();
 
    private readonly ILogger<DevicesProcessingService>? _logger;
    
    public DevicesProcessingService(IServiceScopeFactory factory, ITimeService timeService,
       IDeviceDataGateway deviceDataGateway,
       ILogger<DevicesProcessingService>? logger)
    {
        _logger = logger;
        _timeService = timeService;
        _factory = factory;
        _deviceDataGateway = deviceDataGateway;
        _messenger = WeakReferenceMessenger.Default;        
        _messenger.Register<DeviceItemsRequestMessage>(this, DeviceItemsReply);
        _messenger.Register<DatabaseAvailabilityRequestMessage>(this, (_, message) =>
            message.Reply(_deviceDataGateway.CheckDatabaseAvailabilityAsync()));
      
        _messenger.Register<ChangePollModeMessage>(this, (r,m) => PollType = m.Item);
    }
    
    private void DeviceItemsReply(object? sender, DeviceItemsRequestMessage? m)
    {
        // Create a stable snapshot and order by string representation once
        var portsSnapshot = _virtualPorts?
            .Select(p => (Port: p, Desc: p.ToString()))
            .OrderBy(x => x.Desc)
            .ToList();

        var items = new List<DeviceItem>();

        if (portsSnapshot != null)
        {
            foreach (var (port, desc) in portsSnapshot)
            {
                // Add port item
                items.Add(new DeviceItem
                {
                    Status = port.UnitStatus,
                    Id = port.Id,
                    Unit = port.Unit,
                    Description = desc,
                });

                // Add points if any
                if (port.AccPoints != null)
                {
                    items.AddRange(port.AccPoints.Select(point => new DeviceItem
                    {
                        Status = point.UnitStatus,
                        Id = point.Id,
                        ParentId = port.Id,
                        Unit = point.Unit,
                        Description = point.ToString()
                    }));
                }
            }
        }

        m?.Reply(items.OrderBy(p => p.ParentId).ToList());
    }
    /// <summary>Загружает виртуальные порты и подписывается на изменение их статусов.</summary>
    public async Task<Status> InitializePortsAsync(CancellationToken token = default)
    {
        await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
        var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
        var ports = await pollService.GetPorts(PortsFamily.UNKNOWN, token);
       
        if (ports == null || ports.Count == 0) return Status.Unknown;

        // Подписываемся на событие изменения статуса
        foreach (var port in ports)
        {
            port.StatusChanged += DeviceStatusChanged;
        }

        // Присваиваем snapshot один раз (потом можно безопасно читать)
        _virtualPorts = ports;
        return Status.Initialized;
    }
    private void DeviceStatusChanged(object? sender, DeviceStatusChangedEventArgs? args)
    {
        try
        {
            if (sender is not IBaseDevice device) return;

            // Логируем изменения состояния для портов (не точек) структурированно
            if (device.Unit != Unit.Point)
            {
                Message = $"{device} {device.UnitStatus.Message}";
            }

            var item = new DeviceItem
            {
                Status = device.UnitStatus,
                Id = device.Id,
                Unit = device.Unit,
                ParentId = args?.ParentId ?? 0,
            };
        
            _messenger.Send(new DeviceItemMessage(item));
        }
        catch (Exception ex)
        {
            Message = "Ошибка в обработчике DeviceStatusChanged";
        }
    }
    private async void OnTimeTriggered(object? s, PollTimeArgs e)
    {
        try
        {
            // Если уже выполняется длительный опрос, отложим запуск следующего
            if (_stopWatch.IsRunning)
            {
                await Task.Delay(1000);
                return;
            }

            _stopWatch.Restart();

            await using var asyncScope = _factory.CreateAsyncScope();
            var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

            var ports = _virtualPorts?.Where(p => p.ReqInterval == Intervals.Timered).ToList() ?? [];
            var token = _linkedCts?.Token ?? CancellationToken.None;

            await pollService.Poll(ports, e.PollTime, Intervals.Timered, token);
            if (token.IsCancellationRequested)
            {
                Message = "OnTimeTriggered cancelled";
                return;
            }

            Message = $"Start: {e.PollTime} Stop: {DateTime.Now} Interval: {_stopWatch.Elapsed:hh\\:mm\\:ss}";
        }
        catch (OperationCanceledException)
        {
            Message = "OnTimeTriggered cancelled";
        }
        catch (Exception ex)
        {
            Message = "Ошибка в OnTimeTriggered";
        }
        finally
        {
            if (_stopWatch.IsRunning) _stopWatch.Stop();
        }
    }
    private async Task CycledPoll(CancellationToken cancellationToken)
    {
        await using var asyncScope = _factory.CreateAsyncScope();
        var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

        var portsToPoll = _virtualPorts?.Where(p => p.Family == PortsFamily.USR && p.ReqInterval == Intervals.Cycled).ToList()
                                 ?? [];

        await pollService.Poll(portsToPoll, null, Intervals.Cycled, cancellationToken);
    }
    private async Task CycledTest(CancellationToken cancellationToken)
    {
        try
        {
            await using var asyncScope = _factory.CreateAsyncScope();
            var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
            var portsToPoll = _virtualPorts?.Where(p => p.Family == PortsFamily.MOXA && p.Id==4).OrderBy(p => p.Id).ToList()
                                     ?? [];
            await pollService.Poll(portsToPoll, null, Intervals.Cycled, cancellationToken);
            //foreach (var port in portsToPoll)
            //{
            //    if (port.Connect is TcpConnect)
            //    {
            //        var helper = ((TcpConnect)port.Connect).ConnectHelper;
            //        var result = await helper.TryAuthAsync(port.Connect.Options.Tcp);
            //        port.ChangeStatus(result ? Status.Success : Status.Failed, $"Testing port: {port} Result: {result}");
            //    }
            //}
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Ошибка в CycledTest");
            Message = "Ошибка в CycledTest";
        }
    }
    /// <summary>Выполняет цикл инициализации и опроса до отмены или остановки сервиса.</summary>
    public async Task DoWorkAsync(CancellationToken token = default)
    {
        // создаём связанный CTS, чтобы передать его в OnTimeTriggered вызовы
        _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(token);

        try
        {
            while (!token.IsCancellationRequested)
            {              
                try
                {
                    if (StatusAMR == Status.Unknown)
                    {
                        StatusAMR = await InitializePortsAsync(_linkedCts.Token);

                        if (StatusAMR is not Status.Initialized)
                        {
                            // Если не удалось инициализировать — подождём и попробуем снова
                            await Task.Delay(TimeSpan.FromSeconds(10), _linkedCts.Token).ConfigureAwait(false);

                            Message = $"DevicesProcessingService status is {StatusAMR}, attempting initialization...";

                            continue;
                        }                        
                    }
                    if (StatusAMR != Status.Stopped)
                    {
                        Message = $"DevicesProcessingService is {StatusAMR}, waiting for cancellation...";
                        await Task.Delay(Timeout.Infinite, _linkedCts.Token);                      
                    }

                    // Подписываемся на событие один раз
                    _timeService.OnTimeTriggered -= OnTimeTriggered;

                    switch (PollType)
                    {                        
                        case PollMode.Mercury201_ZU:
                            StatusAMR = Status.IsRunning;
                            var mercuryPollToken = _linkedCts.Token;
                            await CycledPoll(mercuryPollToken);
                            if (mercuryPollToken.IsCancellationRequested)
                            {
                                if (token.IsCancellationRequested) break;
                                await ResetAfterCancellationAsync(token);
                                break;
                            }
                            throw new InvalidOperationException("Cycled polling stopped without cancellation.");
                            break;
                        case PollMode.All:
                            
                            _timeService.OnTimeTriggered += OnTimeTriggered;
                            await _timeService.StartAsync(_linkedCts.Token);

                            StatusAMR = Status.IsRunning;
                            var allPollToken = _linkedCts.Token;
                            await CycledPoll(allPollToken);
                            if (allPollToken.IsCancellationRequested)
                            {
                                if (token.IsCancellationRequested) break;
                                await ResetAfterCancellationAsync(token);
                                break;
                            }
                            throw new InvalidOperationException("Cycled polling stopped without cancellation.");
                        case PollMode.Test:

                            StatusAMR = Status.IsRunning;
                            var mercuryPollToken1 = _linkedCts.Token;
                            await CycledTest(mercuryPollToken1);
                            if (mercuryPollToken1.IsCancellationRequested)
                            {
                                if (token.IsCancellationRequested) break;
                                await ResetAfterCancellationAsync(token);
                                break;
                            }
                            throw new InvalidOperationException("Cycled polling stopped without cancellation.");
                            break;
                        default:
                            StatusAMR = Status.Waited;
                            Message = $"Unknown PollMode: {_pollType}";
                            break;
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    Message = "DevicesProcessingService stopping by cancellation token";
                    break;
                }
                catch (OperationCanceledException)
                {
                    await ResetAfterCancellationAsync(token);
                }
                catch (Exception exception)
                {
                    _logger?.LogError(exception, "Ошибка в DoWorkAsync");
                    _timeService.OnTimeTriggered -= OnTimeTriggered;
                    await _timeService.StopAsync(CancellationToken.None);
                    StatusAMR = Status.Stopped;
                    Message = "Ошибка в DoWorkAsync";
                    // короткая пауза перед новой попыткой, чтобы не спамить в случае постоянных ошибок
                    await Task.Delay(TimeSpan.FromSeconds(5), token);
                }
            }
        }
        finally
        {
            // Очистка: отписываемся от событий и отдаем ресурсы
            try
            {
                if (_virtualPorts != null)
                {
                    foreach (var port in _virtualPorts)
                    {
                        port.StatusChanged -= DeviceStatusChanged;
                    }
                }

                _timeService.OnTimeTriggered -= OnTimeTriggered;
                await _timeService.StopAsync(token);
            }
            catch (Exception ex)
            {
                Message = "Ошибка при отписке от событий в DevicesProcessingService";
            }

            _linkedCts?.Cancel();
            _linkedCts?.Dispose();
            _linkedCts = null;
            StatusAMR = Status.Stopped;
        }
    }   

    private async Task ResetAfterCancellationAsync(CancellationToken token)
    {
        _timeService.OnTimeTriggered -= OnTimeTriggered;
        await _timeService.StopAsync(CancellationToken.None);
        _linkedCts?.Dispose();
        _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        StatusAMR = Status.Stopped;
    }
}