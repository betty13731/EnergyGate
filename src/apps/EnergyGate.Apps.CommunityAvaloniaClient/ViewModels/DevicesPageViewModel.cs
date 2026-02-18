using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Templates;
using Avalonia.Metadata;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels;
using EnergyGate.Common.Enums;
using FluentAvalonia.UI.Controls;
using System;
using System.Collections.ObjectModel;
using static CommunityToolkit.Mvvm.DependencyInjection.Ioc;
using EnergyGate.Apps.CommunityAvaloniaClient.Views;

namespace EnergyGate.Apps.CommunityAvaloniaClient.ViewModels;

public partial class DevicesPageViewModel : ViewModelBase, IRecipient<DeviceItemMessage>,IRecipient<DevicesProcessingInitMessage>
{
    public ITreeDataGridSource<DeviceItemViewModel> Source { get; }
    public ObservableCollection<DeviceItemViewModel> Points => _points;
    private readonly ObservableCollection<DeviceItemViewModel> _points = new();

    public ObservableCollection<DeviceItemViewModel> Ports => _ports;
    private readonly ObservableCollection<DeviceItemViewModel> _ports = new();

    private readonly ObservableCollection <DeviceItemViewModel> _deviceItems = new();
   
    public string Title => "Опрос электросчетчиков.";
    public ObservableCollection<DeviceItemViewModel> DeviceItems => _deviceItems;
    private readonly IMessenger _messenger;
  
    public DataGridCollectionView GridData { get; set; }
    private ITreeDataGridSource<DeviceItemViewModel> ViewModelInit()
    {
        Message = "Initializing devices...";
        _messenger.RegisterAll(this);
        //  InitDevicesCommand = new AsyncRelayCommand(InitDevicesAsync);
        var source = new HierarchicalTreeDataGridSource<DeviceItemViewModel>(DeviceItems)
        {
            Columns =
                {
                    new HierarchicalExpanderColumn<DeviceItemViewModel>(
                        new TextColumn<DeviceItemViewModel, string>(
                            "Description",
                            x => x.Description,
                            GridLength.Star),
                        x => x.Children),
                    new  TextColumn<DeviceItemViewModel,object>(
                        "Allow Drag",
                        x => x.Status.ObjStatus,
                        new GridLength(6, GridUnitType.Star)),
                     new  TextColumn<DeviceItemViewModel,object>(
                        "Allow Drag",
                        x => x.Status.Message,
                        new GridLength(6, GridUnitType.Star)),
                }
        };

        source.RowSelection!.SingleSelect = false;
        return source;
        //Devices = new FlatTreeDataGridSource<DeviceItemViewModel>(DeviceItems)
        //{
        //    Columns =
        //        {
        //        //  new TextColumn<DeviceItemViewModel, string>(
        //        //    "Message",
        //        //    a => a.Message,
        //        //    (o, a) => o.Message = a,
        //        //    new GridLength(6, GridUnitType.Star)),
        //        //new CheckBoxColumn<DeviceItemViewModel>("Status",
        //        //    a => a.Status,
        //        //    (o, a) => o.Status = a,
        //        //    new GridLength(6, GridUnitType.Star))
        //         new HierarchicalExpanderColumn<DeviceItemViewModel>(
        //                new TextColumn<DeviceItemViewModel, string>(
        //                    "Description",
        //                    x => x.Description,
        //                    GridLength.Star),
        //                x => x.Children),
        //            new CheckBoxColumn<DeviceItemViewModel>(
        //                "Allow Drag",
        //                x => x.Status,
        //                (o, x) => o.Status = x),
        //             new TextColumn<DeviceItemViewModel, string>(
        //            "Message",
        //            a => a.Message,
        //            (o, a) => o.Message = a,
        //            new GridLength(6, GridUnitType.Star)),
        //        },
        //};
        GridData = new DataGridCollectionView(Points);
        GridData.GroupDescriptions.Add(new DataGridPathGroupDescription("Parent"));
    }
    public DevicesPageViewModel()
    {

        _messenger = WeakReferenceMessenger.Default;
        Source = ViewModelInit();
    }
    public DevicesPageViewModel(IMessenger messenger)
    {
     
        _messenger = messenger;
        Source = ViewModelInit();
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
    
    public async void Receive(DevicesProcessingInitMessage message)
    {
        try
        {
            var result = await _messenger.Send<DeviceItemsRequestMessage>();

            result.OrderBy(e => e.ParentId).ToList().ForEach(item =>
            {
                //switch (item.Unit)
                //{
                //    case Unit.Port:
                //        if (!_ports.Any(e => e.Id.Equals(item.Id)))
                //            _ports.Add(new DeviceItemViewModel(item));
                //        break;
                //    case Unit.Point:
                //        if (!_points.Any(e => e.Id.Equals(item.Id)))
                //            _points.Add(new DeviceItemViewModel(item) { Parent = _ports.Where(e => e.Id.Equals(item.ParentId)).FirstOrDefault() });
                //        break;
                //}
                switch (item.Unit)
                {
                    case Unit.Port:
                        if (!_deviceItems.Any(e => e.Id.Equals(item.Id)))
                            _deviceItems.Add(new DeviceItemViewModel(item));
                        break;
                    case Unit.Point:
                        var element = _deviceItems.Where(e => e.Id.Equals(item.ParentId)).FirstOrDefault();
                        if (!element.Children.Any(e => e.Id.Equals(item.Id)))
                            element.Children.Add(new DeviceItemViewModel(item));
                        break;
                }
            });
           
            OnPropertyChanged(nameof(DeviceItems));
            OnPropertyChanged(nameof(Ports));
            OnPropertyChanged(nameof(Points));
        }
        catch (Exception ex)
        {
            // Whoops!
        }
        finally
        {
            Message = "Devices is initialized";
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
    public partial string Message { get; set; } = "Ready";

    /// <summary>
    /// Gets the current value of the counter.
    /// </summary>
    private void RefreshDeviceItem(DeviceItem? item)
    {
        try
        {
            Message = item?.Status.ToString();

            var device = item.Unit switch
            {
               Unit.Port => _deviceItems.Where(e => e.Id.Equals(item.Id)).FirstOrDefault(),
               Unit.Point => _deviceItems.Where(e => e.Id.Equals(item.ParentId)).FirstOrDefault()?
                                   .Children.Where(e => e.Id.Equals(item.Id)).FirstOrDefault()
            // Unit.Port => Ports.Where(e => e.Id.Equals(item.Id)).FirstOrDefault(),
              //  Unit.Point => Points.Where(e => e.Id.Equals(item.Id)).FirstOrDefault()
            };
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                 device?.Status = item.Status;
            });
        }
        catch (AggregateException ex)
        {
            Console.WriteLine(ex.Message);
        }
        catch (Exception ex) 
        {
            Console.WriteLine(ex.Message);
        }     
    }
}


