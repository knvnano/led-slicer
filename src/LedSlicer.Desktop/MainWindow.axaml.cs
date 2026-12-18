using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Input.Platform;
using Avalonia.Input;
using Avalonia.Layout;

namespace LedSlicer.Desktop;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private bool _spaceDown;
    public MainWindow() : this(App.ResolveViewModel()) { }
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        AddHandler(KeyDownEvent, async (_, e) =>
        {
            if (e.Key != Key.Space || e.KeyModifiers != KeyModifiers.None) return;
            var focused = FocusManager?.GetFocusedElement() as Avalonia.Visual;
            if (focused is not null && Avalonia.VisualTree.VisualExtensions.GetSelfAndVisualAncestors(focused).Any(x => x is TextBox or NumericUpDown)) return;
            if (!viewModel.CanPlayback) return;
            e.Handled = true;
            if (_spaceDown) return;
            _spaceDown = true;
            try { await viewModel.TogglePlaybackAsync(); }
            catch (Exception ex) { viewModel.ReportError(ex); }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => { if (e.Key == Key.Space) { _spaceDown = false; } }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        Deactivated += (_, _) => _spaceDown = false;
        PlaybackLocator.AddHandler(PointerPressedEvent, (_, _) => viewModel.SetPlaybackScrubbing(true), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        PlaybackLocator.AddHandler(PointerReleasedEvent, (_, _) => viewModel.SetPlaybackScrubbing(false), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        PlaybackLocator.PointerCaptureLost += (_, _) => viewModel.SetPlaybackScrubbing(false);
        viewModel.PropertyChanged += ViewModelPropertyChanged;
        viewModel.Initialize();
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DropEvent, OnMediaDrop);
        Closing += OnClosing;
        viewModel.AnimationsChanged += ApplyAnimations;
        Opened += async (_, _) => { ApplyAnimations(viewModel.Animations); await viewModel.CheckStartupToolsAsync(); };
        SourceCanvas.SliceSelected += SelectFromCanvas;
        OutputCanvas.SliceSelected += SelectFromCanvas;
        viewModel.ExportFolderRequested += OpenExportDirectoryAsync;
        SourceCanvas.SliceEdited += viewModel.EditSlice;
        SourceCanvas.SlicesEdited += viewModel.EditSlices;
        OutputCanvas.SliceEdited += viewModel.EditSlice;
        SourceCanvas.RegionCreated += viewModel.CreateSlice;
        KeyDown += (_, e) =>
        {
            if (viewModel.IsBusy) return;
            if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) && e.Key == Avalonia.Input.Key.Z) { viewModel.UndoCommand.Execute(null); e.Handled = true; }
            if (e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control) && e.Key == Avalonia.Input.Key.Y) { viewModel.RedoCommand.Execute(null); e.Handled = true; }
        };
        Closed += (_, _) => { viewModel.ExportFolderRequested -= OpenExportDirectoryAsync; viewModel.PropertyChanged -= ViewModelPropertyChanged; viewModel.Dispose(); };
    }
    private void SelectFromCanvas(Guid? id)
    {
        _viewModel.SelectSlice(id);
        if (id is { } selected) Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_viewModel.SelectedId == selected) LayersList.CenterCard(selected);
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }
    private async Task OpenExportDirectoryAsync(string path)
    {
        if (!await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path))) throw new IOException(L.T("Text0006") + path);
    }
    private void ViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.IsExporting) && _viewModel.IsExporting && Navigation.SelectedIndex == 1)
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_viewModel.IsBatchMode) BatchQueuePanel.BringIntoView(); else ExportProgressPanel.BringIntoView(); }, Avalonia.Threading.DispatcherPriority.Loaded);
    }
    private void GoExport(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Navigation.SelectedIndex = 1;
    private void GoSettings(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Navigation.SelectedIndex = 2;
    private async void OpenExternalLink(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is not string address || !Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme != "https") return;
        try { if (!await Launcher.LaunchUriAsync(uri)) throw new IOException(L.T("Text0007")); }
        catch (Exception ex) { _viewModel.ReportError(ex); }
    }
    private async void OpenFfmpegDirectory(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var path = (sender as Button)?.Tag?.ToString() == "install" ? _viewModel.FfmpegInstallDirectory : _viewModel.GetFfmpegDirectory();
            Directory.CreateDirectory(path);
            if (!await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path))) throw new IOException(L.T("Text0006") + path);
        }
        catch (Exception ex) { _viewModel.ReportError(ex); }
    }
    private async void DownloadFfmpeg(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            if (!await Launcher.LaunchUriAsync(new Uri(_viewModel.FfmpegDownloadUrl))) throw new IOException(L.T("Text0007"));
        }
        catch (Exception ex) { _viewModel.ReportError(ex); }
    }
    private void CanvasNumberFinished(object? sender, EventArgs e) => _viewModel.ApplyCanvasCommand.Execute(null);
    private async void ExportFile(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_viewModel.IsExporting) return;
        var errors = _viewModel.Project.Validate();
        if (errors.Length > 0) { _viewModel.ExportStatus = string.Join("\n", errors); return; }
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = L.T("Text0008"), SuggestedFileName = "led-output" + _viewModel.ExportExtension, DefaultExtension = _viewModel.ExportExtension.TrimStart('.') });
        if (file?.TryGetLocalPath() is { } path) await _viewModel.ExportAsync(path);
    }
    private void FitViews(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { SourceCanvas.Fit(); OutputCanvas.Fit(); }
    private async void SaveProject(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = L.T("Text0009"), SuggestedFileName = "project.ledslicer.json", DefaultExtension = "ledslicer.json" });
        if (file?.TryGetLocalPath() is { } path) await RunAsync(async () => { await _viewModel.SaveAsync(path); _viewModel.Session.MarkSaved(); _viewModel.Status = L.T("Text0010"); });
    }
    private async void OpenProject(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!await ConfirmDiscardAsync()) return;
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = L.T("Text0011"), FileTypeFilter = [new("Led Slicer") { Patterns = ["*.ledslicer.json", "*.json"] }] });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) await RunAsync(() => _viewModel.LoadProjectAsync(path));
    }
    private async void OpenMedia(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = L.T("Text0012"), AllowMultiple = false });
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
    private async void RelinkSource(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = L.T("Text0013") });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) await RunAsync(() => _viewModel.RelinkSourceAsync(path));
    }
    private async void OnMediaDrop(object? sender, DragEventArgs e)
    {
        if (_viewModel.IsBatchMode && Navigation.SelectedIndex == 1)
        {
            e.Handled = true;
            await _viewModel.AddBatchPathsAsync(e.DataTransfer.TryGetFiles()?.Select(x => x.TryGetLocalPath()).OfType<string>() ?? []);
            return;
        }
        var path = e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.TryGetLocalPath();
        if (path is null) return;
        var isProject = path.EndsWith(".ledslicer.json", StringComparison.OrdinalIgnoreCase);
        if (isProject && !await ConfirmDiscardAsync()) return;
        await RunAsync(() => isProject ? _viewModel.LoadProjectAsync(path) : _viewModel.ImportAsync(path));
        e.Handled = true;
    }
    private bool _allowClose;
    private async void AddBatchFiles(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!_viewModel.CanAddBatch) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new() { Title = L.T("BatchPickFiles"), AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType(L.T("BatchTitle")) { Patterns = ["*.mp4", "*.mkv", "*.mov", "*.avi", "*.webm", "*.m4v", "*.mxf", "*.ts", "*.wmv"] }] });
            await _viewModel.AddBatchPathsAsync(files.Select(x => x.TryGetLocalPath()).OfType<string>());
        }
        catch (Exception ex) { _viewModel.ReportError(ex); }
    }
    private async void PickBatchFolder(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (!_viewModel.CanEditBatch) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new() { Title = L.T("BatchPickFolder"), AllowMultiple = false });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path && _viewModel.CanEditBatch) _viewModel.BatchOutputDirectory = path;
        }
        catch (Exception ex) { _viewModel.ReportError(ex); }
    }
    private bool _confirmingClose;
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_viewModel.IsBusy) { e.Cancel = true; _viewModel.Status = L.T("Text0014"); return; }
        if (_allowClose || (!_viewModel.Session.IsDirty && !_viewModel.IsExporting)) return;
        e.Cancel = true;
        if (_confirmingClose) return;
        _confirmingClose = true;
        try
        {
            if (!await ConfirmDiscardAsync(_viewModel.IsExporting ? L.T("Text0015") : null)) return;
            _viewModel.CancelExportCommand.Execute(null);
            while (_viewModel.IsExporting) await Task.Delay(50);
            _allowClose = true; Close();
        }
        finally { _confirmingClose = false; }
    }
    private async Task<bool> ConfirmDiscardAsync(string? message = null)
    {
        if (message is null && !_viewModel.Session.IsDirty) return true;
        var dialog = new Window { Title = "Led Slicer", Width = 460, Height = 210, CanResize = false, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var cancel = new Button { Content = L.T("Text0016"), HorizontalAlignment = HorizontalAlignment.Right };
        var proceed = new Button { Content = L.T("Text0017"), HorizontalAlignment = HorizontalAlignment.Right };
        cancel.Click += (_, _) => dialog.Close(false); proceed.Click += (_, _) => dialog.Close(true);
        dialog.Content = new StackPanel { Margin = new Avalonia.Thickness(24), Spacing = 16, Children =
            { new TextBlock { Text = message ?? L.T("Text0018"), TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, proceed } } } };
        return await dialog.ShowDialog<bool>(this);
    }
    private void ApplyAnimations(bool enabled)
    {
        Classes.Set("animate", enabled);
    }
    private async void PickTool(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new() { Title = L.T("Text0019") });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            if ((sender as Button)?.Tag?.ToString() == "ffmpeg") _viewModel.FfmpegPath = path;
            else _viewModel.FfprobePath = path;
        }
    }
    private async void CopyLog(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try { if (Clipboard is { } clipboard) { await clipboard.SetTextAsync(_viewModel.LogText); _viewModel.Status = L.T("Text0020"); } }
        catch (Exception ex) { _viewModel.ReportError(ex); }
    }
    private async void SaveLog(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new() { Title = L.T("Text0021"), SuggestedFileName = "ledslicer.log", DefaultExtension = "log" });
        if (file?.TryGetLocalPath() is { } path) await RunAsync(() => File.WriteAllTextAsync(path, _viewModel.AllLogs));
    }
}
