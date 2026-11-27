using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    public string[] Profiles { get; } = ["PNG · точное изображение", "JPEG · изображение с потерями"];
    [ObservableProperty] private int _profileIndex;
    [ObservableProperty] private double _exportPercent;
    [ObservableProperty] private string _exportStatus = "Выберите профиль и файл назначения.";
    [ObservableProperty] private bool _isExporting;
    private CancellationTokenSource? _exportCancellation;
    public string ExportExtension => ProfileIndex == 0 ? ".png" : ".jpg";
    public async Task ExportAsync(string path)
    {
        if (IsExporting) return;
        var snapshot = Project with { Slices = [.. Project.Slices], Export = new((ExportProfile)ProfileIndex) };
        IsExporting = true; ExportPercent = 0; ExportStatus = "Обработка…";
        using var cancellation = new CancellationTokenSource(); _exportCancellation = cancellation;
        try
        {
            await exporter.ExportAsync(snapshot, path, new Progress<ExportProgress>(p => ExportPercent = p.Fraction * 100), cancellation.Token);
            ExportStatus = $"Готово: {path}"; Status = "Экспорт завершён.";
        }
        catch (OperationCanceledException) { ExportStatus = "Экспорт отменён. Итоговый файл не создан."; }
        catch (Exception ex) { ExportStatus = ex.Message; Status = "Не удалось выполнить экспорт."; }
        finally { _exportCancellation = null; IsExporting = false; }
    }
    [RelayCommand] private void CancelExport() => _exportCancellation?.Cancel();
}
