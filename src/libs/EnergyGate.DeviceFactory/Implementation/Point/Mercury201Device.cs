using EnergyGate.Core.BusinessLogic.Contracts;
using System.Threading.Tasks.Dataflow;
using System.Globalization;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.DeviceFactory.Implementation.Point;
/// <summary>Получает показания точки учёта со счётчика Mercury 201.</summary>
public class Mercury201 : AccPointDevice
{
    public Mercury201(AccPointDto accPointDto) :
        base(accPointDto) => Family = PointsFamily.Mercury201;
    
    protected override async Task<IEnumerable<IDbCommandContext>> DataWork(IVirtualPortConnect virtualPortConnect, DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default)
    {
        virtualPortConnect.Options.SleepRead = 5000;
        var result = await modelCommands.TryExecute(PointCommandType.CountsEnergy, virtualPortConnect, AccPointDto.AddrArr, null, CountsEnergy, Cancel);
        ChangeStatus(result.ResponseStatus);
        return result.Data;
    }
 
    public ResponseUnitResult CountsEnergy((byte[]? buffer,PointCommandType type) context)
    {        
        var convertBytes = new TransformBlock<byte[], (DateTime?, double[], int)>(buffer =>
        {
            var result = new double[4];
            byte[] sum1 = buffer.Skip(5).Take(4).ToArray();
            byte[] sum2 = buffer.Skip(9).Take(4).ToArray();

            float s1 = Convert.ToSingle(BitConverter.ToString(sum1, 0).Replace("-", "").Insert(6, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator));
            float s2 = Convert.ToSingle(BitConverter.ToString(sum2, 0).Replace("-", "").Insert(6, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator));
            result[0] = Math.Round(s1 + s2,2);
            AccPointDto.LogDate = DateTime.Now;
           
            if (!result[0].Equals(0)) AccPointDto.DeviceDate = DateTime.Now;
            
            IsUpdated = true;
            
            return (GetDate(), result, Id);
        });
        
        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id), ResponseUnitResult> (values =>
        {
            var result = new ResponseUnitResult(!values.data[0].Equals(0), $"{context.type}: {values.data[0]}");    
           
            if (values.date is null) return result;

            if (result.GetStatus() is Status.Success)
            {
                result.Data?.AddRange([
                    new DbCommandContext(
                    DbCommandType.InsertEnergy,
                  new Dictionary<string, object>()
                  {
                      {"@date",values.date },
                      { "@data0", values.data[0] },
                      { "@data1", values.data[1]},
                      { "@data2", values.data[2] },
                      { "@data3", values.data[3]},
                      { "@id", values.id}
                  }),
                new DbCommandContext(DbCommandType.PowerHistorySproc,
                   new Dictionary<string, object>() { {"@id", values.id } })
                ]);
                return result;
            }
             
            result.Data?.Add(new DbCommandContext(
               DbCommandType.InsertError,
               new Dictionary<string, object>()
               {
                   { "@date", values.date },
                   { "@message", $"TimedOut" },
                   { "@id", values.id }
               })
            );        
            return result;
        });
        convertBytes.LinkTo(dataToQueries);      
        convertBytes.Post(context.buffer);
        convertBytes?.Complete();
        return dataToQueries.Receive();
    }
    public override DateTime? GetDate()
    {
        var result = DateTime.Now;
        if (Math.Abs(result.Minute -(int)TimerPolling.Energy) <=3)
        {
            if (lastDbExec is null || !lastDbExec.Value.Hour.Equals(result.Hour))
            {
                lastDbExec = result;
                return new DateTime(result.Year, result.Month, result.Day, result.Hour,(int)TimerPolling.Energy, 0);
            }
        }
        return null;
    }
}


