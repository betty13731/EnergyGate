using EnergyGate.Exceptions;
using System.Collections.Concurrent;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
namespace EnergyGate.DeviceFactory.Abstractions.Base;
public abstract class ModelCommands : IPCommands
{
    protected ICrc Crc { get; } = new Crc16();
    protected ConcurrentDictionary<PointCommandType, PointCommandContext?> pCommands;
    public PointsFamily Family { get; init; }
    public ModelCommands(PointsFamily pFamily, PointCommandContext[] contexts)
    {
        Family = pFamily;
        pCommands = new ConcurrentDictionary<PointCommandType, PointCommandContext?>(contexts.Select(context => KeyValuePair.Create(context.PType, context)));
    }

    public IReadOnlyDictionary<PointCommandType, PointCommandContext?> Commands => pCommands.AsReadOnly();

    public async ValueTask<ResponsePointResult> TryExecute(PointCommandType type, IVirtualPortConnect virtualPortConnect, byte[]? addr, byte[] addCommand, Func<(byte[]?,PointCommandType), ResponsePointResult>? action, CancellationToken? token = default)
    {
        byte[]? readBuffer = null;
        var response = new ResponsePointResult() { Options = new(true) };
        try
        {
            if (virtualPortConnect is null) throw new ReadException("SerialConnect is null");
            var command = addr.Concat(pCommands[type].Command);
            if (addCommand != null)
            {
                command = command?.Concat(addCommand);
            }
            readBuffer = await virtualPortConnect.Read(Crc, command?.ToArray(), pCommands[type].BytesRead, token);

            if (readBuffer is null) throw new ReadException($"Received null readbuffer {virtualPortConnect}");

            if (addr.SequenceEqual(readBuffer.Take(addr.Length)))
            {
                response.Options.SetStatus(!(action is null));
                if (response.Options.Status)
                {
                    var result = action.Invoke((readBuffer,type));
                    return result;
                }
                response.Options.SetStatus(true, "Read OK");
                return response;
            }
            response.Options.SetStatus(false, "Ошибка чтения: Адрес не совпадает");
        }
        catch (ReadException ex)
        {
            ex.ReadError = $"{type} {ex.ReadError}";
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