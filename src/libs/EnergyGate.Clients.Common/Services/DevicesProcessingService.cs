using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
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
       ILogger<DevicesProcessingService>? logger)
    {
        _logger = logger;
        _timeService = timeService;
        _factory = factory;
        _messenger = WeakReferenceMessenger.Default;        
        _messenger.Register<DeviceItemsRequestMessage>(this, DeviceItemsReply);
      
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
                    CoordinatesJson = port.CoordinatesJson,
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
    private async void  CycledPoll()
    {
        await using var asyncScope = _factory.CreateAsyncScope();
        var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

        var portsToPoll = _virtualPorts?.Where(p => p.Family == PortsFamily.USR && p.ReqInterval == Intervals.Cycled).ToList()
                                 ?? [];

        await pollService.Poll(portsToPoll, null, Intervals.Cycled, _linkedCts.Token);
    }
    private async void CycledTest()
    {
        await using var asyncScope = _factory.CreateAsyncScope();
        var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

        var portsToPoll = _virtualPorts?.Where(p => p.Family == PortsFamily.MOXA && p.Id == 4).OrderBy(p => p.Id).ToList()
                                 ?? [];

        await pollService.Poll(portsToPoll, null, Intervals.Cycled, _linkedCts.Token);
    }
    /// <summary>Выполняет цикл инициализации и опроса до отмены или остановки сервиса.</summary>
    public async Task DoWorkAsync(CancellationToken token = default)
    {
        // создаём связанный CTS, чтобы передать его в OnTimeTriggered вызовы
        var linked = CancellationTokenSource.CreateLinkedTokenSource(token);
        _linkedCts = linked;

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
                            CycledPoll();                   
                            StatusAMR = Status.IsRunning;
                            break;
                        case PollMode.All:
                            
                            _timeService.OnTimeTriggered += OnTimeTriggered;
                            await _timeService.StartAsync(_linkedCts.Token);

                            CycledPoll();
                            StatusAMR = Status.IsRunning;

                            break;
                        case PollMode.Test:
                         
                            CycledTest();
                            StatusAMR = Status.IsRunning;

                            break;
                        default:
                            StatusAMR = Status.Waited;
                            Message = $"Unknown PollMode: {_pollType}";
                            break;
                    }
                }
                catch (AggregateException exception)
                {
                    Message = "Ошибка в DoWorkAsync";
                    // короткая пауза перед новой попыткой, чтобы не спамить в случае постоянных ошибок
                    await Task.Delay(TimeSpan.FromSeconds(5), token);

                }
                catch (Exception exception)
                {
                    if (exception is OperationCanceledException)
                    {
                        if (token.IsCancellationRequested)
                        {
                            // завершение по токену — корректно выйти из циклов
                            Message = "DevicesProcessingService stopping by cancellation token";
                            break;
                        }
                        
                        try
                        {
                            _timeService.OnTimeTriggered -= OnTimeTriggered;
                            await _timeService.StopAsync(_linkedCts.Token);
                            _linkedCts?.Dispose();
                            linked = CancellationTokenSource.CreateLinkedTokenSource(token);
                            _linkedCts = linked;
                        }
                        catch (ObjectDisposedException) { }
                    }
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
}