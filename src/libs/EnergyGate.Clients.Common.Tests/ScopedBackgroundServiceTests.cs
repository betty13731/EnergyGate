using EnergyGate.Clients.Common.Abstractions.Interfaces;
using EnergyGate.Clients.Common.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EnergyGate.Clients.Common.Tests;

[TestClass]
public class ScopedBackgroundServiceTests
{
    [TestMethod]
    public async Task Stop_LogsWhenGracePeriodExpiresBeforeWorkFinishes()
    {
        var processing = new NonCooperativeProcessingService();
        var logger = new RecordingLogger();
        using var provider = new ServiceCollection()
            .AddSingleton<IScopedProcessingService>(processing)
            .BuildServiceProvider();
        var service = new ScopedBackgroundService(provider, logger);
        await service.StartAsync(CancellationToken.None);
        await processing.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        await service.StopAsync(timeout.Token);

        Assert.IsTrue(logger.WarningLogged);
        processing.Complete.TrySetResult();
        await service.StopAsync(CancellationToken.None);
        Assert.IsTrue(service.ExecuteTask!.IsCompletedSuccessfully);
    }

    private sealed class NonCooperativeProcessingService : IScopedProcessingService
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Complete { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task DoWorkAsync(CancellationToken stoppingToken)
        {
            Started.TrySetResult();
            await Complete.Task;
        }
    }

    private sealed class RecordingLogger : ILogger<ScopedBackgroundService>
    {
        public bool WarningLogged { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning && formatter(state, exception).Contains("истекло", StringComparison.OrdinalIgnoreCase))
                WarningLogged = true;
        }
    }
}
