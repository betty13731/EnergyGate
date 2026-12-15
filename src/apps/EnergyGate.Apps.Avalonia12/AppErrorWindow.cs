using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace EnergyGate.Apps.Avalonia12.Client;

internal static class AppErrorWindow
{
    public static void Show(string message)
    {
        var dialog = new Window
        {
            Title = "Ошибка запуска EnergyGate",
            Width = 560,
            Height = 220,
            MinWidth = 400,
            MinHeight = 180,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };

        var closeButton = new Button
        {
            Content = "Закрыть",
            HorizontalAlignment = HorizontalAlignment.Right
        };
        closeButton.Click += (_, _) => dialog.Close();

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap
                },
                closeButton
            }
        };

        dialog.Show();
    }
}
