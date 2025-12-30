using EnergyGate.Common.Enums;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.Domen.Entities;
using MySqlConnector;
using System.Data.Common;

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
                 new object[]
                 {
                   new Energy() {
                    Date = (DateTime)values["@date"],
                    PollDate = (DateTime)values["@date"],
                    AccPointId = (int)values["@id"],
                    Ap = (Double)values["@data0"],
                    An = (Double)values["@data1"],
                    Rp = (Double)values["@data2"],
                    Rn = (Double)values["@data3"],
                    }
                 },
            DbCommandType.InsertError =>
                new object[]
                {
                    new Error() {
                        Date = (DateTime)values["@date"],
                        AccPointId = (int)values["@id"],
                        Message = (string)values["@message"]
                    }
                },
            DbCommandType.InsertInquiry =>
                new object[]
                {
                    new Inquiry() {
                            Date = (DateTime)values["@date"],
                    }
                },
            DbCommandType.InsertVoltage =>
                new object[]
                {
                    new Voltage() {
                        Date = (DateTime)values["@date"],
                        AccPointId = (int)values["@id"],
                        Value =(Double)values["@data1"]
                    }
                },
            DbCommandType.InsertPower =>
                new object[]
                {
                new Power() {
                        Date = (DateTime)values["@date"],
                    AccPointId = (int)values["@id"],
                        Ap = (Double)values["@data0"],
                        An = (Double)values["@data1"],
                        Rp = (Double)values["@data2"],
                        Rn = (Double)values["@data3"],
                        Tintegr = (int)values["@pi"],
                        IsBad = (bool)values["@bad"]
                }
                },
            _ => values.Select(pair => (DbParameter)new MySqlParameter
            {
                ParameterName = pair.Key,
                Value = pair.Value
            }).ToArray()
        };
        return result;
    }
    //private DbParameter CreateDbParameter(string name, object value)
    //       => new MySqlParameter {
    //           ParameterName = name,
    //           Value = value
    //       };
}