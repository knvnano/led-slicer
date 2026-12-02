using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;
using LedSlicer.Infrastructure;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    [ObservableProperty] private string _ffmpegPath = "ffmpeg";
    [ObservableProperty] private string _ffprobePath = "ffprobe";
    [ObservableProperty] private int _previewWidth = 1600;
    [ObservableProperty] private int _snapSize = 1;
    [ObservableProperty] private bool _animations = true;
    [ObservableProperty] private string _toolsInfo = L.T("Text0066");
    [ObservableProperty] private string _settingsStatus = L.T("Text0067");
    [ObservableProperty] private string _logSearch = "";
    [ObservableProperty] private int _logLevelIndex;
    [ObservableProperty] private string _logText = "";
    [ObservableProperty] private bool _engineMissing;
    public string FfmpegDownloadUrl => "https://ffmpeg.org/download.html";
    public string FfmpegInstallDirectory => MediaToolLocator.UserToolsDirectory;
    public string FfmpegInstallInstructions => L.F("Text0070", (OperatingSystem.IsWindows() ? L.T("Text0068") : L.T("Text0069")), FfmpegInstallDirectory)
        + (OperatingSystem.IsWindows() ? "" : L.T("Text0071"));
    private Task? _startupToolsCheck;
    public Task CheckStartupToolsAsync() => _startupToolsCheck ??= CheckToolsAsync();
    public string GetFfmpegDirectory()
    {
        var path = MediaToolLocator.Resolve(FfmpegPath, "ffmpeg");
        return File.Exists(path) ? Path.GetDirectoryName(Path.GetFullPath(path))! : FfmpegInstallDirectory;
    }
    public string[] LogLevels => [L.T("Text0072"), "INFO", "WARN", "ERROR", "DEBUG"];
    public string VersionInfo => $"Led Slicer {typeof(MainWindowViewModel).Assembly.GetName().Version?.ToString(3)} · {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} · {System.Runtime.InteropServices.RuntimeInformation.OSDescription}";
    public event Action<bool>? AnimationsChanged;
    private bool _disposed;
    private void InitializeSettings()
    {
        var current = Settings.Current;
        L.Instance.SetLanguage(current.Language);
        FfmpegPath = current.FfmpegPath; FfprobePath = current.FfprobePath;
        PreviewWidth = current.PreviewMaxWidth; SnapSize = current.SnapSize; Animations = current.Animations;
    }
    [RelayCommand] private async Task SaveSettingsAsync()
    {
        if (IsPlaying || IsExporting || IsBusy) { SettingsStatus = L.T("Text0073"); return; }
        try
        {
            await Settings.SaveAsync(new(FfmpegPath.Trim(), FfprobePath.Trim(), PreviewWidth, Animations, SnapSize, L.Instance.Language));
            FfmpegPath = Settings.Current.FfmpegPath; FfprobePath = Settings.Current.FfprobePath;
            AnimationsChanged?.Invoke(Animations); OnPropertyChanged(nameof(Settings));
            SettingsStatus = L.T("Text0074"); log.Write("INFO", SettingsStatus);
        }
        catch (Exception ex) { SettingsStatus = ex.Message; ReportError(ex); }
    }
    [RelayCommand] private async Task CheckToolsAsync()
    {
        try
        {
            var tools = await probe.CheckToolsAsync();
            if (_disposed) return;
            ToolsInfo = tools.FfmpegVersion + "\n" + tools.FfprobeVersion;
            FfmpegPath = Settings.Current.FfmpegPath; FfprobePath = Settings.Current.FfprobePath;
            EngineMissing = false; if (ErrorNeedsSettings) DismissError();
            Status = L.T("Text0075"); log.Write("INFO", ToolsInfo);
        }
        catch (Exception ex)
        {
            if (_disposed) return;
            ToolsInfo = ex.Message; ReportError(ex); EngineMissing = true; ErrorNeedsSettings = true;
            ErrorMessage = L.T("Text0076");
        }
    }
    partial void OnLogSearchChanged(string value) => RefreshLogs();
    partial void OnLogLevelIndexChanged(int value) => RefreshLogs();
    private void LogAdded(LogEntry entry) => Dispatcher.UIThread.Post(() => { if (!_disposed) RefreshLogs(); });
    private void RefreshLogs()
    {
        var level = LogLevelIndex is > 0 and < 5 ? LogLevels[LogLevelIndex] : null;
        LogText = string.Join("\n", log.Entries.Where(x => (level is null || x.Level == level) &&
            (string.IsNullOrWhiteSpace(LogSearch) || x.Message.Contains(LogSearch, StringComparison.OrdinalIgnoreCase)))
            .TakeLast(300).Select(x => $"{x.Time:HH:mm:ss.fff} [{x.Level}] {x.Message}"));
    }
    public string AllLogs => string.Join("\n", log.Entries.Select(x => $"{x.Time:O} [{x.Level}] {x.Message}"));
}
