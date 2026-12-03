using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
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
    private readonly IDataGateway _dataGateway;
    private readonly SemaphoreSlim _databaseAvailabilityGate = new(1, 1);
    private readonly SemaphoreSlim _manualInitializationSignal = new(0, 1);

    private List<IVirtualPort>? _virtualPorts;
    private string _initializationMessage = string.Empty;
    private bool _canForceLoadPorts;
    private bool _isInitializing;
    private bool _timedPollingEnabled;
    private CancellationToken _timedPollingToken;
    private EventHandler<PollTimeArgs>? _timedPollingHandler;
    private readonly NonQueuingTaskGate _timedPollGate = new();
    private Task _cancellationTask = Task.CompletedTask;
    private PollMode _pollType = PollMode.None;
    public PollMode PollType
    {
        get { lock (_sync) return _pollType; }
        private set
        {
            bool isInitializing;
            bool waitingForInitialization;
            lock (_sync)
            {
                if (_pollType == value)
                    return;
                isInitializing = _isInitializing;
                waitingForInitialization = !isInitializing && _canForceLoadPorts;
                if (!isInitializing)
                {
                    _pollType = value;
                    if (!waitingForInitialization)
                        RequestCancellationLocked();
                }
            }

            if (isInitializing)
            {
                Message = "Режим опроса нельзя изменить во время инициализации портов.";
                return;
            }

            Message = $"Poll mode changed to: {value}";
            if (!waitingForInitialization)
                StatusAMR = Status.Stopped;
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
            _messenger.Send(new ServiceStatusItemMessage(new ServiceStatusItem() { ServiceStatus = StatusAMR, Message = _message, PollType = PollType, CanForceLoadPorts = _canForceLoadPorts, CanChangePollMode = !_isInitializing }));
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
            _messenger.Send(new ServiceStatusItemMessage(new ServiceStatusItem() { ServiceStatus = value, Message = Message, PollType = PollType, CanForceLoadPorts = _canForceLoadPorts, CanChangePollMode = !_isInitializing }));
        } 
    }   
  
