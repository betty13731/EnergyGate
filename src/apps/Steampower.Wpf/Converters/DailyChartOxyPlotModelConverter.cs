using System.Globalization;
using System.Windows.Data;
using EnergyGate.Clients.Common.Services.Steampower;
using EnergyGate.Clients.Common.ViewModels.Steampower;

namespace Steampower.Wpf.Converters;

public class DailyChartOxyPlotModelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not DailyChartData data)
            return null;
        return DailyChartPlotModelFactory.Create(data);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
