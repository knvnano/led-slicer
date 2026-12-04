using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    private readonly IBatchExportService _batchService = batchExporter ?? new LedSlicer.Infrastructure.BatchExportService(probe, exporter);
    public ObservableCollection<BatchJobViewModel> BatchJobs { get; } = [];
    public string[] ExportModes => [L.T("BatchModeSingle"), L.T("BatchModeQueue")];
    public string[] BatchProfiles => [L.T("Text0046"), L.T("Text0047")];
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsBatchMode))] private int _exportModeIndex;
    [ObservableProperty] private int _batchProfileIndex;
    [ObservableProperty] private string _batchOutputDirectory = "";
    [ObservableProperty] private bool _isBatchAdding;
    [ObservableProperty] private bool _batchStopRequested;
    private BatchControl? _batchControl;
    private CancellationTokenSource? _batchImportCancellation;
    private int _batchGeneration;
    public bool IsBatchMode => ExportModeIndex == 1;
    public bool IsBatchRunning => IsExporting && _batchControl is not null;
    public bool HasBatchJobs => BatchJobs.Count > 0;
    public bool CanEditBatch => !IsExporting && !IsBusy && !IsBatchAdding;
    public bool CanAddBatch => CanEditBatch && HasSource;
    public bool CanStartBatch => CanAddBatch && !string.IsNullOrWhiteSpace(BatchOutputDirectory) && BatchJobs.Any(x => x.Status is BatchStatus.Pending or BatchStatus.Canceled);
    public bool CanRetryBatch => CanAddBatch && !string.IsNullOrWhiteSpace(BatchOutputDirectory) && BatchJobs.Any(x => x.Status is BatchStatus.Failed or BatchStatus.Invalid);
    public bool CanClearBatch => CanEditBatch && HasBatchJobs;
    public bool CanStopBatch => IsBatchRunning && !BatchStopRequested;
    partial void OnExportModeIndexChanged(int value)
    {
        if (value == 1) { if (ProfileIndex < 2) ProfileIndex = 2; BatchProfileIndex = ProfileIndex - 2; }
    }
    partial void OnBatchProfileIndexChanged(int value) { if (IsBatchMode && value is 0 or 1) ProfileIndex = value + 2; }
    partial void OnBatchOutputDirectoryChanged(string value) => NotifyBatchState();
    partial void OnIsBatchAddingChanged(bool value) => NotifyBatchState();
    partial void OnBatchStopRequestedChanged(bool value) => NotifyBatchState();
    private void NotifyBatchState()
    {
        foreach (var name in new[] { nameof(IsBatchRunning), nameof(HasBatchJobs), nameof(CanEditBatch), nameof(CanAddBatch), nameof(CanStartBatch), nameof(CanRetryBatch), nameof(CanClearBatch), nameof(CanStopBatch) }) OnPropertyChanged(name);
        StartBatchCommand.NotifyCanExecuteChanged(); RetryBatchCommand.NotifyCanExecuteChanged();
        ClearBatchCommand.NotifyCanExecuteChanged(); StopBatchAfterCurrentCommand.NotifyCanExecuteChanged();
        foreach (var row in BatchJobs) row.Refresh();
    }
    public async Task AddBatchPathsAsync(IEnumerable<string> paths)
    {
        if (!CanEditBatch) return;
        if (!HasSource) { ExportStatus = L.T("BatchNeedLayout"); return; }
        var template = Project with { Slices = [.. Project.Slices], Export = CurrentExportOptions };
        IsBatchAdding = true; ExportStatus = L.T("BatchAdding");
        using var cancellation = new CancellationTokenSource(); _batchImportCancellation = cancellation;
        var added = 0;
        try
        {
            var known = new HashSet<string>(BatchJobs.Select(x => x.Path), OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (var path in paths.ToArray())
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var fullPath = Path.GetFullPath(path);
                if (!known.Add(fullPath)) continue;
                var validation = await _batchService.ValidateAsync(fullPath, template, cancellation.Token);
                if (_disposed) return;
                BatchJobs.Add(new(this, fullPath) { Source = validation.Source, Status = validation.IsValid ? BatchStatus.Pending : BatchStatus.Invalid, Error = validation.Error ?? "" });
                if (BatchJobs.Count == 1) OnPropertyChanged(nameof(HasBatchJobs));
                added++;
            }
            ExportStatus = L.F("BatchAdded", added);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception ex) { ReportError(ex); }
        finally { _batchImportCancellation = null; IsBatchAdding = false; NotifyBatchState(); }
    }
    public void RemoveBatchJob(Guid id)
    {
        if (!CanEditBatch) return;
        var row = BatchJobs.FirstOrDefault(x => x.Id == id); if (row is not null) BatchJobs.Remove(row); NotifyBatchState();
    }
    public void MoveBatchJob(Guid dragged, Guid target, bool after)
    {
        if (!CanEditBatch || dragged == target) return;
        var sourceIndex = BatchJobs.ToList().FindIndex(x => x.Id == dragged); var targetIndex = BatchJobs.ToList().FindIndex(x => x.Id == target);
        if (sourceIndex < 0 || targetIndex < 0) return;
        var insertion = targetIndex + (after ? 1 : 0); if (sourceIndex < insertion) insertion--;
        if (sourceIndex != insertion) BatchJobs.Move(sourceIndex, insertion);
    }
    [RelayCommand(CanExecute = nameof(CanClearBatch))] private void ClearBatch() { BatchJobs.Clear(); NotifyBatchState(); }
    [RelayCommand(CanExecute = nameof(CanStopBatch))] private void StopBatchAfterCurrent() { _batchControl?.StopAfterCurrent(); BatchStopRequested = true; }
    [RelayCommand(CanExecute = nameof(CanStartBatch))] private Task StartBatchAsync()
        => RunBatchAsync(BatchJobs.Where(x => x.Status is BatchStatus.Pending or BatchStatus.Canceled).ToArray());
    [RelayCommand(CanExecute = nameof(CanRetryBatch))] private Task RetryBatchAsync()
        => RunBatchAsync(BatchJobs.Where(x => x.Status is BatchStatus.Failed or BatchStatus.Invalid).ToArray());
    private async Task RunBatchAsync(BatchJobViewModel[] selected)
    {
        if (!CanEditBatch || selected.Length == 0) return;
        var snapshot = Project with { Slices = [.. Project.Slices], Export = CurrentExportOptions };
        if (snapshot.Export.Profile is not (ExportProfile.H264 or ExportProfile.Ffv1)) { ExportStatus = L.T("BatchVideoProfile"); return; }
        if (snapshot.Export.Profile == ExportProfile.H264 && (snapshot.CanvasWidth % 2 != 0 || snapshot.CanvasHeight % 2 != 0)) { ExportStatus = L.T("Text0096"); return; }
        var errors = snapshot.Validate();
        if (errors.Length > 0) { ExportStatus = string.Join("\n", errors); return; }
        var control = new BatchControl(); _batchControl = control;
        using var cancellation = new CancellationTokenSource(); _exportCancellation = cancellation;
        using var monitoring = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
        var generation = ++_batchGeneration; var loadGeneration = ++_loadGeneration;
        BatchStopRequested = false; IsExporting = true; ExportPercent = 0; ExportStatus = L.T("BatchTemplateFrozen");
        foreach (var row in selected) { row.Status = BatchStatus.Pending; row.Progress = 0; row.Error = ""; row.OutputPath = ""; }
        HasLoadHistory = true; CpuHistory = []; GpuHistory = []; CpuLoadLabel = GpuLoadLabel = L.T("Text0054"); GpuLoadDescription = L.T("Text0055");
        var monitor = MonitorLoadAsync(loadGeneration, monitoring.Token);
        var completed = 0; string? directory = null;
        try
        {
            directory = Path.GetFullPath(BatchOutputDirectory);
            var rows = selected.ToDictionary(x => x.Id);
            var progress = new BatchUiProgress(value =>
            {
                void Apply()
                {
                    if (_disposed || generation != _batchGeneration || !IsBatchRunning || !rows.TryGetValue(value.Id, out var row)) return;
                    row.Status = value.Status; row.Progress = value.Fraction * 100; row.Source = value.Source ?? row.Source;
                    row.Error = value.Error ?? ""; row.OutputPath = value.OutputPath ?? row.OutputPath;
                    ExportPercent = value.OverallFraction * 100;
                    ExportStatus = L.F("BatchProgress", L.F("BatchCounter", value.Index, value.Total), row.Progress, ExportPercent);
                }
                if (Dispatcher.UIThread.CheckAccess()) Apply(); else Dispatcher.UIThread.Post(Apply);
            });
            var results = await _batchService.RunAsync(new(snapshot, selected.Select(x => new BatchInput(x.Id, x.Path)).ToArray(), directory), control, progress, cancellation.Token);
            foreach (var result in results)
            {
                var row = rows[result.Id]; row.Status = result.Status; row.Error = result.Error ?? ""; row.OutputPath = result.OutputPath ?? row.OutputPath;
                if (result.Status == BatchStatus.Completed) row.Progress = 100;
                if (result.Status is BatchStatus.Pending or BatchStatus.Invalid) row.Progress = 0;
                if (result.Status is BatchStatus.Failed or BatchStatus.Invalid) log.Write("ERROR", $"{row.Path}: {row.Error}");
            }
            completed = results.Count(x => x.Status == BatchStatus.Completed);
            ExportPercent = results.Count(x => x.Status is BatchStatus.Completed or BatchStatus.Failed or BatchStatus.Invalid) * 100.0 / selected.Length;
            ExportStatus = L.F("BatchSummary", BatchJobs.Count(x => x.Status == BatchStatus.Completed), BatchJobs.Count(x => x.Status == BatchStatus.Failed), BatchJobs.Count(x => x.Status == BatchStatus.Invalid), BatchJobs.Count(x => x.Status == BatchStatus.Canceled), BatchJobs.Count(x => x.Status == BatchStatus.Pending));
            Status = ExportStatus; log.Write("INFO", ExportStatus);
        }
        catch (Exception ex) { ExportStatus = ex.Message; ReportError(ex); }
        finally
        {
            _batchGeneration++; _exportCancellation = null; _batchControl = null; IsExporting = false;
            BatchStopRequested = false;
            await monitoring.CancelAsync(); await monitor;
            if (CpuLoadLabel == L.T("Text0054")) CpuLoadLabel = L.T("Text0061");
            if (GpuLoadLabel == L.T("Text0054")) GpuLoadLabel = L.T("Text0061");
            NotifyBatchState();
        }
        if (completed > 0 && !cancellation.IsCancellationRequested && directory is not null) await OpenResultFolderAsync(directory);
    }
    private sealed class BatchUiProgress(Action<BatchProgress> report) : IProgress<BatchProgress> { public void Report(BatchProgress value) => report(value); }
}
