using System.Windows;
using System.Windows.Input;
using MaterialDesignExtensions.Controls;
using EnergyGate.Apps.Wpf.Client.ViewModels;
namespace EnergyGate.Apps.Wpf.Client;

/// <summary>Главное окно WPF-клиента опроса устройств.</summary>
public partial class MainWindow: MaterialWindow
{
    public MainWindow()
    {
        InitializeComponent();

       // CommandBindings.Add(new CommandBinding(ApplicationCommands.Close, OnClose));
    }

    private void OnClose(object sender, ExecutedRoutedEventArgs e)
    {
        Close();
    }

}
