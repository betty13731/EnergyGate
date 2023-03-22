using EnergyGate.DeviceFactory.Implementation.Base;
using EnergyGate.Exceptions;
using System.Collections.Concurrent;

namespace EnergyGate.DeviceFactory.Abstractions; 
public enum PCommandType {
    GetStatus,
    SetPassword,
    GetSerialNumber,
    GetInfo,
    DeviceDate,
    VariantIspoln,
    KoeTransform,
    TimeIntegr,
    DisableInit,
    CountsEnergy,
    InstantEnergy,
    CurrentPointer,
    ReadFromMemory
}
public enum PointsFamily
{
    Mercury201,
    Mercury230,
    SetPsh
}
public class PCommandContext {
    private byte[]? _command;
    public byte[]? Command => _command;

    private readonly PCommandType _type;
    public PCommandType PType => _type;
    private readonly int _bytesRead;
    public int BytesRead => _bytesRead;

    public PCommandContext(PCommandType type, byte[] command, int bytesRead) {
        _command = command;
        _type = type;
        _bytesRead = bytesRead;
    }
}

public interface IPCommands
{
    PointsFamily Family { get; }
    IReadOnlyDictionary<PCommandType, PCommandContext?> Commands { get; }
    ValueTask<ResponsePointResult> TryExecute(PCommandType type, IVirtualPortConnect connect, byte[]? addr, byte[] addCommand, Func<byte[]?, ResponsePointResult>? action, CancellationToken? token = default);
}
public abstract class ModelCommands : IPCommands
{
    protected ICrc Crc { get; } = new Crc16();
    protected ConcurrentDictionary<PCommandType, PCommandContext?> pCommands;
    public PointsFamily Family { get; init; }
    public ModelCommands(PointsFamily pFamily, PCommandContext[] contexts)
    {
        Family = pFamily;
        pCommands = new ConcurrentDictionary<PCommandType, PCommandContext?>();
        foreach (var context in contexts) 
        {
            pCommands.Append(KeyValuePair.Create(context.PType, context));
        } 
    }

    public IReadOnlyDictionary<PCommandType, PCommandContext?> Commands => pCommands.AsReadOnly();

    public async ValueTask<ResponsePointResult> TryExecute(PCommandType type, IVirtualPortConnect connect, byte[]? addr, byte[] addCommand, Func<byte[]?, ResponsePointResult>? action, CancellationToken? token = default)
    {
        byte[]? readBuffer = null;
        var response = new ResponsePointResult() { Options = new(true) };
        try
        {
            if (connect is null) throw new ReadException("SerialConnect is null");
            var command = addr.Concat(pCommands[type].Command);
            if (addCommand != null)
            {
                command = command?.Concat(addCommand);
            }
            readBuffer = await connect.Read(Crc, command?.ToArray(), pCommands[type].BytesRead, token);

            if (readBuffer is null) throw new ReadException($"Received null readbuffer {connect}");

            if (addr.SequenceEqual(readBuffer.Take(addr.Length)))
            {
                response.Options.SetStatus(!(action is null));
                if (response.Options.Status)
                {
                    var result = action.Invoke(readBuffer);
                    return result;
                }
                response.Options.SetStatus(true,"Read OK");
                return response;
            }
            response.Options.SetStatus(false, "Ошибка чтения: Адрес не совпадает");
        }
        catch (ReadException ex)
        {
            ex.ReadError = $"{this} {ex.ReadError}";
            //    _logger?.LogError(ex, $":{ex.ReadError}");
            response.Options.SetStatus(false, ex.ReadError);
        }
        catch (Exception ex)
        {
            //  _logger?.LogError(ex, $"{this}");
            response.Options.SetStatus(false, ex.Message);
        }
        return response;
    }
}