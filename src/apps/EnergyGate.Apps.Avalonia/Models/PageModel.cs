using Avalonia.Media.Imaging;
using EnergyGate.Common.Enums;

namespace EnergyGate.Apps.Avalonia.Client.Models;

/// <summary>Метаданные страницы, отображаемой в каталоге навигации.</summary>
public class PageModel
{
    public string Name { get; set; }
    public string Description { get; set; }
    public Bitmap Icon { get; set; }
    public PagesEnum Page { get; set; }
   
}
