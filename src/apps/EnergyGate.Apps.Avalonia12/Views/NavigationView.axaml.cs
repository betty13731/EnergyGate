using System.Collections;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Data;

namespace EnergyGate.Apps.Avalonia12.Client.Views;

public class NavigationView : TemplatedControl
{
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<NavigationView, IEnumerable?>(nameof(ItemsSource));

    public static readonly StyledProperty<object?> SelectedItemProperty =
        AvaloniaProperty.Register<NavigationView, object?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> PageTitleProperty =
        AvaloniaProperty.Register<NavigationView, string?>(nameof(PageTitle));

    public static readonly StyledProperty<object?> PageContentProperty =
        AvaloniaProperty.Register<NavigationView, object?>(nameof(PageContent));

    public IEnumerable? ItemsSource
    {
        get => GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public object? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    public string? PageTitle
    {
        get => GetValue(PageTitleProperty);
        set => SetValue(PageTitleProperty, value);
    }

    public object? PageContent
    {
        get => GetValue(PageContentProperty);
        set => SetValue(PageContentProperty, value);
    }
}
