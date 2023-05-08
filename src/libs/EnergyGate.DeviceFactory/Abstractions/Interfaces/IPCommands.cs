using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;

namespace EnergyGate.DeviceFactory.Abstractions.Interfaces;

public class PointCommandContext
{
    private byte[]? _command;
    public byte[]? Command => _command;

    private readonly PointCommandType _type;
    public PointCommandType PType => _type;
    private readonly int _bytesRead;
    public int BytesRead => _bytesRead;

    public PointCommandContext(PointCommandType type, byte[] command, int bytesRead)
    {
        _command = command;
        _type = type;
        _bytesRead = bytesRead;
    }
}

public interface IPCommands
{
    PointsFamily Family { get; }
    IReadOnlyDictionary<PointCommandType, PointCommandContext?> Commands { get; }
    ValueTask<ResponsePointResult> TryExecute(PointCommandType type, IVirtualPortConnect virtualPortConnect,
        byte[]? addr, byte[] addCommand, Func<(byte[]?, PointCommandType), ResponsePointResult>? action, CancellationToken? Cancel = default);
}
