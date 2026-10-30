using System.Collections;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.DependencyInjection;
using EnergyGate.Clients.Common.ViewModels.Steampower;
using Microsoft.Extensions.DependencyInjection;

namespace Steampower.Avalonia;

/// <summary>Главное окно Avalonia-клиента и обработчик выбора рабочей вкладки.</summary>
public partial class MainWindow : Window
{
    public MainWindow() : this(Ioc.Default.GetRequiredService<SteampowerViewModel>())
    {
    }

    public MainWindow(SteampowerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CalculationResultApplied += OnCalculationResultApplied;
        Closed += (_, _) => viewModel.CalculationResultApplied -= OnCalculationResultApplied;
        Opened += (_, _) => viewModel.LoadCommand.Execute(null);
    }

    private void OnTabSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, sender) || sender is not TabControl tabControl)
            return;

        Dispatcher.UIThread.Post(() => FocusFirstItemInSelectedTab(tabControl));
    }

    private void OnCalculationResultApplied(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            var tabControl = this.GetVisualDescendants().OfType<TabControl>().FirstOrDefault();
            if (tabControl is not null)
                FocusFirstItemInSelectedTab(tabControl);
        });

    private static void FocusFirstItemInSelectedTab(TabControl tabControl)
    {
        if (tabControl.SelectedItem is not TabItem { Content: Control view })
            return;

        var grid = view.GetVisualDescendants().OfType<DataGrid>().FirstOrDefault();
        if (grid is not null && grid.ItemsSource is IEnumerable items && items.Cast<object?>().Any())
        {
            grid.SelectedIndex = 0;
            grid.Focus();
            return;
        }

        var tree = view.GetVisualDescendants().OfType<TreeView>().FirstOrDefault();
        if (tree?.ItemsSource is not IEnumerable treeItems)
            return;

        var firstItem = treeItems.Cast<object?>().FirstOrDefault();
        if (firstItem is null)
            return;

        tree.SelectedItem = firstItem;
        tree.Focus();
    }
}