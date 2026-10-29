using System.Windows;
using System.Windows.Documents;

namespace Steampower.Wpf.Views.Dialogs;

public partial class ReportPreviewWindow : Window
{
    private readonly Func<Task> printAsync;

    public ReportPreviewWindow(string title, IDocumentPaginatorSource document, Func<Task> printAsync)
    {
        InitializeComponent();
        Title = $"Предпросмотр: {title}";
        PreviewDocumentViewer.Document = document;
        this.printAsync = printAsync;
    }

    public async Task ShowAsync(Window owner)
    {
        Owner = owner;
        var ownerWasEnabled = owner.IsEnabled;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler closedHandler = (_, _) => closed.TrySetResult();
        Closed += closedHandler;

        owner.IsEnabled = false;
        try
        {
            Show();
            await closed.Task;
        }
        finally
        {
            Closed -= closedHandler;
            if (!owner.Dispatcher.HasShutdownStarted) owner.IsEnabled = ownerWasEnabled;
        }
    }

    private async void Print_Click(object sender, RoutedEventArgs e) => await printAsync();
}
