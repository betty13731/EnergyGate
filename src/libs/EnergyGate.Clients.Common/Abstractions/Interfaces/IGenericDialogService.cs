namespace EnergyGate.Clients.Common.Abstractions.Interfaces;

public interface IGenericDialogService
{
    Task<bool?> ShowDialogAsync(IDialogViewModel viewModel);
}
