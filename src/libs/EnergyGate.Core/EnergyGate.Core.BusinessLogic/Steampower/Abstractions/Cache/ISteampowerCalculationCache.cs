namespace EnergyGate.Core.BusinessLogic.Abstractions;

/// <summary>Контракт временного и постоянного кэша расчётов Steampower.</summary>
public interface ISteampowerCalculationCache
{
    Task<T?> TryGetAsync<T>(string key, TimeSpan lifetime, CancellationToken cancellationToken);
    Task<T?> TryGetPermanentAsync<T>(string key, CancellationToken cancellationToken);
    Task StoreAsync<T>(string key, T value, CancellationToken cancellationToken);
    Task RemoveAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken);
    Task ClearAllAsync(CancellationToken cancellationToken);
}
