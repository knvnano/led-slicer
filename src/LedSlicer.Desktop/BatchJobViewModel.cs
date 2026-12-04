using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Desktop;

public partial class BatchJobViewModel(MainWindowViewModel owner, string path) : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Path { get; } = path;
    public string FileName => System.IO.Path.GetFileName(Path);
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(MediaInfo))] private MediaSource? _source;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(StatusText))] private BatchStatus _status;
    [ObservableProperty] private double _progress;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasError))] [NotifyPropertyChangedFor(nameof(ErrorDisplay))] private string _error = "";
    [ObservableProperty] private string _outputPath = "";
    public bool CanEdit => owner.CanEditBatch;
    public bool HasError => Error.Length > 0;
    public string ErrorDisplay => L.Instance.Translate(Error);
    public string MediaInfo => Source is { } source ? $"{source.Width} × {source.Height} · {L.F("Text0026", source.DurationSeconds)}" : "";
    public string StatusText => L.T(Status switch { BatchStatus.Running => "BatchRunning", BatchStatus.Completed => "BatchCompleted",
        BatchStatus.Failed => "BatchFailed", BatchStatus.Canceled => "BatchCanceled", BatchStatus.Invalid => "BatchInvalid", _ => "BatchPending" });
    public void Refresh() { OnPropertyChanged(nameof(CanEdit)); OnPropertyChanged(nameof(StatusText)); OnPropertyChanged(nameof(MediaInfo)); OnPropertyChanged(nameof(ErrorDisplay)); }
    [RelayCommand] private void Remove() => owner.RemoveBatchJob(Id);
}
