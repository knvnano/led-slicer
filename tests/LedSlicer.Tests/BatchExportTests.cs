using LedSlicer.Application;
using LedSlicer.Domain;
using LedSlicer.Infrastructure;
using Xunit;

namespace LedSlicer.Tests;

public sealed class BatchExportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ledslicer-batch-" + Guid.NewGuid().ToString("N"));
    public BatchExportTests() => Directory.CreateDirectory(_root);
    private BatchInput Input(string name)
    {
        var path = Path.Combine(_root, name); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, "fixture");
        return new(Guid.NewGuid(), path);
    }
    private static SlicerProject Template() => new() { Source = new("layout.mp4", 100, 60, IsImage: false), CanvasWidth = 60, CanvasHeight = 100,
        Slices = [Slice.Create("A", new(0, 0, 100, 60), 0, 0).RotateClockwise() with { Mirror = MirrorMode.Horizontal }], Export = new(ExportProfile.H264, DirectionMarkers: true) };
    private BatchRequest Request(params BatchInput[] inputs) => new(Template(), inputs, Path.Combine(_root, "out"));
    [Fact] public async Task ProcessesInOrderAndContinuesAfterAnError()
    {
        var items = new[] { Input("first.mp4"), Input("broken.mp4"), Input("last.mp4") };
        var probe = new Probe();
        var export = new Recorder((project, _, _) => Path.GetFileName(project.Source!.Path) == "broken.mp4" ? Task.FromException(new IOException("encoding failed")) : Task.CompletedTask);
        var service = new BatchExportService(probe, export);
        var reports = new List<BatchProgress>();
        var results = await service.RunAsync(Request(items), new(), new Reporting(reports.Add));
        Assert.Equal(items.Select(x => x.Path), export.Projects.Select(x => x.Source!.Path));
        Assert.Equal(new[] { BatchStatus.Completed, BatchStatus.Failed, BatchStatus.Completed }, results.Select(x => x.Status));
        Assert.Equal(1, export.MaxActive); Assert.Contains("encoding failed", results[1].Error);
        Assert.Equal(6, probe.Calls);
        Assert.Equal(1, reports[^1].OverallFraction);
        Assert.All(export.Projects, project => { Assert.True(project.Export.DirectionMarkers); Assert.Equal(90, project.Slices[0].Rotation); Assert.Equal(MirrorMode.Horizontal, project.Slices[0].Mirror); });
    }
    [Fact] public async Task PreflightRejectsMissingWrongSizeAndImageButExportsValidInput()
    {
        var valid = Input("valid.mp4"); var wrong = Input("wrong.mp4"); var image = Input("photo.png");
        var missing = new BatchInput(Guid.NewGuid(), Path.Combine(_root, "missing.mp4"));
        var probe = new Probe(path => new(path, Path.GetFileName(path) == "wrong.mp4" ? 200 : 100, 60, 2, 25, Path.GetExtension(path) == ".png"));
        var export = new Recorder();
        var results = await new BatchExportService(probe, export).RunAsync(Request(missing, wrong, valid, image), new());
        Assert.Equal(new[] { BatchStatus.Invalid, BatchStatus.Invalid, BatchStatus.Completed, BatchStatus.Invalid }, results.Select(x => x.Status));
        Assert.Single(export.Projects); Assert.Equal(valid.Path, export.Projects[0].Source!.Path);
        Assert.All(results.Where(x => x.Status == BatchStatus.Invalid), result => Assert.False(string.IsNullOrEmpty(result.Error)));
    }
    [Fact] public async Task StopAfterCurrentLeavesRemainingJobsWaitingAndCanResume()
    {
        var first = Input("one.mp4"); var second = Input("two.mp4"); var control = new BatchControl();
        var export = new Recorder((_, _, _) => { control.StopAfterCurrent(); return Task.CompletedTask; });
        var service = new BatchExportService(new Probe(), export);
        var results = await service.RunAsync(Request(first, second), control);
        Assert.Equal(BatchStatus.Completed, results[0].Status); Assert.Equal(BatchStatus.Pending, results[1].Status);
        var resumed = await service.RunAsync(Request(second), new());
        Assert.Equal(BatchStatus.Completed, resumed[0].Status); Assert.Equal(2, export.Projects.Count);
    }
    [Fact] public async Task CancellationCancelsCurrentAndRemainingAndRejectsConcurrentRun()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var export = new Recorder(async (_, _, token) => { started.TrySetResult(); await Task.Delay(Timeout.Infinite, token); });
        var service = new BatchExportService(new Probe(), export);
        var request = Request(Input("one.mp4"), Input("two.mp4"));
        using var cancellation = new CancellationTokenSource();
        var running = service.RunAsync(request, new(), cancellationToken: cancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunAsync(request, new()));
        cancellation.Cancel();
        var results = await running.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.All(results, result => Assert.Equal(BatchStatus.Canceled, result.Status)); Assert.Single(export.Projects);
    }
    [Fact] public async Task SnapshotAndInputOrderAreFrozenBeforeFirstAwait()
    {
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = new Probe { Gate = async () => { entered.TrySetResult(); await resume.Task; } };
        var export = new Recorder(); var template = Template(); var original = template.Slices[0];
        var inputs = new List<BatchInput> { Input("one.mp4") };
        var running = new BatchExportService(probe, export).RunAsync(new(template, inputs, Path.Combine(_root, "out")), new());
        await entered.Task; template.Slices[0] = original with { Rotation = 180 }; inputs.Add(Input("late.mp4")); resume.SetResult();
        await running;
        Assert.Single(export.Projects); Assert.Equal(original, export.Projects[0].Slices[0]);
    }
    [Fact] public async Task NamesDoNotOverwriteExistingOrCollideAcrossSourceFolders()
    {
        var one = Input("a/same.mp4"); var two = Input("b/same.mp4");
        var directory = Path.Combine(_root, "out"); Directory.CreateDirectory(directory);
        var existing = Path.Combine(directory, "same_sliced.mp4"); File.WriteAllText(existing, "keep");
        var export = new Recorder();
        await new BatchExportService(new Probe(), export).RunAsync(Request(one, two), new());
        Assert.Equal(new[] { "same_sliced_2.mp4", "same_sliced_3.mp4" }, export.Paths.Select(Path.GetFileName));
        Assert.Equal("keep", File.ReadAllText(existing));
    }
    [Fact] public async Task FileReplacedDuringQueueIsRejectedBeforeItsTurn()
    {
        var first = Input("first.mp4"); var second = Input("changed.mp4"); var changed = false;
        var probe = new Probe(path => new(path, changed && path == second.Path ? 200 : 100, 60, 2, 25, false));
        var export = new Recorder((_, _, _) => { changed = true; return Task.CompletedTask; });
        var results = await new BatchExportService(probe, export).RunAsync(Request(first, second), new());
        Assert.Equal(BatchStatus.Completed, results[0].Status); Assert.Equal(BatchStatus.Invalid, results[1].Status); Assert.Single(export.Projects);
    }
    public void Dispose() => Directory.Delete(_root, true);
    private sealed class Reporting(Action<BatchProgress> callback) : IProgress<BatchProgress> { public void Report(BatchProgress value) => callback(value); }
    private sealed class Probe(Func<string, MediaSource>? factory = null) : IMediaProbeService
    {
        public int Calls; public Func<Task>? Gate;
        public async Task<MediaSource> ProbeAsync(string path, CancellationToken cancellationToken = default)
        { Calls++; if (Gate is not null) await Gate(); return factory?.Invoke(path) ?? new(path, 100, 60, 2, 25, false); }
        public Task<ToolInfo> CheckToolsAsync(CancellationToken cancellationToken = default) => Task.FromResult(new ToolInfo("test", "test"));
    }
    private sealed class Recorder(Func<SlicerProject, string, CancellationToken, Task>? handler = null) : IExportService
    {
        public List<SlicerProject> Projects { get; } = []; public List<string> Paths { get; } = [];
        public int Active, MaxActive;
        public async Task ExportAsync(SlicerProject project, string destination, IProgress<ExportProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            Active++; MaxActive = Math.Max(MaxActive, Active); Projects.Add(project); Paths.Add(destination);
            try { progress?.Report(new(.5, 1, "1x")); if (handler is not null) await handler(project, destination, cancellationToken); }
            finally { Active--; }
        }
    }
}
