using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

/// <summary>Хранит код команды прибора и ожидаемый размер ответа.</summary>
public class PointCommandContext(PointCommandType type, byte[] command, int bytesRead)
{
    private byte[]? _command = command;
    public byte[]? Command => _command;

    private readonly PointCommandType _type = type;
    public PointCommandType PType => _type;
    private readonly int _bytesRead = bytesRead;
    public int BytesRead => _bytesRead;
}

/// <summary>Определяет набор команд и выполнение команды прибора.</summary>
public interface IPCommands
{
    PointsFamily Family { get; }
    IReadOnlyDictionary<PointCommandType, PointCommandContext?> Commands { get; }
    ValueTask<ResponseUnitResult> TryExecute(PointCommandType type, IVirtualPortConnect virtualPortConnect,
        byte[]? addr, byte[] addCommand, Func<(byte[]?, PointCommandType), ResponseUnitResult>? action, CancellationToken? Cancel = default);
}
