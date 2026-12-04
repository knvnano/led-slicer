using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure;

public sealed class BatchExportService(IMediaProbeService probe, IExportService exporter) : IBatchExportService
{
    private int _running;
    public async Task<BatchValidation> ValidateAsync(string path, SlicerProject template, CancellationToken cancellationToken = default)
    {
        try
        {
            if (template.Source is null) return new(null, L.T("BatchNeedLayout"));
            if (!File.Exists(path)) return new(null, L.T("Text0101"));
            var source = await probe.ProbeAsync(path, cancellationToken).ConfigureAwait(false);
            if (source.IsImage) return new(source, L.T("BatchVideosOnly"));
            if (source.Width != template.Source.Width || source.Height != template.Source.Height)
                return new(source, L.F("BatchWrongSize", template.Source.Width, template.Source.Height, source.Width, source.Height));
            var errors = (template with { Source = source }).Validate();
            return new(source, errors.Length == 0 ? null : string.Join("\n", errors));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) { return new(null, ex.Message); }
    }
    public async Task<IReadOnlyList<BatchItemResult>> RunAsync(BatchRequest request, BatchControl control,
        IProgress<BatchProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0) throw new InvalidOperationException(L.T("BatchAlreadyRunning"));
        try
        {
            // Freeze the layout and input order before the first await.
            var template = request.Template with { Slices = [.. request.Template.Slices] };
            var inputs = request.Inputs.ToArray();
            if (inputs.Select(x => x.Id).Distinct().Count() != inputs.Length) throw new ArgumentException(L.T("BatchDuplicateIds"));
            if (template.Export.Profile is not (ExportProfile.H264 or ExportProfile.Ffv1)) throw new InvalidOperationException(L.T("BatchVideoProfile"));
            var directory = Path.GetFullPath(request.OutputDirectory);
            Directory.CreateDirectory(directory);
            var results = inputs.Select(x => new BatchItemResult(x.Id, BatchStatus.Pending)).ToArray();
            var sources = new MediaSource?[inputs.Length];
            var names = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            var extension = template.Export.Profile == ExportProfile.H264 ? ".mp4" : ".mkv";
            var done = 0;
            var overall = 0d;
            void Report(int index, BatchStatus status, double fraction = 0, string? output = null, string? error = null)
                => progress?.Report(new(inputs[index].Id, status, index + 1, inputs.Length, fraction, overall, sources[index], output, error));
            try
            {
                // Preflight every input before starting an encoder. Invalid entries do not stop the rest.
                for (var i = 0; i < inputs.Length; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var validation = await ValidateAsync(inputs[i].Path, template, cancellationToken).ConfigureAwait(false);
                    sources[i] = validation.Source;
                    if (!validation.IsValid)
                    {
                        results[i] = new(inputs[i].Id, BatchStatus.Invalid, Error: validation.Error);
                        done++; overall = done / (double)inputs.Length;
                        Report(i, BatchStatus.Invalid, error: validation.Error);
                    }
                    else Report(i, BatchStatus.Pending);
                }
                for (var i = 0; i < inputs.Length; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (control.StopRequested) break;
                    if (results[i].Status == BatchStatus.Invalid) continue;
                    // A long queue can outlive a file move/replacement. Recheck just before encoding.
                    var current = await ValidateAsync(inputs[i].Path, template, cancellationToken).ConfigureAwait(false);
                    sources[i] = current.Source;
                    if (!current.IsValid)
                    {
                        results[i] = new(inputs[i].Id, BatchStatus.Invalid, Error: current.Error);
                        done++; overall = done / (double)inputs.Length;
                        Report(i, BatchStatus.Invalid, error: current.Error); continue;
                    }
                    cancellationToken.ThrowIfCancellationRequested();
                    if (control.StopRequested) break;
                    var index = i;
                    var source = sources[i]!;
                    var stem = Path.GetFileNameWithoutExtension(inputs[i].Path) + "_sliced";
                    var output = Path.Combine(directory, stem + extension); var suffix = 2;
                    while (File.Exists(output) || Directory.Exists(output) || !names.Add(output))
                        output = Path.Combine(directory, stem + "_" + suffix++ + extension);
                    results[i] = new(inputs[i].Id, BatchStatus.Running, output);
                    Report(i, BatchStatus.Running, output: output);
                    var reporting = new InlineProgress<ExportProgress>(value =>
                    {
                        var fraction = Math.Clamp(value.Fraction, 0, 1);
                        overall = (done + fraction) / inputs.Length;
                        Report(index, BatchStatus.Running, fraction, output);
                    });
                    try
                    {
                        await exporter.ExportAsync(template with { Source = source }, output, reporting, cancellationToken).ConfigureAwait(false);
                        results[i] = new(inputs[i].Id, BatchStatus.Completed, output);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        results[i] = new(inputs[i].Id, BatchStatus.Canceled, output); throw;
                    }
                    catch (Exception ex) { results[i] = new(inputs[i].Id, BatchStatus.Failed, output, ex.Message); }
                    done++; overall = done / (double)inputs.Length;
                    Report(i, results[i].Status, results[i].Status == BatchStatus.Completed ? 1 : 0, output, results[i].Error);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                for (var i = 0; i < results.Length; i++)
                    if (results[i].Status is BatchStatus.Pending or BatchStatus.Running or BatchStatus.Canceled)
                    {
                        results[i] = results[i] with { Status = BatchStatus.Canceled };
                        Report(i, BatchStatus.Canceled, output: results[i].OutputPath);
                    }
            }
            return results;
        }
        finally { Volatile.Write(ref _running, 0); }
    }
    private sealed class InlineProgress<T>(Action<T> report) : IProgress<T> { public void Report(T value) => report(value); }
}
