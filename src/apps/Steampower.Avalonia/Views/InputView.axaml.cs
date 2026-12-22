using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Avalonia.Views;

public partial class InputView : UserControl
{
    public InputView() => InitializeComponent();

    private void BeginReadingEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        e.Cancel = e.Row.DataContext is not WorkspaceNodeViewModel row || !row.CanEditReading(e.Column.SortMemberPath);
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
            || e.Row.DataContext is not WorkspaceNodeViewModel row) return;
        var editor = e.EditingElement as TextBox ?? e.EditingElement.FindDescendantOfType<TextBox>();
        if (editor is not null)
            await summary.CommitReadingAsync(row, e.Column.SortMemberPath, editor.Text);
    }
}
