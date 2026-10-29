using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Steampower.Avalonia.ViewModels.Dialogs;

namespace Steampower.Avalonia.Views.Dialogs;

public partial class ReportPreviewWindow : Window
{
    public ReportPreviewWindow(ReportPreviewViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        var cellTemplate = (IDataTemplate)Resources["PreviewCellTemplate"]!;

        foreach (var page in viewModel.Pages)
        {
            PageTabs.Items.Add(new TabItem
            {
                Header = page.Header,
                Content = CreateGrid(viewModel.Columns, page.Rows, cellTemplate)
            });
        }
    }

    private static DataGrid CreateGrid(
        IReadOnlyList<(string Header, double Width)> columns,
        IReadOnlyList<ReportPreviewItem> rows,
        IDataTemplate cellTemplate)
    {
        var grid = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal
        };

        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];
            var columnIndex = index;
            grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = column.Header,
                CellTemplate = new FuncDataTemplate<ReportPreviewItem>((row, _) =>
                    row is null ? null : new ContentControl
                    {
                        Content = row.Cells[columnIndex],
                        ContentTemplate = cellTemplate
                    }),
                Width = new DataGridLength(Math.Max(55, column.Width), DataGridLengthUnitType.Pixel)
            });
        }

        grid.ItemsSource = rows;
        return grid;
    }

    private void CloseWindow(object? sender, RoutedEventArgs e) => Close();
}
