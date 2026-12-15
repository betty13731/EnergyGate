using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Avalonia.ViewModels;
using EnergyGate.Clients.Common.Models;

namespace EnergyGate.Apps.Avalonia12.Client.ViewModels;

public sealed class MainViewModel : AmrStatusViewModelBase, IRecipient<ServiceStatusItemMessage>, IDisposable
{
    private NavigationItem selectedNavigationItem;
    private readonly IMessenger _messenger;
    public MainViewModel(
        IMessenger messenger,
        Func<DevicesPageViewModel> devicesPageFactory,
        Func<HomePageViewModel> homePageFactory)
    {
        _messenger = messenger;
        _messenger.Register(this);
        NavigationItems =
        [
            new NavigationItem("Опрос устройств", "\uE80F", () => devicesPageFactory()),
            new NavigationItem("Главная", "\uE765", () => homePageFactory())
        ];
        selectedNavigationItem = NavigationItems[0];
        _ = selectedNavigationItem.PageViewModel;

    }

    public IReadOnlyList<NavigationItem> NavigationItems { get; }

    public NavigationItem SelectedNavigationItem
    {
        get => selectedNavigationItem;
        set
        {
            if (ReferenceEquals(selectedNavigationItem, value))
                return;

            selectedNavigationItem = value;
            OnPropertyChanged(nameof(SelectedNavigationItem));
            OnPropertyChanged(nameof(CurrentPage));
            OnPropertyChanged(nameof(PageTitle));
        }
    }

    public IPageViewModel CurrentPage => SelectedNavigationItem.PageViewModel;
    public string PageTitle => SelectedNavigationItem.Title;

    public void Receive(ServiceStatusItemMessage message)
    {
        Dispatcher.UIThread.Post(() => UpdateServiceStatus(message.Item));
    }

    public void Dispose()
    {
        _messenger.UnregisterAll(this);
    }
}
