using Avalonia.Controls;
using Avalonia.Interactivity;
using EnergyGate.Apps.CommunityAvaloniaClient.Models;
using EnergyGate.Apps.CommunityAvaloniaClient.ViewModels;

namespace EnergyGate.Apps.CommunityAvaloniaClient.Views;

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
        var selectedPage = (sender as Button)?.DataContext as PageModel;

        if (selectedPage is null)
        {
            return;
        }

      // MainViewModel.InstanceMainWindowVM.NavigateToPage(selectedPage.Page);

    }
}