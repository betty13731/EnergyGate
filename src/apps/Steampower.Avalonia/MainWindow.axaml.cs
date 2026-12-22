using Avalonia.Controls;
using CommunityToolkit.Mvvm.DependencyInjection;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Microsoft.Extensions.DependencyInjection;

namespace Steampower.Avalonia;

/// <summary>Главное окно Avalonia-клиента.</summary>
public partial class MainWindow : Window
{
    public MainWindow() : this(Ioc.Default.GetRequiredService<MainViewModel>())
    {
    }

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.UseUnifiedWorkspace();
        Opened += (_, _) => viewModel.LoadCommand.Execute(null);
    }
}
