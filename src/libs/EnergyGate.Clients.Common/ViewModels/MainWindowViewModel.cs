using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Models;
using System.Collections.ObjectModel;

namespace EnergyGate.Clients.Common.ViewModels;
//public static void Sort<T>(this ObservableCollection<T> collection, Func<T, T> keySelector) where T : IComparable
//{
//    List<T> sorted = collection.OrderBy(keySelector).ToList();
//    for (int i = 0; i < sorted.Count(); i++)
//        collection.Move(collection.IndexOf(sorted[i]), i);
//}
/// <summary>Базовый класс ViewModel с поддержкой уведомлений об изменении свойств.</summary>
public class ViewModelBase : ObservableObject { }

/// <summary>Управляет списком устройств опроса и обновляет их состояние по сообщениям.</summary>
public partial class MainWindowViewModel : ViewModelBase, IRecipient<DeviceItemMessage>,IRecipient<ServiceStatusItemMessage>
{

    ////[ObservableProperty]
    //[NotifyCanExecuteChangedFor(nameof(IncrementCountCommand))]
    private readonly ObservableCollection <DeviceItemViewModel> _deviceItems = [];
   
    public string Title => "Опрос электросчетчиков.";
    public ObservableCollection<DeviceItemViewModel> DeviceItems => _deviceItems;
    private readonly IMessenger _messenger;
    public MainWindowViewModel()
    {
        Message = "Ready";
     
        _messenger = WeakReferenceMessenger.Default;
        _messenger.RegisterAll(this);
        //  InitDevicesCommand = new AsyncRelayCommand(InitDevicesAsync);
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
          
            result.OrderBy(e => e.Id).ToList().ForEach(item =>
                                 _deviceItems.Add(new DeviceItemViewModel(item)));

                OnPropertyChanged(nameof(DeviceItems));
        }
        catch (Exception ex)
        {
            // Whoops!
        }
    }    
    public async void Receive(ServiceStatusItemMessage message)
    {
        if (message == null) return;

        try
        {
            var result = await _messenger.Send<DeviceItemsRequestMessage>();

            result.OrderBy(e => e.Id).ToList().ForEach(item =>
            {
                _deviceItems.Add(new DeviceItemViewModel(item));
            //    switch (item.Unit)
            //    {
            //        case Unit.Port:
            //            //if (!_deviceItems.Any(e => e.Id.Equals(item.Id)))
            //          //      _deviceItems.Add(new DeviceItemViewModel(item));
            //            break;
            //        case Unit.Point:
            //            var element = _deviceItems.Where(e => e.Id.Equals(item.ParentId)).FirstOrDefault();
            //            if (!element.Children.Any(e => e.Id.Equals(item.Id)))
            //                element.Children.Add(new DeviceItemViewModel(item));
            //            break;
            //    }
            });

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
    public partial string Message{ get; set; }

    /// <summary>Обновляет отображаемые статус и сообщение выбранного устройства.</summary>
    private void RefreshDeviceItem(DeviceItem? item)
    {
        try
        {
            Message = item?.Status.Message ?? string.Empty;
            var element = _deviceItems.Where(e => e.Id.Equals(item.Id)).FirstOrDefault();
            //var element = item?.Unit switch
            //{
            //    Unit.Port => _deviceItems.Where(e => e.Id.Equals(item.ParentId.Equals(0) ? item.Id : item.ParentId)).FirstOrDefault(),
            //    Unit.Point => _deviceItems.Where(e => e.Id.Equals(item.ParentId.Equals(0) ? item.Id : item.ParentId)).FirstOrDefault()?.Children.Where(e => e.Id.Equals(item.Id)).FirstOrDefault()
            //};
            element?.Status = item?.Status.ObjStatus ?? element.Status;
            element?.Message = item?.Status.Message ?? element.Message;
        }
        catch (AggregateException ex)
        {
            Console.WriteLine(ex.Message);
        }
        catch (Exception ex) 
        { Console.WriteLine(ex.Message); }
     
    }
}