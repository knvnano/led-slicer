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
    [ObservableProperty] private string _gpuLoadDescription = "Ожидание данных GPU";
    public string LoadSamplingStatus => IsExporting ? "Общая загрузка компьютера · обновление раз в секунду · шкала 0–100%" : "Мониторинг завершён · сохранены последние 60 измерений · шкала 0–100%";
    private int _loadGeneration;
    partial void OnIsExportingChanged(bool value) => OnPropertyChanged(nameof(LoadSamplingStatus));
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
                    CpuLoadLabel = sample.Cpu is { } cpu ? $"{cpu:0}%" : "Нет данных";
                    GpuLoadLabel = sample.Gpu is { } gpu ? $"{gpu:0}%" : "Нет данных";
                    GpuLoadDescription = sample.GpuDescription;
                });
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            log.Write("WARN", "Мониторинг нагрузки недоступен. Конвертация продолжается.", ex);
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (_disposed || generation != _loadGeneration) return;
                CpuLoadLabel = GpuLoadLabel = "Нет данных";
                GpuLoadDescription = "Мониторинг недоступен на этой системе";
            });
        }
    }
}
