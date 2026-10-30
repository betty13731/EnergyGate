using EnergyGate.Exceptions;
using System.Collections.Concurrent;
using EnergyGate.Common.Enums;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Abstractions;
namespace EnergyGate.DeviceFactory.Abstractions.Base;
/// <summary>Базовый набор команд и механизм их выполнения для семейства приборов.</summary>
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

    public async ValueTask<ResponseUnitResult> TryExecute(PointCommandType type, IVirtualPortConnect virtualPortConnect, byte[]? addr, byte[] addCommand, Func<(byte[]?,PointCommandType), ResponseUnitResult>? action, CancellationToken? token = default)
    {
        byte[]? readBuffer;
        var response = new ResponseUnitResult(true, null);
        try
        {
            if (virtualPortConnect is null) throw new ReadException("Connect is null");
            {
                var command = (addr?.Concat(pCommands[type].Command)).Concat(addCommand is null ? [] : addCommand);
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
                    if (action is not null)
                    {
                        response.ResponseStatus.Change(Status.Success, null);
                        return action?.Invoke((readBuffer, type));
                      //  return result;
                    }
                    response.ResponseStatus.Change(Status.Success, "Read OK");
                    return response;
                }
                response.ResponseStatus.Change(Status.Failed, "Ошибка чтения: Адрес не совпадает");
            }
        }
        catch (ReadException ex)
        {
            response.ResponseStatus.Change(Status.Failed, $"{type} {ex.ReadError}");
        }
        catch (Exception ex)
        {
            response.ResponseStatus.Change(Status.Failed, ex.Message);
        }
        return response;
    }
}