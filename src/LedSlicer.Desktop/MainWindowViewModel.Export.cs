using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    public string[] Profiles => [L.T("Text0044"), L.T("Text0045"), L.T("Text0046"), L.T("Text0047")];
    public string[] AudioModes => [L.T("Text0048"), L.T("Text0049"), L.T("Text0050")];
    [ObservableProperty] private int _quality = 18;
    [ObservableProperty] private double _outputFps;
    [ObservableProperty] private int _audioIndex;
    [ObservableProperty] private int _profileIndex;
    [ObservableProperty] private double _exportPercent;
    [ObservableProperty] private string _exportStatus = L.T("Text0051");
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
        IsExporting = true; ExportPercent = 0; ExportStatus = L.T("Text0052");
        log.Write("INFO", L.F("Text0053", snapshot.Export.Profile, path));
        using var cancellation = new CancellationTokenSource(); _exportCancellation = cancellation;
        using var monitoring = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
        var generation = ++_loadGeneration;
        HasLoadHistory = true; CpuHistory = []; GpuHistory = []; CpuLoadLabel = GpuLoadLabel = L.T("Text0054");
        GpuLoadDescription = L.T("Text0055");
        var monitor = MonitorLoadAsync(generation, monitoring.Token);
        try
        {
            var started = System.Diagnostics.Stopwatch.StartNew();
            await exporter.ExportAsync(snapshot, path, new Progress<ExportProgress>(p =>
            {
                if (!ReferenceEquals(_exportCancellation, cancellation)) return;
                ExportPercent = p.Fraction * 100;
                var remaining = p.Fraction > 0.001 ? started.Elapsed.TotalSeconds * (1 - p.Fraction) / p.Fraction : 0;
                ExportStatus = L.F("Text0056", ExportPercent, p.Speed, TimeSpan.FromSeconds(Math.Clamp(remaining, 0, 31_536_000)));
            }), cancellation.Token);
            ExportPercent = 100;
            ExportStatus = L.F("Text0057", path); Status = L.T("Text0058");
            log.Write("INFO", ExportStatus);
            if (OpenExportFolder && ExportFolderRequested is { } handlers)
            {
                try
                {
                    var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
                    foreach (Func<string, Task> handler in handlers.GetInvocationList()) await handler(directory);
                }
                catch (Exception ex) { log.Write("WARN", L.T("Text0059"), ex); }
            }
        }
        catch (OperationCanceledException) { ExportStatus = L.T("Text0060"); log.Write("INFO", ExportStatus); }
        catch (Exception ex) { ExportStatus = ex.Message; ReportError(ex); }
        finally
        {
            _exportCancellation = null; IsExporting = false;
            await monitoring.CancelAsync(); await monitor;
            if (generation == _loadGeneration)
            {
                if (CpuLoadLabel == L.T("Text0054")) CpuLoadLabel = L.T("Text0061");
                if (GpuLoadLabel == L.T("Text0054")) GpuLoadLabel = L.T("Text0061");
            }
        }
    }
    [RelayCommand] private void CancelExport() => _exportCancellation?.Cancel();
}
