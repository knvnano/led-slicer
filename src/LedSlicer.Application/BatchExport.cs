using LedSlicer.Domain;

namespace LedSlicer.Application;

public enum BatchStatus { Pending, Running, Completed, Failed, Canceled, Invalid }
public sealed record BatchInput(Guid Id, string Path);
public sealed record BatchValidation(MediaSource? Source, string? Error)
{
    public bool IsValid => Source is not null && Error is null;
}
public sealed record BatchRequest(SlicerProject Template, IReadOnlyList<BatchInput> Inputs, string OutputDirectory);
public sealed record BatchItemResult(Guid Id, BatchStatus Status, string? OutputPath = null, string? Error = null);
public sealed record BatchProgress(Guid Id, BatchStatus Status, int Index, int Total, double Fraction,
    double OverallFraction, MediaSource? Source = null, string? OutputPath = null, string? Error = null);
public sealed class BatchControl
{
    private int _stop;
    public bool StopRequested => Volatile.Read(ref _stop) != 0;
    public void StopAfterCurrent() => Interlocked.Exchange(ref _stop, 1);
}
public interface IBatchExportService
{
    Task<BatchValidation> ValidateAsync(string path, SlicerProject template, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BatchItemResult>> RunAsync(BatchRequest request, BatchControl control,
        IProgress<BatchProgress>? progress = null, CancellationToken cancellationToken = default);
}
