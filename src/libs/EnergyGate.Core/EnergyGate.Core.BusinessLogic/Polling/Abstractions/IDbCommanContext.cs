using EnergyGate.Common.Enums;
namespace EnergyGate.Core.BusinessLogic.Abstractions;
/// <summary>Описывает команду записи показаний в базу данных.</summary>
public interface IDbCommandContext
{
    object[]? Parameters { get; }
    DbCommandType CommandType { get; }
}
