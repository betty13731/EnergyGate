using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MySqlConnector;

namespace EnergyGate.Core.BusinessLogic.Extensions;

public static class DatabaseAvailabilityExtensions
{
    public static async Task<DatabaseAvailabilityDto> CheckAvailabilityAsync<TContext>(
        this IDbContextFactory<TContext> contextFactory,
        string name,
        string server,
        int port,
        CancellationToken cancellationToken = default,
        ILogger? logger = null,
        string? databaseName = null)
        where TContext : DbContext
    {
        var networkTask = CheckNetworkAsync(server, cancellationToken);
        var connectionTask = CheckConnectionAsync(contextFactory, cancellationToken, logger);
        await Task.WhenAll(networkTask, connectionTask);

        return new DatabaseAvailabilityDto
        {
            Name = name,
            DatabaseName = databaseName,
            Server = server,
            Port = port,
            NetworkStatus = networkTask.Result,
            ConnectionStatus = connectionTask.Result,
            CheckedAt = DateTime.Now
        };
    }

    private static async Task<ObjectStatus> CheckConnectionAsync<TContext>(
        IDbContextFactory<TContext> contextFactory,
        CancellationToken cancellationToken,
        ILogger? logger)
        where TContext : DbContext
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(timeout.Token);
            await context.Database.OpenConnectionAsync(timeout.Token);
            await context.Database.CloseConnectionAsync();
            return new ObjectStatus { ObjStatus = Status.Success, Message = "Подключение установлено" };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return new ObjectStatus { ObjStatus = Status.Failed, Message = "Истекло время ожидания подключения (5 секунд)" };
        }
        catch (MySqlException exception)
        {
            logger?.LogWarning(exception, "Не удалось подключиться к MySQL.");
            return new ObjectStatus { ObjStatus = Status.Failed, Message = $"Не удалось подключиться к MySQL: {exception.Message}" };
        }
        catch (Exception exception)
        {
            logger?.LogWarning(exception, "Не удалось проверить подключение к базе данных.");
            return new ObjectStatus { ObjStatus = Status.Failed, Message = exception.Message };
        }
    }

    private static async Task<ObjectStatus> CheckNetworkAsync(string server, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(server))
            return new ObjectStatus { ObjStatus = Status.Failed, Message = "Сервер не задан" };
        try
        {
            return await NetExtensions.GetIPStatus(server).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new ObjectStatus { ObjStatus = Status.Failed, Message = exception.Message };
        }
    }
}
