using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Apps.CommunityWpfClient.Entities.Device;
using EnergyGate.Common.ViewModels;

using MaterialDesignExtensions.Model;
using MaterialDesignThemes.Wpf;
namespace EnergyGate.Apps.CommunityWpfClient.ViewModels;
//public static void Sort<T>(this ObservableCollection<T> collection, Func<T, T> keySelector) where T : IComparable
//{
//    List<T> sorted = collection.OrderBy(keySelector).ToList();
//    for (int i = 0; i < sorted.Count(); i++)
//        collection.Move(collection.IndexOf(sorted[i]), i);
//}
public partial class MainWindowViewModel : ObservableObject, IRecipient<DeviceItemMessage>,IRecipient<DevicesProcessingInitMessage>
{
    public List<INavigationItem> NavigationItems
    {
        get
        {
            return new List<INavigationItem>()
                {
                    new FirstLevelNavigationItem() { Label = "Приборы", Icon = PackIconKind.FileDocument, IsSelected = true },
                    new FirstLevelNavigationItem() { Label = "Images", Icon = PackIconKind.Image },
                    new FirstLevelNavigationItem() { Label = "Music", Icon = PackIconKind.Music },
                    new FirstLevelNavigationItem() { Label = "Videos", Icon = PackIconKind.Video }
                };
        }
    }
    //[ObservableProperty]
    //[NotifyCanExecuteChangedFor(nameof(IncrementCountCommand))]
    private readonly ObservableCollection <DeviceItemViewModel> _deviceItems;

    public ObservableCollection<DeviceItemViewModel> DeviceItems => _deviceItems;
    private readonly IMessenger _messenger;
    public MainWindowViewModel(IMessenger messenger)
    {
        _deviceItems = new();
        _messenger = messenger;
        _messenger.RegisterAll(this);
      // InitDevicesCommand = new AsyncRelayCommand(InitDevicesAsync);
    }
    public IAsyncRelayCommand InitDevicesCommand { get; }
    private async Task InitDevicesAsync()
    {
        //_deviceItems.Add(
        //  new(new DeviceItem() { Unit = Common.Enums.Unit.Port, Id = 1, Status = false, Message = "Test" }));
        //OnPropertyChanged(nameof(DeviceItems));
        try
        {
            //_deviceItems.Clear();
            var result = await _messenger.Send<DeviceItemsRequestMessage>();
            foreach (var item in result)
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    _deviceItems.Add(new DeviceItemViewModel(item));
                   
                });
            }
            OnPropertyChanged(nameof(DeviceItems));
        }
        catch (Exception ex)
        {
            // Whoops!
        }
    }
    
    public async void Receive(DevicesProcessingInitMessage message)
    {
        try
        {
            //_deviceItems.Clear();
            var result = await _messenger.Send<DeviceItemsRequestMessage>();
            foreach (var item in result.OrderBy(e =>e.Id))
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    _deviceItems.Add(new DeviceItemViewModel(item));
                });
            }
            OnPropertyChanged(nameof(DeviceItems));

        }
        catch (Exception ex)
        {
            // Whoops!
        }
    }
    public void Receive(DeviceItemMessage message)
    {
        RefreshDeviceItem(message.Item);
    }
    private void AddDeviceItem(DeviceItem item)
    {
        _deviceItems.Add(new DeviceItemViewModel(item));
    }

    [ObservableProperty]
    private string message;

    /// <summary>
    /// Gets the current value of the counter.
    /// </summary>
    private void RefreshDeviceItem(DeviceItem item)
    {
        try
        {
            Message = item.Message;
            var element = _deviceItems.Where(e => e.Id.Equals(item.ParentId.Equals(0) ? item.Id : item.ParentId)).FirstOrDefault();
            element.Status = item.Status;
           // System.Windows.Application.Current.Dispatcher.Invoke(() =>
            //{
              
                if (item.ParentId.Equals(0))
                {
                    element.Message = item.Message;
                }
                else element.ProcessMessage = item.Message;
            //});
        }
        catch (AggregateException ex)
        {
            Console.WriteLine(ex.Message);
        }
        catch (Exception ex) 
        { Console.WriteLine(ex.Message); }
     
    }
}