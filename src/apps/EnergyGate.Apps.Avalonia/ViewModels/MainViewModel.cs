using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Metadata;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using EnergyGate.Apps.Avalonia.Client.Views;
using EnergyGate.Clients.Common.Models;
using EnergyGate.Clients.Common.ViewModels;
using EnergyGate.Common.Abstractions;
using FluentAvalonia.UI.Controls;
using StatusBar.Avalonia;
using static CommunityToolkit.Mvvm.DependencyInjection.Ioc;

namespace EnergyGate.Apps.Avalonia.Client.ViewModels;

/// <summary>Управляет навигацией главного окна и общим статусом клиента.</summary>
public partial class MainViewModel : ViewModelBase, IRecipient<ServiceStatusItemMessage>
{
    public StatusBarManager StatusBarManager { get; } = new();

    private readonly StatusBarItem _modeItem;
    private readonly StatusBarItem _amrStatusItem;
    private readonly StatusBarItem _loginItem;
    private readonly StatusBarItem _logoItem;
    private readonly StatusBarItem _counterItem;

    [ObservableProperty]
    public partial AvaloniaList<string> DisabledItems { get; set; } = [];

    [ObservableProperty]
    private bool _disableContextMenu;
    private readonly IMessenger _messenger;
    public string Title => "Учет энергоресурсов.-> Электроэнергия.";
    public MainViewModel()
    {       
        _messenger = WeakReferenceMessenger.Default;
        SelectedCategory = Categories[0];
        _messenger.Register(this);
        _amrStatusItem = StatusBarManager.CreateStatusBarItem("git-status");
        InitializeStatusBar();
    }
    private void InitializeStatusBar()
    {       
        _amrStatusItem.ToolTip = "AMR Status";
        _amrStatusItem.Text = StatusAMR.ToString();
        _amrStatusItem.Show();
    }
    public List<CategoryBase> Categories { get; } = [
       new Category { Name = "Devices", Icon = Symbol.Home, ToolTip = "This is category 1" },
       new Category { Name = "Category 2", Icon = Symbol.Keyboard, ToolTip = "This is category 2" },
       new Category { Name = "Category 3", Icon = Symbol.Library, ToolTip = "This is category 3" },
       new Category { Name = "Category 4", Icon = Symbol.Mail, ToolTip = "This is category 4" }
    ];
    
    [ObservableProperty]
    public partial ObjectStatus StatusAMR {  get; set; } = new ();
    public void Receive(ServiceStatusItemMessage message) 
    {  
        _amrStatusItem.Text = $"{message.Item.ServiceStatus} {message.Item.Message}";
       
        StatusAMR?.Change(message.Item.ServiceStatus, message.Item.Message);
        OnPropertyChanged(nameof(StatusAMR));
    }

    [ObservableProperty]
    public partial object SelectedCategory { get; set; }
    partial void OnSelectedCategoryChanged(object? value)
    {
        SetCurrentPage();
    }
    
    [ObservableProperty] 
    public partial Control CurrentPage { get; set; }
    /// <summary>Выбирает представление, соответствующее активному пункту навигации.</summary>
    private void SetCurrentPage()
    {
        if (SelectedCategory is Category cat && cat.Name is "Devices")
        {
            //      var index = Categories.IndexOf(cat) + 1;

            if (Design.IsDesignMode)
            {
                var smpPage = $"EnergyGate.Apps.Avalonia.Client.Views.DevicesPageView";
                var pg = Activator.CreateInstance(Type.GetType(smpPage));
                var vm = Activator.CreateInstance(Type.GetType($"EnergyGate.Apps.Avalonia.Client.ViewModels.DevicesPageViewModel"));
                if (pg is Control control && vm is ViewModelBase viewModel)
                {
                   control.DataContext = viewModel;
                }
                CurrentPage = (Control) pg;
            }
            else
            {
                var pg = Default.GetRequiredService<DevicesPageView>();
             //   pg.DataContext = Default.GetRequiredService<DevicesPageViewModel>();
                CurrentPage = pg;
            }
        
          // 
            // if (pg is null)
            //{
           // var pgg = Activator.CreateInstance(Type.GetType(smpPage));
             //  var vm = Activator.CreateInstance(Type.GetType($"EnergyGate.Apps.Avalonia.Client.ViewModels.DevicesPageViewModel"));
          //   if (pgg is Control control && vm is ViewModelBase viewModel)
           // {
            //    control.DataContext = viewModel;
            //}
               
            //}
            //else CurrentPage = (Control)pg;
        }
        else if (SelectedCategory is NavigationViewItem )
        {
            var smpPage = $"HomePageView";
            var pg = Activator.CreateInstance(Type.GetType(smpPage));
            CurrentPage = (Control)pg;
        }
    }
}
/// <summary>Базовый тип элементов навигации главного окна.</summary>
public abstract class CategoryBase { }

/// <summary>Пункт навигации с названием, значком и подсказкой.</summary>
public class Category : CategoryBase
{
    public string Name { get; set; }
    public string ToolTip { get; set; }
    public Symbol Icon { get; set; }
}
/// <summary>Разделитель между группами пунктов навигации.</summary>
public class Separator : CategoryBase
{ }

/// <summary>Выбирает шаблон представления для пункта навигации или разделителя.</summary>
public class MenuItemTemplateSelector : DataTemplateSelector
{
    [Content]
    public IDataTemplate ItemTemplate { get; set; }

    public IDataTemplate SeparatorTemplate { get; set; }

    /// <summary>Возвращает шаблон элемента или шаблон-разделитель.</summary>
    protected override IDataTemplate SelectTemplateCore(object item)
    {
        return item is Separator ? SeparatorTemplate : ItemTemplate;
    }
}