// Cancellation token source linked to DoWorkAsync token to allow event handlers to cancel operations
    private CancellationTokenSource? _linkedCts;
    private readonly object _sync = new();
    private bool _workStarted;

    private readonly ILogger<DevicesProcessingService>? _logger;
    
    public DevicesProcessingService(IServiceScopeFactory factory, ITimeService timeService,
       IDataGateway dataGateway,
       ILogger<DevicesProcessingService>? logger)
    {
        _logger = logger;
        _timeService = timeService;
        _factory = factory;
        _dataGateway = dataGateway;
        _messenger = WeakReferenceMessenger.Default;        
        _messenger.Register<DeviceItemsRequestMessage>(this, DeviceItemsReply);
        _messenger.Register<DatabaseAvailabilityRequestMessage>(this, DatabaseAvailabilityReply);

        _messenger.Register<ChangePollModeMessage>(this, (r,m) => PollType = m.Item);
        _messenger.Register<ForceLoadPortsMessage>(this, ForceLoadPortsReply);
    }

    private void ForceLoadPortsReply(object sender, ForceLoadPortsMessage message)
    {
        lock (_sync)
        {
            if (!_canForceLoadPorts || _manualInitializationSignal.CurrentCount > 0)
                return;

            _canForceLoadPorts = false;
            _isInitializing = true;
            _manualInitializationSignal.Release();
        }

        Message = "Запущена принудительная загрузка портов.";
    }

    private async Task<DatabaseAvailabilityDto> CheckDbAvailabilityAsync(CancellationToken token = default)
    {
        await _databaseAvailabilityGate.WaitAsync(token);
        try
        {
            DatabaseAvailabilityDto database;
            try
            {
                database = (await _dataGateway.CheckDatabaseAvailabilityAsync(
                    DatabaseAvailabilityScope.Primary, token)).Single();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger?.LogError(exception, "Не удалось проверить доступность основной базы данных.");
                database = new DatabaseAvailabilityDto
                {
                    Name = "Основная БД",
                    ConnectionStatus = new ObjectStatus { ObjStatus = Status.Failed, Message = exception.Message },
                    CheckedAt = DateTime.Now
                };
            }

            _messenger.Send(new DatabaseAvailabilityChangedMessage(database));
            return database;
        }
        finally
        {
            _databaseAvailabilityGate.Release();
        }
    }

    private void DatabaseAvailabilityReply(object sender, DatabaseAvailabilityRequestMessage message)
    {
        message.Reply(CompleteDatabaseAvailabilityRequestAsync());
    }

    private async Task<bool> CompleteDatabaseAvailabilityRequestAsync()
    {
        await CheckDbAvailabilityAsync();
        return true;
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
        lock (_sync)
            _isInitializing = true;

        Message = "Инициализация портов опроса...";
        try
        {
            var database = await CheckDbAvailabilityAsync(token);
            if (!database.IsConnectionAvailable)
            {
                _initializationMessage = $"Опрос ожидает подключения: {database.Name} ({database.Endpoint}): {database.ConnectionStatusText}.";
                return Status.Waited;
            }

            await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();
            var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
            var ports = await pollService.GetPorts(PortsFamily.UNKNOWN, token);
            if (ports.Count == 0)
            {
                _initializationMessage = "Опрос ожидает инициализации: порты не найдены.";
                return Status.Waited;
            }

            // Подписываемся на событие изменения статуса
            foreach (var port in ports)
            {
                port.StatusChanged += DeviceStatusChanged;
            }

            // Присваиваем snapshot один раз (потом можно безопасно читать)
            _virtualPorts = ports;
            return Status.Initialized;
        }
        finally
        {
            lock (_sync)
                _isInitializing = false;
        }
    }

    private async Task WaitForForceLoadPortsAsync(CancellationToken token)
    {
        lock (_sync)
            _canForceLoadPorts = true;

        StatusAMR = Status.Waited;
        Message = $"{_initializationMessage} Нажмите «Принудительно загрузить порты», чтобы запустить инициализацию.";

        try
        {
            await _manualInitializationSignal.WaitAsync(token);
        }
        finally
        {
            lock (_sync)
                _canForceLoadPorts = false;
        }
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
    private void OnTimeTriggered(PollTimeArgs e, CancellationToken scheduledToken)
    {
        bool started;
        CancellationToken token;
        lock (_sync)
        {
            if (!_timedPollingEnabled || _timedPollingToken != scheduledToken || scheduledToken.IsCancellationRequested)
                return;

            token = _timedPollingToken;
            started = _timedPollGate.TryStart(() => RunTimedPollAsync(e.PollTime, token));
        }

        if (!started)
            _logger?.LogWarning("Опрос по расписанию {PollTime} пропущен: предыдущий опрос ещё выполняется.", e.PollTime);
    }

    private async Task RunTimedPollAsync(DateTime pollTime, CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            token.ThrowIfCancellationRequested();
            _logger?.LogInformation("Начат опрос по расписанию {PollTime}.", pollTime);
            await using var asyncScope = _factory.CreateAsyncScope();
            var pollService = asyncScope.ServiceProvider.GetRequiredService<IPollService>();
            var ports = _virtualPorts?.Where(p => p.ReqInterval == Intervals.Timered).ToList() ?? [];

            await pollService.Poll(ports, pollTime, Intervals.Timered, token);
            token.ThrowIfCancellationRequested();
            Message = $"Start: {pollTime} Stop: {DateTime.Now} Interval: {stopwatch.Elapsed:hh\\:mm\\:ss}";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            Message = $"Опрос по расписанию {pollTime} отменён.";
        }
        catch (Exception exception)
        {
            _logger?.LogError(exception, "Ошибка опроса по расписанию {PollTime}.", pollTime);
            Message = $"Ошибка опроса по расписанию {pollTime}: {exception.Message}";
        }
    }

    private void RequestCancellationLocked()
    {
        if (_linkedCts is not null && !_linkedCts.IsCancellationRequested)
            _cancellationTask = _linkedCts.CancelAsync();
    }

    private async Task StopTimedPollingAsync()
    {
        Task activePoll;
        Task cancellation;
        EventHandler<PollTimeArgs>? handler;
        lock (_sync)
        {
            _timedPollingEnabled = false;
            handler = _timedPollingHandler;
            _timedPollingHandler = null;
            RequestCancellationLocked();
            cancellation = _cancellationTask;
            activePoll = _timedPollGate.ActiveTask;
        }

        if (handler is not null)
            _timeService.OnTimeTriggered -= handler;
        try
        {
            await _timeService.StopAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger?.LogError(exception, "Ошибка остановки таймера опроса.");
        }
        try
        {
            await cancellation;
        }
        catch (Exception exception)
        {
            _logger?.LogError(exception, "Ошибка обработчика отмены опроса.");
        }
        await activePoll;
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
            var portsToPoll = _virtualPorts?.Where(p => p.Id == 23).ToList()
                                     ?? [];
            await pollService.Poll(portsToPoll, null, Intervals.Cycled, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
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
        lock (_sync)
        {
            if (_workStarted)
                throw new InvalidOperationException("DevicesProcessingService is already running.");
            _workStarted = true;
            _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        }

        try
        {
            while (!token.IsCancellationRequested)
            {              
                try
                {
                    if (_virtualPorts is null)
                    {
                        try
                        {
                            StatusAMR = await InitializePortsAsync(_linkedCts.Token);
                        }
                        catch (OperationCanceledException) when (_linkedCts.IsCancellationRequested)
                        {
                            throw;
                        }
                        catch (Exception exception)
                        {
                            _logger?.LogError(exception, "Не удалось инициализировать порты опроса.");
                            _initializationMessage = $"Ошибка инициализации портов: {exception.Message}.";
                            StatusAMR = Status.Waited;
                        }

                        if (StatusAMR != Status.Initialized)
                        {
                            await WaitForForceLoadPortsAsync(_linkedCts.Token);
                            continue;
                        }

                        if (PollType != PollMode.None)
                            StatusAMR = Status.Stopped;
                    }
                    if (StatusAMR != Status.Stopped)
                    {
                        Message = $"DevicesProcessingService is {StatusAMR}, waiting for cancellation...";
                        await Task.Delay(Timeout.Infinite, _linkedCts.Token);
                    }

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
                        case PollMode.All:
                            CancellationToken allPollToken;
                            lock (_sync)
                            {
                                allPollToken = _linkedCts.Token;
                                _timedPollingToken = allPollToken;
                                _timedPollingEnabled = !allPollToken.IsCancellationRequested && _pollType == PollMode.All;
                                if (_timedPollingEnabled)
                                {
                                    _timedPollingHandler = (_, args) => OnTimeTriggered(args, allPollToken);
                                    _timeService.OnTimeTriggered += _timedPollingHandler;
                                }
                            }
                            allPollToken.ThrowIfCancellationRequested();
                            await _timeService.StartAsync(allPollToken);

                            StatusAMR = Status.IsRunning;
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
                        default:
                            StatusAMR = Status.Waited;
                            Message = $"Unknown PollMode: {PollType}";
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
                    await ResetAfterCancellationAsync(token);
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

                await StopTimedPollingAsync();
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Ошибка остановки таймерного опроса.");
                Message = "Ошибка при остановке таймерного опроса в DevicesProcessingService";
            }

            lock (_sync)
            {
                _canForceLoadPorts = false;
                _isInitializing = false;
                while (_manualInitializationSignal.Wait(0)) { }
                _linkedCts?.Dispose();
                _linkedCts = null;
                _workStarted = false;
            }
            StatusAMR = Status.Stopped;
        }
    }   

    private async Task ResetAfterCancellationAsync(CancellationToken token)
    {
        await StopTimedPollingAsync();
        lock (_sync)
        {
            _canForceLoadPorts = false;
            _isInitializing = false;
            while (_manualInitializationSignal.Wait(0)) { }
            _linkedCts?.Dispose();
            _linkedCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            _cancellationTask = Task.CompletedTask;
        }
        StatusAMR = Status.Stopped;
    }
}