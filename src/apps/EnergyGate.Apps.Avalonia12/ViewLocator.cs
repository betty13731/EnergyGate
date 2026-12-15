using Avalonia.Controls;
using Avalonia.Controls.Templates;
using EnergyGate.Apps.Avalonia12.Client.ViewModels;

namespace EnergyGate.Apps.Avalonia12.Client;

public sealed class ViewLocator : IDataTemplate
{
    public Control? Build(object? data)
    {
        Control? view = data switch
        {
            DevicesPageViewModel => new Views.DevicesPageView(),
            HomePageViewModel => new Views.HomePageView(),
            _ => null
        };

        if (view is not null)
            view.DataContext = data;

        return view;
    }

    public bool Match(object? data) => data is IPageViewModel;
}