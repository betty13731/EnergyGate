using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace EnergyGate.Clients.Common.Services;

public class DevicesProcessingService : IScopedProcessingService
{
    private readonly IMessenger _messenger;
    private readonly IServiceScopeFactory _factory;
    private readonly ITimeService _timeService;  
 
    private List<IVirtualPort>? _virtualPorts;
    private readonly Stopwatch _stopWatch = new ();
    private readonly PollMode _pollType = PollMode.None;

    private Status _status = Status.Unknown;
    // Cancellation token source linked to DoWorkAsync token to allow event handlers to cancel operations
    private CancellationTokenSource? _linkedCts;

    private readonly ILogger<DevicesProcessingService>? _logger;
    
    public DevicesProcessingService(IServiceScopeFactory factory, ITimeService timeService, 
        IMessenger messenger, ILogger<DevicesProcessingService>? logger)
    {
        _logger = logger;
        _messenger = messenger;
        _timeService = timeService;
        _factory = factory;
       
        _messenger.Register<DeviceItemsRequestMessage>(this, DeviceItemsReply);
    }
    private void DeviceItemsReply(object? sender, DeviceItemsRequestMessage? m)
    {
        var items = new List<DeviceItem>();

        var portsSnapshot = _virtualPorts;
        if (portsSnapshot != null)
        {
            foreach (var port in portsSnapshot)
            {
                items.Add(new DeviceItem
                {
                    Status = port.UnitStatus,
                    Id = port.Id,
                    ParentId = 0,
                    Unit = port.Unit,
                    Description = port.ToString(),
                });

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

        m?.Reply(items.OrderBy(p => p.ParentId));
    }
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
                _logger?.LogInformation($"Device status changed: {device} Message: {device.UnitStatus.Message}");
            }

            var item = new DeviceItem
            {
                Status = device.UnitStatus,
                Id = device.Id,
                Unit = device.Unit,
                ParentId = device.Unit == Unit.Point ? args?.ParentId ?? 0 : 0,
            };

            _messenger.Send(new DeviceItemMessage(item));
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Ошибка в обработчике DeviceStatusChanged");
        }
    }
    private async void OnTimeTriggered(object? s, PollTimeArgs e)
    {
        try
        {
            // Если уже выполняется длительный опрос, отложим запуск следующего
            if (_stopWatch.IsRunning)
            {
                await Task.Delay(1000).ConfigureAwait(false);
                return;
            }

            _stopWatch.Restart();

            await using var asyncScope = _factory.CreateAsyncScope();
            var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

            var ports = _virtualPorts?.Where(p => p.ReqInterval == Intervals.Timered).ToList() ?? new List<IVirtualPort>();
            var token = _linkedCts?.Token ?? CancellationToken.None;

            await pollService.Poll(ports, e.PollTime, Intervals.Timered, token).ContinueWith(d =>
            {
                var pollMessage = $"Start: {e.PollTime:O} Stop: {DateTime.Now:O} Interval: {_stopWatch.Elapsed:hh\\:mm\\:ss}";
                _logger?.LogInformation(pollMessage);
            });
        }
        catch (OperationCanceledException)
        {
            _logger?.LogInformation("OnTimeTriggered cancelled");
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Ошибка в OnTimeTriggered");
        }
        finally
        {
            if (_stopWatch.IsRunning) _stopWatch.Stop();
        }
    }
    public async Task DoWorkAsync(CancellationToken token = default)
    {
        // создаём связанный CTS, чтобы передать его в OnTimeTriggered вызовы
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token);
        _linkedCts = linked;
        try
        {   
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (_status is Status.IsRunning) await Task.Delay(Timeout.Infinite, token);

                    if (_status is Status.Unknown)
                    {
                        _status = await InitializePortsAsync(token);
                        if (_status is not Status.Initialized)
                        {
                            // Если не удалось инициализировать — подождём и попробуем снова
                            await Task.Delay(TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
                            continue;
                        }

                        _messenger.Send(new DevicesProcessingInitMessage());
                    }

                    // Подписываемся на событие один раз
                    _timeService.OnTimeTriggered -= OnTimeTriggered;

                    switch(_pollType)
                    {
                        case PollMode.Mercury201_ZU:
                            {
                                await using var asyncScope = _factory.CreateAsyncScope();
                                var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

                                var portsToPoll = _virtualPorts?.Where(p => p.Family == PortsFamily.USR && p.ReqInterval == Intervals.Cycled).ToList()
                                                  ?? new List<IVirtualPort>();

                                await pollService.Poll(portsToPoll, null, Intervals.Cycled, token);
                            }
                            _status = Status.IsRunning;
                            break;
                        case PollMode.All:
                            {
                                // Для циклического режима можно запускать опрос в DoWorkAsync без таймера
                                _timeService.OnTimeTriggered += OnTimeTriggered;

                                await using var asyncScope = _factory.CreateAsyncScope();
                                var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();

                                var portsToPoll = _virtualPorts?.Where(p => p.Family == PortsFamily.USR && p.ReqInterval == Intervals.Cycled).ToList()
                                                  ?? new List<IVirtualPort>();

                                await pollService.Poll(portsToPoll, null, Intervals.Cycled, token);
                            }
                            _status = Status.IsRunning;
                            break;
                       
                        default:
                            _logger?.LogWarning($"Unknown PollMode: {_pollType}");
                            break;
                    }
                    _status = Status.IsRunning;
                }
                catch (OperationCanceledException)
                {
                    // завершение по токену — корректно выйти из циклов
                    _logger?.LogInformation("DevicesProcessingService stopping by cancellation token");
                    break;
                }
                catch (Exception exception)
                {
                    _logger?.LogError(exception, "Ошибка в DoWorkAsync");
                    // короткая пауза перед новой попыткой, чтобы не спамить в случае постоянных ошибок
                    await Task.Delay(TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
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
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Ошибка при отписке от событий в DevicesProcessingService");
            }

            _linkedCts?.Cancel();
            _linkedCts?.Dispose();
            _linkedCts = null;
            _status = Status.Stopped;
        }
    }   
}