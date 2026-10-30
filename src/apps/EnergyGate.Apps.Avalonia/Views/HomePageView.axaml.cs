using Avalonia.Controls;
using Avalonia.Interactivity;
using EnergyGate.Apps.Avalonia.Client.Models;

namespace EnergyGate.Apps.Avalonia.Client.Views;

/// <summary>Отображает каталог страниц и обрабатывает выбор страницы.</summary>
public partial class HomePageView : UserControl
{
  //  private HomePageViewModel _viewModel = new();
    public HomePageView()
    {
        InitializeComponent();
    //    DataContext = _viewModel;
    }

    private void Page_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is not PageModel selectedPage)
        {
            return;
        }

        // MainViewModel.InstanceMainWindowVM.NavigateToPage(selectedPage.Page);

    }
}