namespace EnergyGate.Core.Domen.Entities.Abstractions;
public interface IEntity<TId>
{
    /// <summary>
    /// Идентификатор
    /// </summary>
    TId Id { get; set; }
}