using Avalonia.Controls;
using Avalonia.Controls.Templates;
using EnergyGate.Apps.Avalonia12.Client.ViewModels;

namespace EnergyGate.Apps.Avalonia12.Client;

public sealed class ViewLocator : IDataTemplate
{
    public Control? Build(object? data)
    {
        if (data is not IPageViewModel)
            return null;

        string viewTypeName = data.GetType().FullName!
            .Replace(".ViewModels.", ".Views.", StringComparison.Ordinal)
            .Replace("ViewModel", "View", StringComparison.Ordinal);
        Type? viewType = typeof(ViewLocator).Assembly.GetType(viewTypeName);

        if (viewType is null)
            throw new InvalidOperationException($"View not found for {data.GetType().FullName}.");

        if (Activator.CreateInstance(viewType) is not Control view)
            throw new InvalidOperationException($"Could not create view {viewTypeName}.");

        view.DataContext = data;
        return view;
    }

    public bool Match(object? data) => data is IPageViewModel;
}