using System.Windows.Input;
using MaterialDesignExtensions.Controls;
namespace EnergyGate.Apps.CommunityWpfClient;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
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