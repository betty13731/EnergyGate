using EnergyGate.Core.BusinessLogic.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Core.BusinessLogic.Services;
public class TimeService : ITimeService
{
    public event Action<DateTime> OnTimeTriggered;
    private Timer? _timer;
    public TimeService() { }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        TimeSpan interval = TimeSpan.FromMinutes(15);
        //calculate time to run the first time & delay to set the timer      

        Action action = ()=>
        {
            var firstInterval = GetInterval();
            var t1 = Task.Delay(firstInterval);
            Console.WriteLine($"{this} TimeBefore:{DateTime.Now} TaskDelay:{firstInterval}");
            t1.Wait();
            Console.WriteLine($"{this} TimeAfter:{DateTime.Now}");
            //remove inactive accounts at expected time
            TimeTrigger(null);
            firstInterval = GetInterval();
            t1 = Task.Delay(firstInterval);
            Console.WriteLine($"{this} TimeBefore:{DateTime.Now} TaskDelay:{firstInterval}");
            t1.Wait();
            Console.WriteLine($"{this} TimeAfter:{DateTime.Now}");
            //now schedule it to be called every 15 minutes for future
            // timer repeates call
            _timer = new Timer(
                TimeTrigger,
                null,
                TimeSpan.Zero,
                interval
            );
        };

        // no need to await this call here because this task is scheduled to run much much later.
        Task.Run(action);
        return Task.CompletedTask;
    }
    private TimeSpan GetInterval()
    {
        var activeIntervals = new int[] { 11, 26, 41, 56 };
        var curTime = DateTime.Now;
        var nextRunTime = DateTime.Today.AddHours(curTime.Hour).AddMinutes(activeIntervals.Where(x => x > curTime.Minute).FirstOrDefault());
        if (curTime.Minute > activeIntervals.Last())
        {
            nextRunTime = DateTime.Today.AddHours(curTime.Hour + 1).AddMinutes(activeIntervals.First());
        }
        return nextRunTime.Subtract(curTime);
    }
    public Task StopAsync(CancellationToken cancellationToken)
    {
        _timer?.Change(Timeout.Infinite, 0);
        return Task.CompletedTask;
    }

    private void TimeTrigger(object state)
    {
        var pollDate = DateTime.Now;
        Console.WriteLine($"{this} TimePoll:{pollDate}");
        OnTimeTriggered?.Invoke(new DateTime(pollDate.Year,pollDate.Month,pollDate.Day,pollDate.Hour,pollDate.Minute,0));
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
