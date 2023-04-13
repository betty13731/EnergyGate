namespace EnergyGate.Core.Core.Domen.Abstractions;
public interface IEntity<TId>
{
    /// <summary>
    /// Идентификатор
    /// </summary>
    TId Id { get; set; }
}