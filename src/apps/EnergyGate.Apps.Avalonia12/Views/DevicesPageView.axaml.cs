using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using EnergyGate.Clients.Common.ViewModels;

namespace EnergyGate.Apps.Avalonia12.Client.Views;

public partial class DevicesPageView : UserControl
{
    private readonly HashSet<DataGridRow> _loadedRows = [];

    public DevicesPageView()
        => InitializeComponent();

    private void DevicesGrid_LoadingRow(object? sender, DataGridRowEventArgs e)
    {
        _loadedRows.Add(e.Row);
        e.Row.AreDetailsVisible = e.Row.DataContext is DeviceItemViewModel { IsExpanded: true };
    }

    private void DevicesGrid_UnloadingRow(object? sender, DataGridRowEventArgs e)
    {
        _loadedRows.Remove(e.Row);
        e.Row.AreDetailsVisible = false;
    }

    private void ExpandButton_IsCheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton button &&
            button.GetVisualAncestors().OfType<DataGridRow>().FirstOrDefault() is { } row &&
            _loadedRows.Contains(row) && row.DataContext == button.DataContext)
        {
            row.AreDetailsVisible = button.IsChecked == true;
        }
    }
}
