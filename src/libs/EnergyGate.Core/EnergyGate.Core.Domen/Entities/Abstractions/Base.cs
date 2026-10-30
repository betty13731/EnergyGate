namespace EnergyGate.Core.Domen.Entities.Abstractions;
/// <summary>Контракт сущности с идентификатором заданного типа.</summary>
public interface IEntity<TId>
{
    /// <summary>
    /// Идентификатор
    /// </summary>
    TId Id { get; set; }
}