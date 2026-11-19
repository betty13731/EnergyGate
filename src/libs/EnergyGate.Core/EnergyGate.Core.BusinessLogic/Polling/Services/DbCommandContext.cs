using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.Domen.Entities;
using MySqlConnector;
using System.Data.Common;
using System.Globalization;

namespace EnergyGate.Core.BusinessLogic.Services;
/// <summary>
///  Служебный класс для работы с контекстом и соединением к БД
/// </summary>

public class DbCommandContext : IDbCommandContext
{
    private object[]? _parameters;
    public object[]? Parameters => _parameters;

    private readonly DbCommandType _type;
    public DbCommandType CommandType => _type;
    public DbCommandContext(DbCommandType type, Dictionary<string, object> values)
    {
        _type = type;
        _parameters = CreateDbParameters(values);
    }
    public object[] CreateDbParameters(Dictionary<string, object> values)
    {
        object[] result = CommandType switch
        {
            DbCommandType.InsertEnergy =>
                 [
                   new Energy() {
                    Date = (DateTime)values["@date"],
                    PollDate = (DateTime)values["@date"],
                    AccPointId = (int)values["@id"],
                    Ap = Convert.ToDouble(values["@data0"], CultureInfo.InvariantCulture),
                    An = Convert.ToDouble(values["@data1"], CultureInfo.InvariantCulture),
                    Rp = Convert.ToDouble(values["@data2"], CultureInfo.InvariantCulture),
                    Rn = Convert.ToDouble(values["@data3"], CultureInfo.InvariantCulture),
                    }
                 ],
            DbCommandType.InsertError =>
                [
                    new Error() {
                        Date = (DateTime)values["@date"],
                        AccPointId = (int)values["@id"],
                        Message = (string)values["@message"]
                    }
                ],
            DbCommandType.InsertInquiry =>
                [                
                    new Inquiry() {
                        Date = (DateTime)values["@date"],
                    }
                ],
            DbCommandType.InsertVoltage =>
                [
                    new Voltage() {
                        Date = (DateTime)values["@date"],
                        AccPointId = (int)values["@id"],
                        Value = Convert.ToDouble(values["@data1"], CultureInfo.InvariantCulture)
                    }
                ],
            DbCommandType.InsertPower =>
                [
                    new Power() {
                        Date = (DateTime)values["@date"],
                    AccPointId = (int)values["@id"],
                        Ap = Convert.ToDouble(values["@data0"], CultureInfo.InvariantCulture),
                        An = Convert.ToDouble(values["@data1"], CultureInfo.InvariantCulture),
                        Rp = Convert.ToDouble(values["@data2"], CultureInfo.InvariantCulture),
                        Rn = Convert.ToDouble(values["@data3"], CultureInfo.InvariantCulture),
                        Tintegr = (int)values["@pi"],
                        IsBad = (bool)values["@bad"]
                    }
                ],
            _ => values.Select(pair => (DbParameter)new MySqlParameter
            {
                ParameterName = pair.Key,
                Value = pair.Value
            }).ToArray()
        };
       return result;
    }
}
