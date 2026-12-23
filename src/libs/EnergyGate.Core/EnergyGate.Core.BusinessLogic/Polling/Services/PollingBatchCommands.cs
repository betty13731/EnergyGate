using System.Text.Json;
using EnergyGate.Core.BusinessLogic.Abstractions;
using EnergyGate.Core.BusinessLogic.Steampower;
using EnergyGate.Common.Contracts.DevicePolling;
using EnergyGate.Common.Enums;

namespace EnergyGate.Core.BusinessLogic.Services;

public record ManualReadingInput(int Id, DateTime Date, double Value, DataType Data);

public static class PollingBatchCommands
{
    public static DbCommandType ManualCommandType(DataType data) => data switch
    {
        DataType.Power => DbCommandType.UpdatePower,
        DataType.Energy => DbCommandType.UpdateEnergy,
        _ => throw new ArgumentException("Укажите тип показания Power или Energy.", nameof(data))
    };

    public static IDbCommandContext[] Create(DevicePollingBatch batch)
    {
        if (batch.BatchId == Guid.Empty || batch.Results is null || batch.Results.Any(result => result is null))
            throw new ArgumentException("Укажите идентификатор пакета и результаты опроса.");

        if (batch.Results is [var reading] && reading.CommandType is DbCommandType.UpdatePower or DbCommandType.UpdateEnergy)
            return [CreateManualReading(reading)];

        return batch.Results.Select(ToDbCommand).ToArray();
    }

    private static IDbCommandContext CreateManualReading(DevicePollingResult reading)
    {
        var input = ParseManualReading(reading);
        return CreateManualReading(ManualCommandType(input.Data), input.Id, input.Date, input.Value);
    }

    public static ManualReadingInput ParseManualReading(DevicePollingResult reading)
    {
        var data = reading.CommandType switch
        {
            DbCommandType.UpdatePower => DataType.Power,
            DbCommandType.UpdateEnergy => DataType.Energy,
            _ => throw new ArgumentException("Укажите команду ручного ввода Power или Energy.", nameof(reading))
        };
        var parameters = reading.Parameters;
        if (parameters.ValueKind != JsonValueKind.Object || parameters.EnumerateObject().Count() != 3
            || !parameters.TryGetProperty("@id", out var idProperty) || !idProperty.TryGetInt32(out var id)
            || !parameters.TryGetProperty("@date", out var dateProperty) || !dateProperty.TryGetDateTime(out var date)
            || !parameters.TryGetProperty("@data0", out var valueProperty) || !valueProperty.TryGetDouble(out var value))
            throw new ArgumentException("Укажите ID точки, дату и числовое показание.");

        ValidateManualReading(reading.CommandType, id, date, value);
        return new ManualReadingInput(id, date, value, data);
    }

    internal static IDbCommandContext CreateManualReading(DbCommandType command, int id, DateTime date, double value)
    {
        ValidateManualReading(command, id, date, value);
        return new DbCommandContext(command, new Dictionary<string, object>
        {
            ["@id"] = id,
            ["@date"] = date,
            ["@data0"] = value
        });
    }

    private static void ValidateManualReading(DbCommandType command, int id, DateTime date, double value)
    {
        if (command is not (DbCommandType.UpdatePower or DbCommandType.UpdateEnergy))
            throw new ArgumentOutOfRangeException(nameof(command), command, "Unsupported manual command type.");
        if (id <= 0 || date == default || !double.IsFinite(value))
            throw new ArgumentException("Укажите положительный ID точки, дату и конечное числовое показание.");
        if (command == DbCommandType.UpdateEnergy && !ReportPeriod.IsEnergyInputDate(date))
            throw new ArgumentException("Для Energy укажите границу периода в 23:56:00.");
        if (command == DbCommandType.UpdatePower && (date != date.Date || date.Day is not (1 or 11 or 21)))
            throw new ArgumentException("Укажите начало декады — 1, 11 или 21 число без времени.");
    }

    private static IDbCommandContext ToDbCommand(DevicePollingResult result)
    {
        if (result.CommandType is not (
            DbCommandType.InsertEnergy or
            DbCommandType.InsertPower or
            DbCommandType.InsertVoltage or
            DbCommandType.InsertError or
            DbCommandType.UpdateInstant or
            DbCommandType.PowerHistorySproc or
            DbCommandType.InsertInquiry))
        {
            throw new ArgumentOutOfRangeException(nameof(result), result.CommandType, "Unsupported polling command type.");
        }

        if (result.Parameters.ValueKind != JsonValueKind.Object)
            throw new ArgumentException("Polling command parameters must be a JSON object.", nameof(result));

        var values = new Dictionary<string, object>();
        foreach (var property in result.Parameters.EnumerateObject())
        {
            values.Add(property.Name, property.Value.ValueKind switch
            {
                JsonValueKind.String when property.Name == "@date" => property.Value.GetDateTime(),
                JsonValueKind.String => property.Value.GetString()!,
                JsonValueKind.Number when property.Value.TryGetInt32(out var integer) => integer,
                JsonValueKind.Number => property.Value.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => DBNull.Value,
                _ => throw new ArgumentException($"Unsupported JSON value for polling parameter '{property.Name}'.", nameof(result))
            });
        }

        return new DbCommandContext(result.CommandType, values);
    }
}
