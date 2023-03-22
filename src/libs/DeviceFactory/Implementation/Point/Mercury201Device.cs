using EnergyGate.DeviceFactory.Abstractions;
using EnergyGate.EntityFramework;
using Microsoft.Extensions.Logging;
using EnergyGate.Domen;
using System.Threading.Tasks.Dataflow;
using System.Globalization;

namespace EnergyGate.DeviceFactory.Implementation.Point;

public class Mercury201Device : AccPointDevice
{
    private DateTime? lastDbExec;
    public Mercury201Device(AccPoint accPoint, IVirtualPortConnect serialConnect, ILogger<IBaseDevice> logger) :
        base(accPoint, serialConnect, logger) {
        Family = PointsFamily.Mercury201;
    }
    protected override async Task<IEnumerable<PointDbCommandContext>> LiveDataWork(DateTime? date = null,CancellationToken token = default)
    {           
        ApplyAccSerialOptions();
        var result = await modelCommands.TryExecute(PCommandType.CountsEnergy, _virtualPortConnect,_accPoint.AddrArr,null, CountsEnergy,token);
        DeviceStatus = result.Options;
        return result.Data;
    }
    protected override void ApplyAccSerialOptions()
    {
        _virtualPortConnect.Options.SleepRead = 2000;
    }

    public ResponsePointResult CountsEnergy(byte[]? buffer)
    {        
        var convertBytes = new TransformBlock<byte[], float[]>(buffer =>
        {
            var result = new float[4];
            byte[] sum1 = buffer.Skip(5).Take(4).ToArray();
            byte[] sum2 = buffer.Skip(9).Take(4).ToArray();

            float s1 = Convert.ToSingle(BitConverter.ToString(sum1, 0).Replace("-", "").Insert(6, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator));
            float s2 = Convert.ToSingle(BitConverter.ToString(sum2, 0).Replace("-", "").Insert(6, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator));
            result[0] = s1 + s2;
            return result;
        });
        var formData = new JoinBlock<DateTime?, float[], int>();
        var dataToQueries = new TransformBlock<Tuple<DateTime?, float[], int>, ResponsePointResult> (values =>
        {
            var result = new ResponsePointResult() { Options = new(false, $"{nameof(PCommandType.CountsEnergy)}:{values.Item2[0]}") };
            if (values.Item1 is null) return result;
            if (values.Item2[0].Equals(0))
            {
                result.Data.Add(new PointDbCommandContext(
                    PointDbCommand.InsertErrors,
                    new (string, object)[]
                    {
                        ("@date", values.Item1),
                        ("@message", $"'{GetType().Name} addr {values.Item3} Нет ответа счетчика"),
                        ("@id", values.Item3)
                    })
                );
            }
            else
            {
                result.Options.SetStatus(true);
                result.Data.AddRange(new PointDbCommandContext[]{
                    new PointDbCommandContext(
                    PointDbCommand.InsertEnergy,
                  new (string, object)[]
                  {
                    ("@date",values.Item1),
                    ("@data0", values.Item2[0]),
                    ("@data1", values.Item2[1]),
                    ("@data2", values.Item2[2]),
                    ("@data3", values.Item2[3]),
                    ("@id", values.Item3)
                  }),
                new PointDbCommandContext(PointDbCommand.PowerHistorySproc,
                   new (string, object)[] { ("@id", values.Item3) })
                });
            }
            return result;
        });
        convertBytes.LinkTo(formData.Target2);
        formData.LinkTo(dataToQueries);

        formData.Target3.Post(_accPoint.Id);
        formData.Target1.Post(GetDate());      
        convertBytes.Post(buffer);
        convertBytes.Complete();
        dataToQueries.Completion.Wait();
        return dataToQueries.Receive();
    }
    private DateTime? GetDate()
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


