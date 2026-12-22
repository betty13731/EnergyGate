using EnergyGate.Common.Abstractions;
using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Contracts;

/// <summary>Содержит результат проверки доступности сети и подключения к базе.</summary>
public class DatabaseAvailabilityDto
{
    public string Name { get; init; } = string.Empty;
    public string? DatabaseName { get; init; }
    public string Server { get; init; } = string.Empty;
    public int Port { get; init; }
    public ObjectStatus NetworkStatus { get; init; } = new();
    public ObjectStatus ConnectionStatus { get; init; } = new();
    public DateTime CheckedAt { get; init; }

    public bool IsNetworkAvailable => NetworkStatus.ObjStatus == Status.Success;
    public bool IsConnectionAvailable => ConnectionStatus.ObjStatus == Status.Success;
    public string Endpoint => $"{Server}:{Port}";
    public string NetworkStatusText => $"Сеть: {Format(NetworkStatus)}";
    public string ConnectionStatusText => $"Подключение: {Format(ConnectionStatus)}";

    private static string Format(ObjectStatus status) =>
        string.IsNullOrWhiteSpace(status.Message) ? status.ObjStatus.ToString() : $"{status.ObjStatus}: {status.Message}";
}
