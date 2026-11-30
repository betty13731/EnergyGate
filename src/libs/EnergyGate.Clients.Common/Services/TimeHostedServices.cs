using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.Services;
public class TimeService : ITimeService
{
    private static readonly IReadOnlyList<TimeSpan> PollIntervals = Array.AsReadOnly(new[]
    {
        TimeSpan.FromMinutes((int)TimerPolling.PowerFirst),
        TimeSpan.FromMinutes((int)TimerPolling.PowerSecond),
        TimeSpan.FromMinutes((int)TimerPolling.PowerThird),
        TimeSpan.FromMinutes((int)TimerPolling.Energy)
    });

    private readonly ILogger<TimeService>? _logger;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _lifecycleGate = new(1, 1);
    private CancellationTokenSource? _scheduleCancellation;
    private Task? _scheduleTask;
    public event EventHandler<PollTimeArgs>? OnTimeTriggered;
    public TimeService(ILogger<TimeService>? logger, TimeProvider? timeProvider = null)
    {
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        await _lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            if (_scheduleTask is { IsCompleted: false } && _scheduleCancellation is { IsCancellationRequested: false })
                return;

            if (_scheduleTask is not null)
                await _scheduleTask.WaitAsync(cancellationToken);
            _scheduleCancellation?.Dispose();
            _scheduleCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _scheduleTask = RunScheduleAsync(_scheduleCancellation.Token);
            _logger?.LogInformation("{Service} is starting.", nameof(TimeService));
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _lifecycleGate.WaitAsync(cancellationToken);
        try
        {
            if (_scheduleCancellation is null)
                return;

            _scheduleCancellation.Cancel();
            try
            {
                if (_scheduleTask is not null)
                    await _scheduleTask;
            }
            finally
            {
                _scheduleCancellation.Dispose();
                _scheduleCancellation = null;
                _scheduleTask = null;
            }
            _logger?.LogInformation("{Service} is stopping.", nameof(TimeService));
        }
        finally
        {
            _lifecycleGate.Release();
        }
    }

    private async Task RunScheduleAsync(CancellationToken token)
    {
        DateTime? previousTime = null;
        DateTime? next = null;
        DateTime? lastDispatched = null;
        while (!token.IsCancellationRequested)
        {
            try
            {
                var now = _timeProvider.GetLocalNow().DateTime;
                if (next is null)
                    next = GetNextPollTime(now);
                else if (now < previousTime)
                {
                    _logger?.LogWarning("Системное время переведено назад с {PreviousTime} на {CurrentTime}.", previousTime, now);
                    next = GetNextPollTime(lastDispatched is not null && lastDispatched > now ? lastDispatched.Value : now);
                }
                previousTime = now;
                var delay = next.Value - now;
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay < TimeSpan.FromSeconds(5) ? delay : TimeSpan.FromSeconds(5), _timeProvider, token);
                    continue;
                }

                var latest = GetLatestPollTime(now);
                if (latest > next.Value)
                    _logger?.LogWarning("Из-за задержки таймера пропущены интервалы начиная с {First}; будет обработан {Latest}.", next, latest);

                lastDispatched = latest;
                next = GetNextPollTime(latest);
                var handlers = OnTimeTriggered;
                if (handlers is not null)
                {
                    foreach (EventHandler<PollTimeArgs> handler in handlers.GetInvocationList())
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            handler(this, new PollTimeArgs { PollTime = latest });
                        }
                        catch (Exception exception)
                        {
                            _logger?.LogError(exception, "Ошибка обработчика опроса {PollTime}.", latest);
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger?.LogError(exception, "Ошибка таймера опроса; повторная попытка через 5 секунд.");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), _timeProvider, token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private DateTime GetNextPollTime(DateTime now)
    {
        var hour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);
        var next = PollIntervals.Select(hour.Add).FirstOrDefault(time => time > now);
        return next == default ? hour.AddHours(1).Add(PollIntervals[0]) : next;
    }

    private DateTime GetLatestPollTime(DateTime now)
    {
        var hour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0);
        var latest = PollIntervals.Select(hour.Add).LastOrDefault(time => time <= now);
        return latest == default ? hour.AddHours(-1).Add(PollIntervals[^1]) : latest;
    }
}
public class PeriodicHostedService : BackgroundService
{
    private readonly TimeSpan _period = TimeSpan.FromSeconds(5);
    private readonly ILogger<PeriodicHostedService>? _logger;
    private int _executionCount = 0;
    public bool IsEnabled { get; set; } = true;
    public event Action<DateTime> OnTimeTriggered;
    public PeriodicHostedService(
        ILogger<PeriodicHostedService>? logger = null)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // ExecuteAsync is executed once and we have to take care of a mechanism ourselves that is kept during operation.
        // To do this, we can use a Periodic Timer, which, unlike other timers, does not block resources.
        // But instead, WaitForNextTickAsync provides a mechanism that blocks a task and can thus be used in a While loop.
        using PeriodicTimer timer = new PeriodicTimer(_period);

        // When ASP.NET Core is intentionally shut down, the background service receives information
        // via the stopping token that it has been canceled.
        // We check the cancellation to avoid blocking the application shutdown.
        while (
            !stoppingToken.IsCancellationRequested &&
            await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                if (IsEnabled)
                {
                    // We cannot use the default dependency injection behavior, because ExecuteAsync is
                    // a long-running method while the background service is running.
                    // To prevent open resources and instances, only create the services and other references on a run

                    // Create scope, so we get request services
                    //await using AsyncServiceScope asyncScope = _factory.CreateAsyncScope();

                    //// Get service from scope
                    //SampleService sampleService = asyncScope.ServiceProvider.GetRequiredService<SampleService>();
                    //await sampleService.DoSomethingAsync();
                    OnTimeTriggered?.Invoke(DateTime.Now);
                    // Sample count increment
                    _executionCount++;
                    _logger?.LogInformation(
                        $"Executed PeriodicHostedService - Count: {_executionCount}");
                }
                else
                {
                    _logger?.LogInformation(
                        "Skipped PeriodicHostedService");
                }
            }
            catch (Exception ex)
            {
                _logger?.LogInformation(
                    $"Failed to execute PeriodicHostedService with exception message {ex.Message}. Good luck next round!");
            }
        }
    }
    public Task StopAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine("Stop Service");
        return Task.CompletedTask;
    }
}
