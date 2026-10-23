using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Common.Enums;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.Services;
public class TimeService : ITimeService
{
    private readonly ILogger<TimeService>? _logger;
    public TimeSpan[] PollIntervals { get; } = [new (0,(int)TimerPolling.PowerFirst,0),new(0, (int)TimerPolling.PowerSecond, 0), new(0, (int)TimerPolling.PowerThird, 0), new(0, (int)TimerPolling.Energy, 0)];
    public event EventHandler<PollTimeArgs> OnTimeTriggered;
    private Timer? _timer;
    public TimeService(ILogger<TimeService>? logger) { _logger = logger; }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        TimeSpan interval = TimeSpan.FromMinutes((int)Intervals.Timered);
        //calculate time to run the first time & delay to set the timer      

        Action action = ()=>
        {
            GetInterval();
            //remove inactive accounts at expected time
            TimeTrigger(null);
            GetInterval();
            _logger?.LogDebug($"{this} TimerStarted:{DateTime.Now}");
            //now schedule it to be called every 15 minutes for future
            // timer repeates call
            _timer = new Timer(TimeTrigger, null, TimeSpan.Zero, interval);
        };

        // no need to await this call here because this task is scheduled to run much much later.
        Task.Run(action);
        _logger?.LogInformation($"{nameof(TimeService)} is starting.");
        
        return Task.CompletedTask;
    }
    private void GetInterval()
    {      
        var curTime = DateTime.Now;
        var nextRunTime = DateTime.Today.AddHours(curTime.Hour).AddMinutes(PollIntervals.Where(x => x.Minutes > curTime.Minute).FirstOrDefault().TotalMinutes);
        if (curTime.Minute >= PollIntervals.Last().TotalMinutes)
        {
            nextRunTime = DateTime.Today.AddHours(curTime.Hour + 1).AddMinutes(PollIntervals.First().TotalMinutes);
        }
        var taskDelay = nextRunTime.Subtract(curTime);
        var t1 = Task.Delay(taskDelay);
        _logger?.LogDebug($"{this} TimeBefore:{DateTime.Now} TaskDelay:{taskDelay}");
        t1.Wait();
        _logger?.LogDebug($"{this} TimeAfter:{DateTime.Now}");
    }
    public Task StopAsync(CancellationToken cancellationToken)
    {

        _timer?.Change(Timeout.Infinite, 0);
        _logger?.LogInformation(
           $"{nameof(TimeService)} is stopping.");
        return Task.CompletedTask;
    }

    private void TimeTrigger(object state)
    {
        var pollDate = DateTime.Now;
        _logger?.LogDebug($"{this} TimePoll:{pollDate}");
        var ruleMinutes = PollIntervals.Where(x => x.Minutes >= pollDate.Minute).FirstOrDefault().Minutes;
        pollDate = new(pollDate.Year, pollDate.Month, pollDate.Day, pollDate.Hour, pollDate.Minute, 0);
        if (ruleMinutes is not 0 && pollDate.Minute - ruleMinutes != 0)
        {
            var newPollDate = new DateTime(pollDate.Year, pollDate.Month, pollDate.Day, pollDate.Hour, ruleMinutes, 0);
            _logger?.LogDebug($"{this} TimePoll:{pollDate} new TimePoll: {newPollDate}");
            pollDate = newPollDate;
        }
        OnTimeTriggered?.Invoke(new object(), new() { PollTime = pollDate });

        _logger?.LogDebug($"{this} TimePoll:{DateTime.Now}");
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
