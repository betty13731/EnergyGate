using EnergyGate.Core.BusinessLogic.Contracts;
using System.Threading.Tasks.Dataflow;
using System.Globalization;
using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.DeviceFactory.Abstractions.Interfaces;
using EnergyGate.Core.BusinessLogic.Services;

namespace EnergyGate.DeviceFactory.Implementation.Point;

public class Mercury201Device : AccPointDevice
{
    public Mercury201Device(AccPointDto accPointDto) :
        base(accPointDto) => Family = PointsFamily.Mercury201;
    
    protected override async Task<IEnumerable<IDbCommandContext>> DataWork(IVirtualPortConnect virtualPortConnect, DateTime? energyDate = null, DateTime? powerDate = null, CancellationToken Cancel = default)
    {
        virtualPortConnect.Options.SleepRead = 5000;
        var result = await modelCommands.TryExecute(PointCommandType.CountsEnergy, virtualPortConnect, AccPointDto.AddrArr,null, CountsEnergy, Cancel);
        ChangeStatus(result.Status,result.Message);
        return result.Data;
    }
 
    public ResponsePointResult CountsEnergy((byte[]? buffer,PointCommandType type) context)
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
        
        var dataToQueries = new TransformBlock<(DateTime? date, double[] data, int id), ResponsePointResult> (values =>
        {
            var result = new ResponsePointResult() { Status = !values.data[0].Equals(0), Message = $"{context.type}:{values.data[0]}" };    
            if (values.date is null) return result;
            if (result.Status)
            {
                result.Data?.AddRange(new[]{
                    new DbCommandContext(
                    DbCommandType.InsertEnergy,
                  new Dictionary<string, object>()
                  {
                      {"@date",values.date },
                      { "@data0", values.data[0] },
                      {"@data1", values.data[1]},
                      { "@data2", values.data[2] },
                      {"@data3", values.data[3]},
                      {"@id", values.id}
                  }),
                new DbCommandContext(DbCommandType.PowerHistorySproc,
                   new Dictionary<string, object>() { {"@id", values.id } })
                });
                return result;
            }
             
            result.Data?.Add(new DbCommandContext(
               DbCommandType.InsertError,
               new Dictionary<string, object>()
               {
                   { "@date", values.date },
                   {"@message", $"TimedOut" },
                   {"@id", values.id}
               })
            );        
            return result;
        });
        convertBytes.LinkTo(dataToQueries);      
        convertBytes.Post(context.buffer);
        convertBytes.Complete();
        return dataToQueries.Receive();
    }
    public override DateTime? GetDate()
    {
        var result = DateTime.Now;
        if (result.Minute >= 53 && result.Minute <= 59)
        {
            if (lastDbExec is null || !lastDbExec.Value.Hour.Equals(result.Hour))
            {
                lastDbExec = result;
                return new DateTime(result.Year, result.Month, result.Day, result.Hour, 56, 0);
            }
        }
        return null;
    }
}


