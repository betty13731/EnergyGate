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
        byte[]? readBuffer;
        var response = new ResponsePointResult() { Status = true };
        try
        {
            if (virtualPortConnect is null) throw new ReadException("SerialConnect is null");
            {
                var command = (addr?.Concat(pCommands[type].Command)).Concat(addCommand is null ? new byte[] { } : addCommand);
                readBuffer = await virtualPortConnect.Read(Crc, command?.ToArray(), pCommands[type].BytesRead, token);
            }
            if (readBuffer is null)
            {
                throw new ReadException($"Received null readbuffer {virtualPortConnect}");
            }
            else
            {
                if (addr.SequenceEqual(readBuffer.Take(addr.Length)))
                {
                    response.Status = !(action is null);
                    if (response.Status)
                    {
                        return action?.Invoke((readBuffer, type));
                      //  return result;
                    }
                    response.SetStatus(true, "Read OK");
                    return response;
                }
                response.SetStatus(false, "Ошибка чтения: Адрес не совпадает");
            }
        }
        catch (ReadException ex)
        {
            response.SetStatus(false, $"{type} {ex.ReadError}");
        }
        catch (Exception ex)
        {
            response.SetStatus(false, ex.Message);
        }
        return response;
    }
}