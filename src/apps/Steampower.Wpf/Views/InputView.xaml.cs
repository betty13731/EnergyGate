using System.Windows.Controls;
using System.Windows;
using System.Windows.Media;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Views;

public partial class InputView : UserControl
{
    public InputView() => InitializeComponent();

    private void BeginReadingEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        e.Cancel = e.Row.Item is not WorkspaceNodeViewModel row || !row.CanEditReading(e.Column.SortMemberPath);
    }

    private void FocusEditor(object? sender, RoutedEventArgs e)
    {
        if (sender is not TextBox editor) return;
        editor.Focus();
        editor.SelectAll();
    }

    private async void EndReadingEdit(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || DataContext is not SummaryViewModel summary
            || e.Row.Item is not WorkspaceNodeViewModel row) return;
        var editor = e.EditingElement as TextBox ?? (VisualTreeHelper.GetChildrenCount(e.EditingElement) > 0
            ? VisualTreeHelper.GetChild(e.EditingElement, 0) as TextBox : null);
        if (editor is not null)
            await summary.CommitReadingAsync(row, e.Column.SortMemberPath, editor.Text);
    }
}
