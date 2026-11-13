using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Threading;
using EnergyGate.Clients.Common.ViewModels;

namespace EnergyGate.Apps.Avalonia.Client.ViewModels;
/// <summary>Подготавливает иерархический источник данных для страницы устройств.</summary>
public partial class DevicesPageViewModel : ViewModelBase
{
    public AMRViewModel AMRContext { get; } = new(action => Dispatcher.UIThread.Post(action));
    public HierarchicalTreeDataGridSource<DeviceItemViewModel> Source { get; }
    public string Title => "Опрос электросчетчиков.";
    private HierarchicalTreeDataGridSource<DeviceItemViewModel> ViewModelInit
    {
        get
        {              
            var source = new HierarchicalTreeDataGridSource<DeviceItemViewModel>(AMRContext.DeviceItems)
            {
                Columns =
                {
                    new HierarchicalExpanderColumn<DeviceItemViewModel>(
                         new TemplateColumn<DeviceItemViewModel>(
                            "Description",
                            "DescriptionCell"
                        ),
                        x => x.Children,                      
                        x => x.HasChildren,
                        x => x.IsExpanded
                        //  x => x.IsSelected
                        ),
                        new TemplateColumn<DeviceItemViewModel>(
                            "Status",
                            "StatusCell",
                            null,
                            new GridLength( 1,GridUnitType.Auto)
                        ),
                 
                     new TemplateColumn<DeviceItemViewModel>(
                         "Message",
                    new FuncDataTemplate<DeviceItemViewModel>((model, scope) =>
                        new TextBox {  [!TextBlock.TextProperty] = new Binding("FullMessage"), }
                     )
                    )
                }
            };
          
            source.RowSelection!.SingleSelect = false;
            return source;
        }
    }
    public DevicesPageViewModel()
    {       
        Source = ViewModelInit;
    }   
}