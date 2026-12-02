using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    public string[] Profiles { get; } = ["PNG · точное изображение", "JPEG · изображение с потерями", "MP4 / H.264 · совместимость", "MKV / FFV1 · без потерь RGB"];
    public string[] AudioModes { get; } = ["Авто · копировать совместимый звук", "Перекодировать · AAC / FLAC", "Без звука"];
    [ObservableProperty] private int _quality = 18;
    [ObservableProperty] private double _outputFps;
    [ObservableProperty] private int _audioIndex;
    [ObservableProperty] private int _profileIndex;
    [ObservableProperty] private double _exportPercent;
    [ObservableProperty] private string _exportStatus = "Выберите профиль и файл назначения.";
    [ObservableProperty] private bool _isExporting;
    [ObservableProperty] private bool _openExportFolder = true;
    [ObservableProperty] private bool _showDirectionMarkers;
    partial void OnShowDirectionMarkersChanged(bool value)
    {
        if (Project.Export.DirectionMarkers != value) Session.Apply(Project with { Export = Project.Export with { DirectionMarkers = value } });
    }
    public event Func<string, Task>? ExportFolderRequested;
    private CancellationTokenSource? _exportCancellation;
    public string ExportExtension => ProfileIndex switch { 0 => ".png", 1 => ".jpg", 2 => ".mp4", _ => ".mkv" };
    private ExportOptions CurrentExportOptions => new((ExportProfile)Math.Clamp(ProfileIndex, 0, 3), Quality, OutputFps, (AudioMode)Math.Clamp(AudioIndex, 0, 2), ShowDirectionMarkers);
    public async Task ExportAsync(string path)
    {
        if (IsExporting) return;
        var snapshot = Project with { Slices = [.. Project.Slices], Export = CurrentExportOptions };
        IsExporting = true; ExportPercent = 0; ExportStatus = "Обработка…";
        log.Write("INFO", $"Экспорт {snapshot.Export.Profile} → {path}");
        using var cancellation = new CancellationTokenSource(); _exportCancellation = cancellation;
        using var monitoring = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
        var generation = ++_loadGeneration;
        HasLoadHistory = true; CpuHistory = []; GpuHistory = []; CpuLoadLabel = GpuLoadLabel = "Измерение…";
        GpuLoadDescription = "Ожидание данных GPU";
        var monitor = MonitorLoadAsync(generation, monitoring.Token);
        try
        {
            var started = System.Diagnostics.Stopwatch.StartNew();
            await exporter.ExportAsync(snapshot, path, new Progress<ExportProgress>(p =>
            {
                if (!ReferenceEquals(_exportCancellation, cancellation)) return;
                ExportPercent = p.Fraction * 100;
                var remaining = p.Fraction > 0.001 ? started.Elapsed.TotalSeconds * (1 - p.Fraction) / p.Fraction : 0;
                ExportStatus = $"{ExportPercent:0.0}% · {p.Speed} · осталось примерно {TimeSpan.FromSeconds(Math.Clamp(remaining, 0, 31_536_000)):hh\\:mm\\:ss}";
            }), cancellation.Token);
            ExportPercent = 100;
            ExportStatus = $"Готово: {path}"; Status = "Экспорт завершён.";
            log.Write("INFO", ExportStatus);
            if (OpenExportFolder && ExportFolderRequested is { } handlers)
            {
                try
                {
                    var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
                    foreach (Func<string, Task> handler in handlers.GetInvocationList()) await handler(directory);
                }
                catch (Exception ex) { log.Write("WARN", "Файл экспортирован, но не удалось открыть папку экспорта.", ex); }
            }
        }
        catch (OperationCanceledException) { ExportStatus = "Экспорт отменён. Итоговый файл не создан."; log.Write("INFO", ExportStatus); }
        catch (Exception ex) { ExportStatus = ex.Message; ReportError(ex); }
        finally
        {
            _exportCancellation = null; IsExporting = false;
            await monitoring.CancelAsync(); await monitor;
            if (generation == _loadGeneration)
            {
                if (CpuLoadLabel == "Измерение…") CpuLoadLabel = "Нет данных";
                if (GpuLoadLabel == "Измерение…") GpuLoadLabel = "Нет данных";
            }
        }
    }
    [RelayCommand] private void CancelExport() => _exportCancellation?.Cancel();
}
