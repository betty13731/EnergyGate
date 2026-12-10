using Avalonia;
using Avalonia.Controls;

namespace Steampower.Avalonia.Controls;

public partial class TreeNodeCell : UserControl
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<TreeNodeCell, string?>(nameof(Text));

    public static readonly StyledProperty<string?> SignProperty =
        AvaloniaProperty.Register<TreeNodeCell, string?>(nameof(Sign));

    public TreeNodeCell()
    {
        InitializeComponent();
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string? Sign
    {
        get => GetValue(SignProperty);
        set => SetValue(SignProperty, value);
    }
}
