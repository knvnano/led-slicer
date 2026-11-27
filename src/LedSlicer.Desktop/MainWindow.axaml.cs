using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Input.Platform;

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
        viewModel.Initialize();
        viewModel.AnimationsChanged += ApplyAnimations;
        Opened += (_, _) => ApplyAnimations(viewModel.Animations);
        SourceCanvas.SliceSelected += viewModel.SelectSlice;
        OutputCanvas.SliceSelected += viewModel.SelectSlice;
        SourceCanvas.SliceEdited += viewModel.EditSlice;
        OutputCanvas.SliceEdited += viewModel.EditSlice;
        SourceCanvas.RegionCreated += viewModel.CreateSlice;
        KeyDown += (_, e) =>
        {
            if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) && e.Key == Avalonia.Input.Key.Z) { viewModel.Session.Undo(); e.Handled = true; }
            if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) && e.Key == Avalonia.Input.Key.Y) { viewModel.Session.Redo(); e.Handled = true; }
        };
        Closed += (_, _) => viewModel.Dispose();
    }
    private void GoExport(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Navigation.SelectedIndex = 1;
    private async void ExportFile(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel.IsExporting) return;
        var errors = _viewModel.Project.Validate();
        if (errors.Length > 0) { _viewModel.ExportStatus = string.Join("\n", errors); return; }
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = "Экспорт раскладки", SuggestedFileName = "led-output" + _viewModel.ExportExtension, DefaultExtension = _viewModel.ExportExtension.TrimStart('.') });
        if (file?.TryGetLocalPath() is { } path) await _viewModel.ExportAsync(path);
    }
    private void FitViews(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { SourceCanvas.Fit(); OutputCanvas.Fit(); }
    private async void SaveProject(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = "Сохранить проект", SuggestedFileName = "project.ledslicer.json", DefaultExtension = "ledslicer.json" });
        if (file?.TryGetLocalPath() is { } path) await RunAsync(async () => { await _viewModel.SaveAsync(path); _viewModel.Session.MarkSaved(); _viewModel.Status = "Проект сохранён."; });
    }
    private async void OpenProject(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Открыть проект", FileTypeFilter = [new("Led Slicer") { Patterns = ["*.ledslicer.json", "*.json"] }] });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) await RunAsync(() => _viewModel.LoadProjectAsync(path));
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
        catch (Exception ex) { _viewModel.ReportError(ex); }
        finally { _viewModel.IsBusy = false; }
    }
    private void ApplyAnimations(bool enabled)
    {
        foreach (var presenter in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(Navigation).OfType<Avalonia.Controls.Presenters.ContentPresenter>())
            presenter.Transitions = enabled ? new Avalonia.Animation.Transitions { new Avalonia.Animation.BrushTransition { Property = Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, Duration = TimeSpan.FromMilliseconds(180) } } : null;
    }
    private async void PickTool(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "Выбрать исполняемый файл FFmpeg / ffprobe" });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            if ((sender as Button)?.Tag?.ToString() == "ffmpeg") _viewModel.FfmpegPath = path;
            else _viewModel.FfprobePath = path;
        }
    }
    private async void CopyLog(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try { if (Clipboard is { } clipboard) { await clipboard.SetTextAsync(_viewModel.LogText); _viewModel.Status = "Журнал скопирован."; } }
        catch (Exception ex) { _viewModel.ReportError(ex); }
    }
    private async void SaveLog(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = "Сохранить журнал", SuggestedFileName = "ledslicer.log", DefaultExtension = "log" });
        if (file?.TryGetLocalPath() is { } path) await RunAsync(() => File.WriteAllTextAsync(path, _viewModel.AllLogs));
    }
}
