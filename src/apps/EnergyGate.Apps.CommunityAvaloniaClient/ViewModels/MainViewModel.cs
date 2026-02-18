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
//public static void Sort<T>(this ObservableCollection<T> collection, Func<T, T> keySelector) where T : IComparable
//{
//    List<T> sorted = collection.OrderBy(keySelector).ToList();
//    for (int i = 0; i < sorted.Count(); i++)
//        collection.Move(collection.IndexOf(sorted[i]), i);
//}


public partial class MainViewModel : ViewModelBase
{   
    private readonly IMessenger _messenger;
    
    public MainViewModel()
    {

        _messenger = WeakReferenceMessenger.Default;
        SelectedCategory = Categories[0];
    }
    public MainViewModel(IMessenger messenger)
    {
     
        _messenger = messenger;
        SelectedCategory = Categories[0];
    }
   
    public List<CategoryBase> Categories { get; } = new List<CategoryBase>()
    {
       new Category { Name = "Devices", Icon = Symbol.Home, ToolTip = "This is category 1" },
       new Category { Name = "Category 2", Icon = Symbol.Keyboard, ToolTip = "This is category 2" },
       new Category { Name = "Category 3", Icon = Symbol.Library, ToolTip = "This is category 3" },
       new Category { Name = "Category 4", Icon = Symbol.Mail, ToolTip = "This is category 4" }
    };

   [ObservableProperty]
    public partial object SelectedCategory { get; set; }

    partial void OnSelectedCategoryChanged(object? value)
    {
        SetCurrentPage();
    }
    [ObservableProperty] 
    public partial Control CurrentPage { get; set; } = new DevicesPageView();

    private void SetCurrentPage()
    {
        if (SelectedCategory is Category cat && cat.Name is "Devices")
        {
            //      var index = Categories.IndexOf(cat) + 1;
            var smpPage = $"EnergyGate.Apps.CommunityAvaloniaClient.Views.DevicesPageView";

          //  var pg = Default.GetRequiredService<DevicesPageView>();
           // if (pg is null)
            //{
               var pgg = Activator.CreateInstance(Type.GetType(smpPage));
                CurrentPage = (Control)pgg;
            //}
            //else CurrentPage = (Control)pg;
        }
        else if (SelectedCategory is NavigationViewItem nvi)
        {
            var smpPage = $"HomePageView";
            var pg = Activator.CreateInstance(Type.GetType(smpPage));
            CurrentPage = (Control)pg;
        }
    }
}

public abstract class CategoryBase { }
public class Category : CategoryBase
{
    public string Name { get; set; }
    public string ToolTip { get; set; }
    public Symbol Icon { get; set; }
}

public class Separator : CategoryBase
{

}

public class MenuItemTemplateSelector : DataTemplateSelector
{
    [Content]
    public IDataTemplate ItemTemplate { get; set; }

    public IDataTemplate SeparatorTemplate { get; set; }

    protected override IDataTemplate SelectTemplateCore(object item)
    {
        return item is Separator ? SeparatorTemplate : ItemTemplate;
    }
}
