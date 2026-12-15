namespace EnergyGate.Apps.Avalonia12.Client.ViewModels;

public sealed class NavigationItem
{
    private readonly Lazy<IPageViewModel> pageViewModel;

    public NavigationItem(string title, string iconGlyph, Func<IPageViewModel> pageViewModelFactory)
    {
        Title = title;
        IconGlyph = iconGlyph;
        pageViewModel = new Lazy<IPageViewModel>(pageViewModelFactory);
    }

    public string Title { get; }

    public string IconGlyph { get; }

    public IPageViewModel PageViewModel => pageViewModel.Value;
}
