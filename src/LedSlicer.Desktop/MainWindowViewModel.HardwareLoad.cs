using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    [ObservableProperty] private bool _hasLoadHistory;
    [ObservableProperty] private double?[] _cpuHistory = [];
    [ObservableProperty] private double?[] _gpuHistory = [];
    [ObservableProperty] private string _cpuLoadLabel = "—";
    [ObservableProperty] private string _gpuLoadLabel = "—";
    [ObservableProperty] private string _gpuLoadDescription = L.T("Text0055");
    public string LoadSamplingStatus => IsExporting ? L.T("Text0062") : L.T("Text0063");
    private int _loadGeneration;
    partial void OnIsExportingChanged(bool value) { OnPropertyChanged(nameof(LoadSamplingStatus)); NotifyBatchState(); }
    private async Task MonitorLoadAsync(int generation, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var sample in hardwareLoad.WatchAsync(cancellationToken).ConfigureAwait(false))
            {
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (_disposed || generation != _loadGeneration || cancellationToken.IsCancellationRequested) return;
                    CpuHistory = CpuHistory.TakeLast(59).Append(sample.Cpu).ToArray();
                    GpuHistory = GpuHistory.TakeLast(59).Append(sample.Gpu).ToArray();
                    CpuLoadLabel = sample.Cpu is { } cpu ? $"{cpu:0}%" : L.T("Text0061");
                    GpuLoadLabel = sample.Gpu is { } gpu ? $"{gpu:0}%" : L.T("Text0061");
                    GpuLoadDescription = sample.GpuDescription;
                });
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            log.Write("WARN", L.T("Text0064"), ex);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (_disposed || generation != _loadGeneration) return;
                CpuLoadLabel = GpuLoadLabel = L.T("Text0061");
                GpuLoadDescription = L.T("Text0065");
            });
        }
    }
}
