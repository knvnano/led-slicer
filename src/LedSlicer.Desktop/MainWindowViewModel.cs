using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using LedSlicer.Application;
using LedSlicer.Domain;
using CommunityToolkit.Mvvm.Input;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel(ProjectSession session, IMediaProbeService probe,
    IPreviewService preview, IProjectStore store, ISettingsService settings, IExportService exporter, ILogFeed log, IPlaybackService playback, IHardwareLoadService hardwareLoad, IBatchExportService? batchExporter = null) : ObservableObject, IDisposable
{
    public ProjectSession Session { get; } = session;
    public ISettingsService Settings { get; } = settings;
    [ObservableProperty] private Bitmap? _previewBitmap;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _status = L.T("Text0022");
    [ObservableProperty] private string _sourceInfo = L.T("Text0023");
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = "";
    [ObservableProperty] private bool _errorNeedsSettings;
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    [RelayCommand] private void DismissError() { ErrorMessage = ""; ErrorNeedsSettings = false; }
    public async Task ImportAsync(string path)
    {
        PausePlayback();
        DismissError(); Status = L.T("Text0024");
        var source = await probe.ProbeAsync(path);
        await LoadStillPreviewAsync(source);
        EngineMissing = false;
        var replacing = Session.Current.Source is not null || Session.Current.Slices.Length > 0 || Session.IsDirty;
        if (replacing)
            Session.Apply(Session.Current with { Source = source, Export = CurrentExportOptions });
        else
            Session.Reset(new SlicerProject { Source = source, Name = Path.GetFileNameWithoutExtension(path),
            CanvasWidth = source.Width, CanvasHeight = source.Height,
            Export = new(source.IsImage ? ExportProfile.Png : ExportProfile.H264),
            Slices = [Slice.Create("A", new(0, 0, source.Width, source.Height), 0, 0)] }, true);
        SourceInfo = $"{Path.GetFileName(path)} · {source.Width} × {source.Height} · {(source.IsImage ? L.T("Text0025") : L.F("Text0026", source.DurationSeconds))}";
        Status = L.T(replacing
            ? Project.Slices.Any(x => !x.Source.Fits(source.Width, source.Height)) ? "SourceReplacedOutside" : "SourceReplaced"
            : "Text0027");
        UpdateTimeline();
        ProfileIndex = (int)Session.Current.Export.Profile;
        log.Write("INFO", L.F("Text0028", path, source.Width, source.Height));
    }
    public Task SaveAsync(string path) => store.SaveAsync(path, Session.Current with { Export = CurrentExportOptions });
    private async Task LoadStillPreviewAsync(LedSlicer.Domain.MediaSource source)
    {
        if (!source.IsImage) { var old = PreviewBitmap; PreviewBitmap = null; old?.Dispose(); return; }
        var bytes = await preview.GetFrameAsync(source, 0);
        using var stream = new MemoryStream(bytes); ReplacePreview(new Bitmap(stream));
    }
    public void ReportError(Exception exception)
    {
        Status = exception.Message; ErrorMessage = exception.Message;
        ErrorNeedsSettings = exception is MediaToolUnavailableException;
        log.Write("ERROR", exception.Message, exception);
    }
    public void Dispose()
    {
        _disposed = true; log.Added -= LogAdded; PausePlayback(); _exportCancellation?.Cancel(); Session.Changed -= RefreshProject;
        _batchImportCancellation?.Cancel();
        L.Instance.Changed -= LanguageChanged;
        playback.FrameReady -= PlaybackFrameReady; playback.StateChanged -= PlaybackStateChanged; playback.Failed -= PlaybackFailed; playback.Dispose();
        var bitmap = PreviewBitmap; PreviewBitmap = null; bitmap?.Dispose();
    }
}
