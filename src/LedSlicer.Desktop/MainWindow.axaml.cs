using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace LedSlicer.Desktop;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    public MainWindow() : this(App.ResolveViewModel()) { }
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Closed += (_, _) => viewModel.Dispose();
    }
    private async void OpenMedia(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Открыть фото или видео", AllowMultiple = false });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) await RunAsync(() => _viewModel.ImportAsync(path));
    }
    private async Task RunAsync(Func<Task> action)
    {
        if (_viewModel.IsBusy) return;
        _viewModel.IsBusy = true;
        try { await action(); }
        catch (Exception ex) { _viewModel.Status = ex.Message; }
        finally { _viewModel.IsBusy = false; }
    }
}
