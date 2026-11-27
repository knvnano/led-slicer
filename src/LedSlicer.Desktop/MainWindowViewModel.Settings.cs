using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    [ObservableProperty] private string _ffmpegPath = "ffmpeg";
    [ObservableProperty] private string _ffprobePath = "ffprobe";
    [ObservableProperty] private int _previewWidth = 1600;
    [ObservableProperty] private int _snapSize = 1;
    [ObservableProperty] private bool _animations = true;
    [ObservableProperty] private string _toolsInfo = "Версия FFmpeg ещё не проверена.";
    [ObservableProperty] private string _settingsStatus = "Настройки сохраняются для текущего пользователя.";
    [ObservableProperty] private string _logSearch = "";
    [ObservableProperty] private int _logLevelIndex;
    [ObservableProperty] private string _logText = "";
    public string[] LogLevels { get; } = ["Все уровни", "INFO", "WARN", "ERROR", "DEBUG"];
    public string VersionInfo => $"Led Slicer {typeof(MainWindowViewModel).Assembly.GetName().Version?.ToString(3)} · {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} · {System.Runtime.InteropServices.RuntimeInformation.OSDescription}";
    public event Action<bool>? AnimationsChanged;
    private bool _disposed;
    private void InitializeSettings()
    {
        var current = Settings.Current;
        FfmpegPath = current.FfmpegPath; FfprobePath = current.FfprobePath;
        PreviewWidth = current.PreviewMaxWidth; SnapSize = current.SnapSize; Animations = current.Animations;
    }
    [RelayCommand] private async Task SaveSettingsAsync()
    {
        if (IsPlaying || IsExporting || IsBusy) { SettingsStatus = "Дождитесь завершения текущей операции."; return; }
        try
        {
            await Settings.SaveAsync(new(FfmpegPath.Trim(), FfprobePath.Trim(), PreviewWidth, Animations, SnapSize));
            FfmpegPath = Settings.Current.FfmpegPath; FfprobePath = Settings.Current.FfprobePath;
            AnimationsChanged?.Invoke(Animations); OnPropertyChanged(nameof(Settings));
            SettingsStatus = "Настройки сохранены."; log.Write("INFO", SettingsStatus);
        }
        catch (Exception ex) { SettingsStatus = ex.Message; ReportError(ex); }
    }
    [RelayCommand] private async Task CheckToolsAsync()
    {
        try { var tools = await probe.CheckToolsAsync(); ToolsInfo = tools.FfmpegVersion + "\n" + tools.FfprobeVersion; DismissError(); Status = "FFmpeg и ffprobe доступны."; log.Write("INFO", ToolsInfo); }
        catch (Exception ex) { ToolsInfo = ex.Message; ReportError(ex); }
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
