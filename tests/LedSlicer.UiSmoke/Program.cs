using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LedSlicer.Application;
using LedSlicer.Desktop;
using LedSlicer.Desktop.Controls;
using LedSlicer.Domain;
using LedSlicer.Infrastructure;
using LedSlicer.Infrastructure.FFmpeg;

namespace LedSlicer.UiSmoke;

internal static class Program
{
    [STAThread] public static int Main(string[] args)
    {
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
        using var stop = new CancellationTokenSource(); var result = 0;
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(TimeSpan.FromSeconds(45), stop.Token); Console.Error.WriteLine("UI watchdog: dispatcher stopped responding."); Environment.Exit(2); }
            catch (OperationCanceledException) { }
        });
        Dispatcher.UIThread.Post(async () =>
        {
            try { await RunAsync(args); Console.WriteLine("UI smoke checks passed."); }
            catch (Exception ex) { Console.Error.WriteLine(ex); result = 1; }
            finally { stop.Cancel(); }
        });
        Dispatcher.UIThread.MainLoop(stop.Token); return result;
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static async Task RunAsync(string[] args)
    {
        var output = Path.GetFullPath(args.ElementAtOrDefault(0) ?? "artifacts/ui"); Directory.CreateDirectory(output);
        var settingsPath = Path.Combine(output, "settings.json");
        if (args.Contains("--default-tools"))
            await File.WriteAllTextAsync(settingsPath, System.Text.Json.JsonSerializer.Serialize(new AppSettings()));
        var settings = new SettingsService(settingsPath);
        if (!args.Contains("--default-tools"))
            await settings.SaveAsync(new(Environment.GetEnvironmentVariable("LEDSLICER_FFMPEG") ?? "ffmpeg", Environment.GetEnvironmentVariable("LEDSLICER_FFPROBE") ?? "ffprobe"));
        else
        {
            Require(File.Exists(settings.Current.FfmpegPath) && File.Exists(settings.Current.FfprobePath), "Default Debug settings did not discover tools.");
            Console.WriteLine($"Default tools: {settings.Current.FfmpegPath}; {settings.Current.FfprobePath}");
        }
        using var log = new LogFeed(Path.Combine(output, "logs"));
        var runner = new ProcessRunner(log); var media = new MediaService(settings, runner); var session = new ProjectSession();
        using var vm = new MainWindowViewModel(session, media, media, new JsonProjectStore(), settings, new ExportService(settings, runner, new CompositionService()), log, new PlaybackService(media), new HardwareLoadService());
        var window = new MainWindow(vm); window.Show(); Dispatcher.UIThread.RunJobs();
        Require(vm.OpenExportFolder, "Open export folder must be enabled by default.");
        vm.OpenExportFolder = false;
        await vm.CheckStartupToolsAsync();
        Require(!vm.AddSliceCommand.CanExecute(null), "Add layer must be unavailable before importing media.");
        vm.ReportError(new MediaToolUnavailableException("ffprobe", new IOException("test")));
        Require(vm.HasError && vm.ErrorNeedsSettings, "Engine error must be visible and offer settings.");
        Require(window.FindControl<Border>("ErrorBanner")!.IsVisible, "Error banner was not shown.");
        using (var failureImage = window.CaptureRenderedFrame()) failureImage!.Save(Path.Combine(output, "missing-engine.png"), PngBitmapEncoderOptions.Default);
        vm.DismissErrorCommand.Execute(null);
        await TestLocalizationAsync(vm, window, output);
        using (var image = window.CaptureRenderedFrame()) { Require(image is not null, "Main window did not render."); image!.Save(Path.Combine(output, "empty-editor.png"), PngBitmapEncoderOptions.Default); }
        var sourcePath = args.Skip(1).FirstOrDefault(value => !value.StartsWith("--", StringComparison.Ordinal));
        if (sourcePath is not null)
        {
            await vm.ImportAsync(sourcePath);
            Require(vm.PreviewBitmap is not null && vm.AddSliceCommand.CanExecute(null), "Import must enable adding layers.");
            var count = vm.Layers.Count;
            Dispatcher.UIThread.RunJobs(); using var layout = window.CaptureRenderedFrame();
            var addButton = window.FindControl<Button>("AddLayerButton")!;
            var addPoint = addButton.TranslatePoint(new Point(12, 12), window)!.Value;
            window.MouseDown(addPoint, MouseButton.Left); window.MouseUp(addPoint, MouseButton.Left);
            Require(vm.Layers.Count == count + 1, "Add layer button did not add a card after import.");
            vm.LedPresetCommand.Execute(null); Dispatcher.UIThread.RunJobs();
            using var image = window.CaptureRenderedFrame(); image!.Save(Path.Combine(output, "led-editor.png"), PngBitmapEncoderOptions.Default);
            await vm.ExportAsync(Path.Combine(output, "original-led-output.png"));
            Require(File.Exists(Path.Combine(output, "original-led-output.png")), vm.ExportStatus);
        }
        var navigation = window.FindControl<TabControl>("Navigation")!;
        for (var index = 1; index < 5; index++)
        {
            navigation.SelectedIndex = index; Dispatcher.UIThread.RunJobs();
            using var image = window.CaptureRenderedFrame(); Require(image is not null, "Tab did not render.");
            image!.Save(Path.Combine(output, $"tab-{index}.png"), PngBitmapEncoderOptions.Default);
        }
        navigation.SelectedIndex = 0; TestLayerCards(vm, window, output);
        session.MarkSaved(); window.Close(); TestCanvasGestures(); TestMagnetAndSharedBoundary(); TestMirroredPreview();
        await TestMissingEngineStartupAsync(output, settings, media, runner, log);
        if (Environment.GetEnvironmentVariable("LEDSLICER_SKIP_NATIVE_PLAYBACK") != "1")
            await TestVideoPlaybackAsync(output, settings, media, runner, log);
        else Console.WriteLine("Native WGL playback checks explicitly skipped for a CI runner without a GPU context.");
        await TestExportLoadChartsAsync(output, settings, media, runner, log);
        await TestExportFolderAsync(output, settings, media, log);
        await TestBatchQueueAsync(output, settings, media, log);
        await TestSourceReplacementAsync(output, settings, media, log);
    }
    private static async Task TestSourceReplacementAsync(string output, ISettingsService settings, MediaService media, ILogFeed log)
    {
        var imagePath = Path.Combine(output, "replacement.png");
        using (var bitmap = new WriteableBitmap(new PixelSize(16, 8), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque)) bitmap.Save(imagePath, PngBitmapEncoderOptions.Default);
        var probe = new ReplacementProbe(new Dictionary<string, MediaSource>
        {
            ["original.mp4"] = new("original.mp4", 5616, 468, 10, 25, false),
            ["same.mp4"] = new("same.mp4", 5616, 468, 30, 60, false),
            ["smaller.mp4"] = new("smaller.mp4", 5560, 468, 8, 24, false),
            [imagePath] = new(imagePath, 16, 8)
        });
        var playback = new PlaybackService(media);
        using var vm = new MainWindowViewModel(new ProjectSession(), probe, media, new JsonProjectStore(), settings, new BatchImmediateExporter(), log, playback, new HardwareLoadService());
        vm.Initialize();
        await vm.ImportAsync("original.mp4");
        Require(vm.Project.CanvasWidth == 5616 && vm.Project.CanvasHeight == 468 && vm.Project.Slices.Length == 1 && vm.ProfileIndex == 2, "First import must still initialize a usable project.");
        vm.LedPresetCommand.Execute(null);
        var part = vm.Project.Slices[1] with { Rotation = 180, Mirror = MirrorMode.Horizontal, Locked = true };
        vm.Session.Apply(vm.Project with { Name = "Saved layout", Slices = [vm.Project.Slices[0], part, vm.Project.Slices[2]] });
        vm.SelectSlice(part.Id); vm.ProfileIndex = 3; vm.Quality = 21; vm.OutputFps = 30; vm.AudioIndex = 2; vm.ShowDirectionMarkers = true;
        var template = vm.Project;
        vm.Session.MarkSaved();
        await vm.ImportAsync("same.mp4");
        Require(vm.Project.CanvasWidth == 2496 && vm.Project.CanvasHeight == 1404 && vm.Project.Name == template.Name && vm.Project.Slices.SequenceEqual(template.Slices) && vm.SelectedId == part.Id,
            "Replacing a source destroyed the saved layout or selection.");
        Require(vm.Project.Export == new ExportOptions(ExportProfile.Ffv1, 21, 30, AudioMode.Mute, true) && vm.Duration == 30 && playback.State.Source?.Path == "same.mp4" && vm.Session.IsDirty,
            "Source replacement reset export settings or did not reload the timeline.");
        await vm.UndoCommand.ExecuteAsync(null);
        Require(vm.Project.Source?.Path == "original.mp4" && playback.State.Source?.Path == "original.mp4" && vm.Duration == 10 && vm.Session.CanUndo, "Undo did not restore the source/timeline or discarded earlier history.");
        await vm.RedoCommand.ExecuteAsync(null);
        Require(vm.Project.Source?.Path == "same.mp4" && vm.Duration == 30, "Redo did not restore the replacement video.");
        await vm.ImportAsync("smaller.mp4");
        Require(vm.Project.Slices.SequenceEqual(template.Slices) && vm.CanvasWidth == 2496 && vm.CanvasHeight == 1404 && vm.ValidationText.Length > 0 && vm.Status == L.T("SourceReplacedOutside"),
            "Different-size source must retain exact geometry and expose invalid crops.");
        var beforeFailure = vm.Project;
        try { await vm.ImportAsync("missing.mp4"); throw new InvalidOperationException("Missing media unexpectedly opened."); }
        catch (FileNotFoundException) { }
        Require(vm.Project == beforeFailure && playback.State.Source?.Path == "smaller.mp4", "Failed import changed the project/source.");
        await vm.ImportAsync(imagePath);
        Require(vm.PreviewBitmap is not null && !vm.IsVideo && vm.Project.Slices.SequenceEqual(template.Slices) && vm.ProfileIndex == 3, "Image replacement lost preview/layout/export settings.");
        await vm.UndoCommand.ExecuteAsync(null);
        Require(vm.PreviewBitmap is null && vm.IsVideo && vm.Duration == 8, "Undo kept an old image over the video preview.");
        await vm.RedoCommand.ExecuteAsync(null);
        Require(vm.PreviewBitmap is not null && !vm.IsVideo, "Redo did not restore the image preview.");
        var projectPath = Path.Combine(output, "replaced.ledslicer.json");
        await vm.SaveAsync(projectPath);
        var saved = await new JsonProjectStore().LoadAsync(projectPath);
        Require(saved.CanvasWidth == 2496 && saved.Slices.SequenceEqual(template.Slices) && saved.Source?.Path == imagePath && saved.Export == vm.Project.Export,
            "Saved replacement lost layout, source or settings.");
        Console.WriteLine("Source replacement: initial import, saved layout, smaller video, export settings, failure, image/video undo/redo and saving verified.");
    }
    private sealed class ReplacementProbe(IReadOnlyDictionary<string, MediaSource> sources) : IMediaProbeService
    {
        public Task<MediaSource> ProbeAsync(string path, CancellationToken cancellationToken = default)
            => sources.TryGetValue(path, out var source) ? Task.FromResult(source) : throw new FileNotFoundException(path);
        public Task<ToolInfo> CheckToolsAsync(CancellationToken cancellationToken = default) => Task.FromResult(new ToolInfo("test", "test"));
    }
    private static async Task TestExportFolderAsync(string output, ISettingsService settings, MediaService media, ILogFeed log)
    {
        var exporter = new GatedExporter(); exporter.Complete.TrySetResult();
        using var vm = new MainWindowViewModel(new ProjectSession(), media, media, new JsonProjectStore(), settings, exporter, log, new PlaybackService(media), new HardwareLoadService());
        var count = 0;
        vm.ExportFolderRequested += directory => { Require(directory == Path.GetFullPath(output), "Wrong export directory."); count++; return Task.CompletedTask; };
        await vm.ExportAsync(Path.Combine(output, "folder-test.png"));
        Require(count == 1 && vm.ExportPercent == 100, "Successful export did not request its directory.");
        vm.OpenExportFolder = false;
        await vm.ExportAsync(Path.Combine(output, "folder-disabled.png"));
        Require(count == 1, "Disabled folder option still opened a directory.");
    }
    private static async Task TestLocalizationAsync(MainWindowViewModel vm, MainWindow window, string output)
    {
        var profile = vm.ProfileIndex; var audio = vm.AudioIndex;
        vm.Status = LedSlicer.Domain.Localizer.T("Text0022");
        vm.ProfileIndex = 3; vm.AudioIndex = 2;
        var englishButton = window.FindControl<Avalonia.Controls.Primitives.ToggleButton>("EnglishLanguageButton")!;
        var englishPoint = englishButton.TranslatePoint(new Point(englishButton.Bounds.Width / 2, englishButton.Bounds.Height / 2), window)!.Value;
        window.MouseDown(englishPoint, MouseButton.Left); window.MouseUp(englishPoint, MouseButton.Left);
        await WaitUntilAsync(() => vm.IsEnglish && vm.Settings.Current.Language == "en"); Dispatcher.UIThread.RunJobs();
        window.MouseDown(englishPoint, MouseButton.Left); window.MouseUp(englishPoint, MouseButton.Left); Dispatcher.UIThread.RunJobs();
        Require(englishButton.IsChecked == true, "Clicking the active locale must keep its button selected.");
        Require(vm.IsEnglish && vm.Profiles[0].Contains("pixel-exact"), "English catalog did not update computed choices.");
        Require(vm.ProfileIndex == 3 && vm.AudioIndex == 2, "Language switch changed export selections.");
        Require(window.GetVisualDescendants().OfType<Button>().Any(x => Equals(x.Content, "Fit views")), "Static XAML text did not switch immediately: " + string.Join(" | ", window.GetVisualDescendants().OfType<Button>().Select(x => x.Content?.ToString())));
        Require(vm.Status == "Open a photo or video to get started", "Existing status did not switch language.");
        using (var frame = window.CaptureRenderedFrame()) frame!.Save(Path.Combine(output, "editor-en.png"), PngBitmapEncoderOptions.Default);
        var navigation = window.FindControl<TabControl>("Navigation")!;
        for (var tab = 1; tab < 5; tab++)
        {
            navigation.SelectedIndex = tab; Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame(); frame!.Save(Path.Combine(output, $"tab-{tab}-en.png"), PngBitmapEncoderOptions.Default);
        }
        Require(window.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == "Nikolay Kozyr"), "Developer name was not translated.");
        await vm.ChangeLanguageAsync("ru"); Dispatcher.UIThread.RunJobs();
        Require(window.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == "Николай Козыр"), "Developer name did not switch back.");
        navigation.SelectedIndex = 0; vm.ProfileIndex = profile; vm.AudioIndex = audio;
        Require(vm.IsRussian && vm.Settings.Current.Language == "ru", "Language preference was not saved.");
    }
    private static async Task TestExportLoadChartsAsync(string output, ISettingsService settings, MediaService media, ProcessRunner runner, ILogFeed log)
    {
        var exporter = new GatedExporter();
        using var vm = new MainWindowViewModel(new ProjectSession(), media, media, new JsonProjectStore(), settings, exporter,
            log, new PlaybackService(media), new HardwareLoadService());
        vm.OpenExportFolder = false;
        var window = new MainWindow(vm); window.Show(); await vm.CheckStartupToolsAsync();
        window.FindControl<TabControl>("Navigation")!.SelectedIndex = 1;
        var exporting = vm.ExportAsync(Path.Combine(output, "load-chart-test.mp4"));
        await WaitUntilAsync(() => vm.CpuHistory.Length >= 4 && vm.CpuHistory.Any(x => x.HasValue));
        Require(vm.IsExporting && vm.HasLoadHistory, "Load graphs must be visible during export.");
        using (var image = window.CaptureRenderedFrame()) image!.Save(Path.Combine(output, "export-load-charts.png"), PngBitmapEncoderOptions.Default);
        exporter.Complete.TrySetResult(); await exporting;
        var count = vm.CpuHistory.Length; await Task.Delay(1100);
        Require(!vm.IsExporting && vm.CpuHistory.Length == count, "Sampling must stop when conversion completes.");
        Require(count <= 60, "Load history must remain bounded.");
        window.Close();
    }
    private sealed class GatedExporter : IExportService
    {
        public TaskCompletionSource Complete { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task ExportAsync(SlicerProject project, string destination, IProgress<ExportProgress>? progress = null, CancellationToken cancellationToken = default)
            => Complete.Task.WaitAsync(cancellationToken);
    }
    private static async Task TestBatchQueueAsync(string output, ISettingsService settings, MediaService media, ILogFeed log)
    {
        var root = Path.Combine(output, "batch"); Directory.CreateDirectory(root);
        var paths = new[] { "one.mp4", "retry.mp4", "last.mp4", "bad.mp4" }.Select(name => Path.Combine(root, name)).ToArray();
        foreach (var path in paths) await File.WriteAllTextAsync(path, "fixture");
        var probe = new BatchProbe(); var exporter = new BatchGatedExporter();
        using var vm = new MainWindowViewModel(new ProjectSession(), probe, media, new JsonProjectStore(), settings, exporter, log,
            new PlaybackService(media), new HardwareLoadService(), new BatchExportService(probe, exporter));
        var window = new MainWindow(vm); window.Show(); await vm.CheckStartupToolsAsync();
        vm.OpenExportFolder = false;
        vm.Session.Reset(new SlicerProject { Source = new(paths[0], 100, 60, 2, 25, false), CanvasWidth = 100, CanvasHeight = 60,
            Slices = [Slice.Create("A", new(0, 0, 100, 60), 0, 0) with { Mirror = MirrorMode.Horizontal }], Export = new(ExportProfile.Ffv1, DirectionMarkers: true) });
        vm.ExportModeIndex = 1; vm.BatchProfileIndex = 1; vm.BatchOutputDirectory = Path.Combine(root, "output");
        window.FindControl<TabControl>("Navigation")!.SelectedIndex = 1;
        await vm.AddBatchPathsAsync(paths.Concat([paths[0]]));
        Require(vm.BatchJobs.Count == 4 && vm.BatchJobs[^1].Status == BatchStatus.Invalid, "Batch import must deduplicate paths and show incompatible videos.");
        Dispatcher.UIThread.RunJobs();
        var list = window.FindControl<BatchQueueList>("BatchQueueList")!; list.BringIntoView(); Dispatcher.UIThread.RunJobs();
        using var initialLayout = window.CaptureRenderedFrame();
        var firstId = vm.BatchJobs[0].Id; var secondId = vm.BatchJobs[1].Id;
        var first = list.GetVisualDescendants().OfType<ListBoxItem>().First(x => x.DataContext is BatchJobViewModel row && row.Id == firstId);
        var second = list.GetVisualDescendants().OfType<ListBoxItem>().First(x => x.DataContext is BatchJobViewModel row && row.Id == secondId);
        var start = first.TranslatePoint(new Point(12, 12), window)!.Value;
        var end = second.TranslatePoint(new Point(12, second.Bounds.Height * .8), window)!.Value;
        window.MouseDown(start, MouseButton.Left); window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        Require(window.FindControl<Canvas>("LayerDragOverlay")!.Children.OfType<Border>().Any(x => x.Name == "BatchInsertionIndicator"), "Queue insertion line must be above the cards.");
        using (var frame = window.CaptureRenderedFrame()) frame!.Save(Path.Combine(output, "batch-drag.png"), PngBitmapEncoderOptions.Default);
        window.MouseUp(end, MouseButton.Left);
        Require(vm.BatchJobs[0].Id == secondId && vm.BatchJobs[1].Id == firstId, "Batch cards did not reorder with the mouse.");
        var running = vm.StartBatchCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => exporter.Projects.Count == 1);
        Require(vm.IsBatchRunning && !vm.CanEditBatch && !vm.CanStartBatch, "A running queue must lock additions and a second start.");
        await vm.ChangeLanguageAsync("en"); Dispatcher.UIThread.RunJobs();
        Require(vm.IsBatchMode && vm.BatchProfileIndex == 1 && vm.ProfileIndex == 3, "Locale switch changed batch mode or profile.");
        Require(vm.BatchJobs.Single(x => x.Status == BatchStatus.Invalid).ErrorDisplay.StartsWith("Expected", StringComparison.Ordinal), "Batch validation error did not translate.");
        vm.MoveBatchJob(secondId, firstId, true); Require(vm.BatchJobs[0].Id == secondId, "Running jobs must not reorder.");
        vm.ShowDirectionMarkers = false;
        Require(exporter.Projects[0].Export.DirectionMarkers, "Editing the layout changed the current batch snapshot.");
        using (var frame = window.CaptureRenderedFrame()) frame!.Save(Path.Combine(output, "batch-running-en.png"), PngBitmapEncoderOptions.Default);
        vm.StopBatchAfterCurrentCommand.Execute(null); exporter.Advance();
        await running.WaitAsync(TimeSpan.FromSeconds(5));
        Require(vm.BatchJobs[0].Status == BatchStatus.Failed && vm.BatchJobs.Count(x => x.Status == BatchStatus.Pending) == 2, "Stop-after-current must leave later jobs waiting after an error.");
        var resumed = vm.StartBatchCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => exporter.Projects.Count == 2); exporter.Advance();
        await WaitUntilAsync(() => exporter.Projects.Count == 3); exporter.Advance();
        await resumed.WaitAsync(TimeSpan.FromSeconds(5));
        var retried = vm.RetryBatchCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => exporter.Projects.Count == 4); exporter.Advance();
        await retried.WaitAsync(TimeSpan.FromSeconds(5));
        Require(vm.BatchJobs.Count(x => x.Status == BatchStatus.Completed) == 3 && vm.BatchJobs.Count(x => x.Status == BatchStatus.Invalid) == 1, "Retry did not complete only the failed jobs.");
        Require(exporter.MaxActive == 1 && exporter.Paths.Distinct().Count(File.Exists) == 3, "Batch exporter ran concurrently or outputs are missing.");
        list.BringIntoView(); Dispatcher.UIThread.RunJobs();
        using (var frame = window.CaptureRenderedFrame()) frame!.Save(Path.Combine(output, "batch-completed-en.png"), PngBitmapEncoderOptions.Default);
        vm.ClearBatchCommand.Execute(null); Require(vm.BatchJobs.Count == 0, "Batch clear failed.");
        var cancelPaths = new[] { Path.Combine(root, "cancel-one.mp4"), Path.Combine(root, "cancel-two.mp4") };
        foreach (var path in cancelPaths) await File.WriteAllTextAsync(path, "fixture");
        await vm.AddBatchPathsAsync(cancelPaths);
        var canceling = vm.StartBatchCommand.ExecuteAsync(null); await WaitUntilAsync(() => exporter.Projects.Count == 5);
        vm.CancelExportCommand.Execute(null); await canceling.WaitAsync(TimeSpan.FromSeconds(5));
        Require(vm.BatchJobs.All(x => x.Status == BatchStatus.Canceled) && vm.CanStartBatch, "Queue cancellation did not mark and unlock remaining jobs.");
        await vm.ChangeLanguageAsync("ru"); vm.Session.MarkSaved(); window.Close();

        var immediate = new BatchImmediateExporter();
        using var noWindow = new MainWindowViewModel(new ProjectSession(), probe, media, new JsonProjectStore(), settings, immediate, log, new PlaybackService(media), new HardwareLoadService());
        noWindow.Initialize(); noWindow.Session.Reset(new SlicerProject { Source = new(paths[0], 100, 60, 2, 25, false), CanvasWidth = 100, CanvasHeight = 60, Slices = [Slice.Create("A", new(0, 0, 100, 60), 0, 0)] });
        noWindow.ExportModeIndex = 1; noWindow.BatchOutputDirectory = Path.Combine(root, "folder-once");
        var opened = 0; noWindow.ExportFolderRequested += _ => { opened++; return Task.CompletedTask; };
        await noWindow.AddBatchPathsAsync([paths[0], paths[2]]); await noWindow.StartBatchCommand.ExecuteAsync(null);
        Require(opened == 1 && noWindow.BatchJobs.All(x => x.Status == BatchStatus.Completed), "Batch results folder must open once, after all files.");
        Console.WriteLine("Batch queue: mouse order, locale, snapshot, stop/resume, retry, cancellation and one folder request verified.");
    }
    private sealed class BatchProbe : IMediaProbeService
    {
        public Task<MediaSource> ProbeAsync(string path, CancellationToken cancellationToken = default)
            => Task.FromResult(new MediaSource(path, Path.GetFileName(path) == "bad.mp4" ? 200 : 100, 60, 2, 25, false));
        public Task<ToolInfo> CheckToolsAsync(CancellationToken cancellationToken = default) => Task.FromResult(new ToolInfo("FFmpeg test", "ffprobe test"));
    }
    private sealed class BatchImmediateExporter : IExportService
    {
        public Task ExportAsync(SlicerProject project, string destination, IProgress<ExportProgress>? progress = null, CancellationToken cancellationToken = default)
            => File.WriteAllTextAsync(destination, "complete", cancellationToken);
    }
    private sealed class BatchGatedExporter : IExportService
    {
        public List<SlicerProject> Projects { get; } = []; public List<string> Paths { get; } = [];
        private readonly SemaphoreSlim _advance = new(0); private bool _fail = true; private int _active;
        public int MaxActive { get; private set; }
        public void Advance() => _advance.Release();
        public async Task ExportAsync(SlicerProject project, string destination, IProgress<ExportProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            _active++; MaxActive = Math.Max(MaxActive, _active); Projects.Add(project); Paths.Add(destination);
            try
            {
                progress?.Report(new(.35, .7, "1x")); await _advance.WaitAsync(cancellationToken);
                if (_fail && Path.GetFileName(project.Source!.Path) == "retry.mp4") { _fail = false; throw new IOException("Fixture encoding failure"); }
                await File.WriteAllTextAsync(destination, "complete", cancellationToken);
            }
            finally { _active--; }
        }
    }
    private static async Task TestVideoPlaybackAsync(string output, ISettingsService settings, MediaService media, ProcessRunner runner, ILogFeed log)
    {
        var path = Path.Combine(output, "preview-motion.mkv");
        await runner.RunAsync(settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i", "testsrc=size=320x480:rate=25:duration=8", "-c:v", "ffv1", "-pix_fmt", "bgr0", path]);
        using var nativePlayback = new LedSlicer.Infrastructure.Mpv.MpvPlaybackService(settings, log);
        PreviewFrame? latestFrame = null;
        nativePlayback.FrameReady += frame => { if (frame.Raw is { } raw) Volatile.Write(ref latestFrame, raw); return Task.CompletedTask; };
        using var vm = new MainWindowViewModel(new ProjectSession(), media, media, new JsonProjectStore(), settings,
            new ExportService(settings, runner, new CompositionService()), log, nativePlayback, new HardwareLoadService());
        var window = new MainWindow(vm); window.Show(); await vm.CheckStartupToolsAsync(); await vm.ImportAsync(path);
        vm.SplitCount = 2; vm.EqualSplitCommand.Execute(null);
        await WaitUntilAsync(() => vm.PreviewBitmap is not null || vm.HasError);
        Require(!vm.HasError, "libmpv failed: " + vm.ErrorMessage);
        var source = window.FindControl<SliceCanvas>("SourceCanvas")!; var result = window.FindControl<SliceCanvas>("OutputCanvas")!;
        var initial = vm.PreviewBitmap;
        var playing = vm.PlayCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => vm.PlaybackPosition > 0.08 && !ReferenceEquals(initial, vm.PreviewBitmap));
        Require(ReferenceEquals(source.Preview, result.Preview) && ReferenceEquals(source.Preview, vm.PreviewBitmap), "Both canvases must use the same current video frame.");
        using (var image = window.CaptureRenderedFrame()) image!.Save(Path.Combine(output, "video-playing.png"), PngBitmapEncoderOptions.Default);
        vm.PauseCommand.Execute(null); await playing.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(250);
        var paused = vm.PreviewBitmap; var position = vm.PlaybackPosition; await Task.Delay(120);
        Require(!vm.IsPlaying && ReferenceEquals(paused, vm.PreviewBitmap) && position == vm.PlaybackPosition, "Pause must hold both views at the current frame.");
        await vm.FirstFrameCommand.ExecuteAsync(null); Require(vm.PlaybackPosition == 0, "First-frame command did not rewind.");
        await vm.LastFrameCommand.ExecuteAsync(null);
        Require(Math.Abs(vm.PlaybackPosition - vm.LastFramePosition) < 0.0001 && ReferenceEquals(source.Preview, result.Preview), "Last-frame command must seek both canvases together.");
        var last = vm.PreviewBitmap; vm.PlaybackPosition = 0.5;
        await WaitUntilAsync(() => !ReferenceEquals(last, vm.PreviewBitmap));
        Require(ReferenceEquals(source.Preview, result.Preview), "Locator seek split the canvas preview frames.");
        var locator = window.FindControl<Slider>("PlaybackLocator")!;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await vm.FirstFrameCommand.ExecuteAsync(null);
            playing = vm.PlayCommand.ExecuteAsync(null);
            await WaitUntilAsync(() => vm.IsPlaying && vm.PlaybackPosition > 0.08);
            Dispatcher.UIThread.RunJobs(); using var layout = window.CaptureRenderedFrame();
            var thumb = locator.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().First();
            var beforeScrub = vm.PreviewBitmap;
            var start = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), window)!.Value;
            window.MouseDown(start, MouseButton.Left);
            for (var step = 1; step <= 6; step++)
            {
                var target = locator.TranslatePoint(new Point(locator.Bounds.Width * (0.2 + step * 0.08), locator.Bounds.Height / 2), window)!.Value;
                window.MouseMove(target, RawInputModifiers.LeftMouseButton);
                await Task.Delay(10);
            }
            var end = locator.TranslatePoint(new Point(locator.Bounds.Width * 0.68, locator.Bounds.Height / 2), window)!.Value;
            window.MouseUp(end, MouseButton.Left);
            await playing.WaitAsync(TimeSpan.FromSeconds(5));
            Require(vm.PlaybackPosition > 2, "Dragging the locator during playback did not seek.");
            await WaitUntilAsync(() => !ReferenceEquals(beforeScrub, vm.PreviewBitmap));
            await WaitUntilAsync(() => vm.PlayCommand.CanExecute(null));
            Require(ReferenceEquals(source.Preview, result.Preview), "Scrubbing desynchronized the views.");
        }
        vm.PauseCommand.Execute(null);
        var expected = await runner.RunAsync(settings.Current.FfmpegPath, ["-v", "error", "-ss", "1", "-i", path, "-frames:v", "1", "-pix_fmt", "bgra", "-f", "rawvideo", "pipe:1"]);
        vm.PlaybackPosition = 1;
        await WaitUntilAsync(() => Volatile.Read(ref latestFrame) is { } frame && frame.Bgra.Length == expected.Length && MeanPixelError(frame.Bgra, expected) < 0.1);
        Console.WriteLine("Exact paused seek at 1 second matches the reference frame (mean pixel error < 0.1).");
        source.Focus();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        await WaitUntilAsync(() => vm.IsPlaying);
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        await WaitUntilAsync(() => !vm.IsPlaying);
        var editor = window.FindControl<LayerList>("LayersList")!.GetVisualDescendants().OfType<TextBox>().First(); editor.Focus();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        Require(!vm.IsPlaying, "Space in an editor must not start playback.");
        var loop = window.FindControl<Avalonia.Controls.Primitives.ToggleButton>("LoopPlaybackButton")!;
        var loopPoint = loop.TranslatePoint(new Point(loop.Bounds.Width / 2, loop.Bounds.Height / 2), window)!.Value;
        window.MouseDown(loopPoint, MouseButton.Left); window.MouseUp(loopPoint, MouseButton.Left);
        Require(vm.LoopPlayback && loop.IsChecked == true, "Repeat button did not enable looping.");
        vm.PlaybackPosition = vm.LastFramePosition - 0.1; await vm.TogglePlaybackAsync();
        await WaitUntilAsync(() => vm.IsPlaying && vm.PlaybackPosition < 1);
        Require(ReferenceEquals(source.Preview, result.Preview), "Looping desynchronized canvases.");
        vm.LoopPlayback = false; vm.PlaybackPosition = vm.LastFramePosition - 0.1;
        await WaitUntilAsync(() => !vm.IsPlaying);
        Console.WriteLine("Space play/pause, text input exclusion, native repeat and repeat-off verified.");
        var hardwarePath = Path.Combine(output, "preview-hardware.mp4");
        await runner.RunAsync(settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i", "testsrc2=size=3840x2160:rate=30:duration=3", "-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p", hardwarePath]);
        await vm.ImportAsync(hardwarePath); await vm.PlayCommand.ExecuteAsync(null);
        await WaitUntilAsync(() => vm.PlaybackPosition > 0.2 && vm.PreviewBitmap is { PixelSize.Width: 1600, PixelSize.Height: 900 });
        Console.WriteLine("4K libmpv preview: " + vm.PreviewBitmap!.PixelSize);
        var beforeHardwareSeek = vm.PreviewBitmap;
        vm.SetPlaybackScrubbing(true);
        for (var step = 0; step < 40; step++) { vm.PlaybackPosition = 0.7 + step * 0.02; await Task.Delay(2); }
        vm.SetPlaybackScrubbing(false);
        await WaitUntilAsync(() => vm.IsPlaying && vm.PlaybackPosition > 1.4 && !ReferenceEquals(beforeHardwareSeek, vm.PreviewBitmap));
        Require(ReferenceEquals(source.Preview, result.Preview), "4K scrubbing desynchronized the canvases.");
        Console.WriteLine("4K scrub completed and playback resumed on both canvases.");
        foreach (var entry in log.Entries.Where(x => x.Message.Contains("активный декодер"))) Console.WriteLine(entry.Message);
        vm.PauseCommand.Execute(null);
        using (var image = window.CaptureRenderedFrame()) image!.Save(Path.Combine(output, "mpv-4k-preview.png"), PngBitmapEncoderOptions.Default);
        vm.Session.Apply(vm.Project with { Slices = [
            Slice.Create("Top left", new(0, 0, 1920, 1080), 0, 0),
            Slice.Create("Bottom right", new(1920, 1080, 1920, 1080), 1920, 1080) with { Rotation = 180 } ] });
        vm.ShowDirectionMarkers = true;
        await vm.ChangeLanguageAsync("en"); Dispatcher.UIThread.RunJobs();
        using (var image = window.CaptureRenderedFrame()) image!.Save(Path.Combine(output, "editor-video-en.png"), PngBitmapEncoderOptions.Default);
        await vm.ChangeLanguageAsync("ru");
        vm.Session.MarkSaved(); window.Close();
    }
    private static double MeanPixelError(byte[] actual, byte[] expected)
    {
        long error = 0;
        for (var i = 0; i < actual.Length; i++) error += Math.Abs(actual[i] - expected[i]);
        return error / (double)actual.Length;
    }
    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var timeout = DateTime.UtcNow.AddSeconds(8);
        while (!condition()) { if (DateTime.UtcNow >= timeout) throw new TimeoutException("Video preview did not update."); await Task.Delay(20); }
    }
    private static async Task TestMissingEngineStartupAsync(string output, ISettingsService settings, IPreviewService preview, ProcessRunner runner, ILogFeed log)
    {
        var probe = new StartupProbe();
        using var vm = new MainWindowViewModel(new ProjectSession(), probe, preview, new JsonProjectStore(), settings, new ExportService(settings, runner, new CompositionService()), log, new PlaybackService(preview), new HardwareLoadService());
        var window = new MainWindow(vm); window.Show(); await vm.CheckStartupToolsAsync();
        Require(vm.EngineMissing && vm.HasError && vm.ErrorNeedsSettings, "Startup must report unavailable FFmpeg.");
        Require(vm.FfmpegInstallInstructions.Contains(vm.FfmpegInstallDirectory) && vm.FfmpegDownloadUrl == "https://ffmpeg.org/download.html", "Installation message must provide directory and download link.");
        using (var image = window.CaptureRenderedFrame()) image!.Save(Path.Combine(output, "startup-install-help.png"), PngBitmapEncoderOptions.Default);
        probe.Available = true; await vm.CheckToolsCommand.ExecuteAsync(null);
        Require(!vm.EngineMissing && !vm.HasError, "Successful recheck must remove installation warning.");
        window.Close();
    }
    private sealed class StartupProbe : IMediaProbeService
    {
        public bool Available { get; set; }
        public Task<MediaSource> ProbeAsync(string path, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ToolInfo> CheckToolsAsync(CancellationToken cancellationToken = default) => Available ? Task.FromResult(new ToolInfo("ffmpeg test", "ffprobe test"))
            : Task.FromException<ToolInfo>(new MediaToolUnavailableException("ffprobe", new IOException("missing")));
    }
    private static void TestLayerCards(MainWindowViewModel vm, MainWindow window, string output)
    {
        vm.Session.Reset(new SlicerProject { Source = new("test.png", 100, 100), CanvasWidth = 100, CanvasHeight = 100,
            Slices = [Slice.Create("A", new(10, 0, 20, 100), 0, 0), Slice.Create("B", new(30, 0, 20, 100), 20, 0), Slice.Create("C", new(50, 0, 50, 100), 40, 0)] });
        Dispatcher.UIThread.RunJobs(); using var rendered = window.CaptureRenderedFrame();
        var first = vm.Layers[0]; var firstId = first.Id;
        var card = window.GetVisualDescendants().OfType<SliceCard>().First(x => (x.DataContext as SliceCardViewModel)?.Id == firstId);
        var rotate = card.FindControl<Button>("RotateButton")!;
        for (var turn = 1; turn <= 4; turn++)
        {
            var rotationPoint = rotate.TranslatePoint(new Point(rotate.Bounds.Width / 2, rotate.Bounds.Height / 2), window)!.Value;
            window.MouseDown(rotationPoint, MouseButton.Left); window.MouseUp(rotationPoint, MouseButton.Left); Dispatcher.UIThread.RunJobs();
            Require(first.Model.Rotation == turn * 90 % 360 && first.RotationLabel == $"{turn * 90 % 360}°", "Rotation button did not cycle its angle.");
            Require(first.Model.Destination.Width == (turn % 2 == 1 ? 100 : 20), "Rotation did not swap output dimensions.");
        }
        vm.Session.Undo(); Require(first.Model.Rotation == 270, "Rotation must support undo.");
        vm.Session.Redo(); Require(first.Model.Rotation == 0, "Rotation must support redo.");
        var mirror = card.FindControl<Button>("MirrorButton")!;
        foreach (var mode in new[] { MirrorMode.Horizontal, MirrorMode.Vertical, MirrorMode.None })
        {
            var mirrorPoint = mirror.TranslatePoint(new Point(mirror.Bounds.Width / 2, mirror.Bounds.Height / 2), window)!.Value;
            window.MouseDown(mirrorPoint, MouseButton.Left); window.MouseUp(mirrorPoint, MouseButton.Left); Dispatcher.UIThread.RunJobs();
            Require(first.Model.Mirror == mode && first.IsMirrored == (mode != MirrorMode.None), "Mirror button did not cycle its mode.");
        }
        vm.Session.Undo(); Require(first.Model.Mirror == MirrorMode.Vertical, "Mirror must support undo.");
        vm.Session.Redo(); Require(first.Model.Mirror == MirrorMode.None, "Mirror must support redo.");
        var number = card.GetVisualDescendants().OfType<CompactNumberBox>().First();
        number.Text = "12";
        Require(vm.Project.Slices[0].Source.X == 10, "Typing applied before completion.");
        number.CommitInput(); Require(vm.Project.Slices[0].Source.X == 12, "Completed number did not apply.");
        Require(ReferenceEquals(first, vm.Layers[0]), "Editing rebuilt the layer view model.");
        var point = number.TranslatePoint(new Point(12, 12), window)!.Value;
        window.MouseWheel(point, new Vector(0, 1), RawInputModifiers.None);
        Require(vm.Project.Slices[0].Source.X == 16, "Normal wheel must change by 4 pixels.");
        window.MouseWheel(point, new Vector(0, 1), RawInputModifiers.Shift);
        Require(vm.Project.Slices[0].Source.X == 24, "Shift wheel must change by 8 pixels.");
        window.MouseWheel(point, new Vector(0, 1), RawInputModifiers.Control);
        Require(vm.Project.Slices[0].Source.X == 25, "Ctrl wheel must change by 1 pixel.");
        vm.Session.Undo(); Require(vm.Project.Slices[0].Source.X == 24, "Number changes must support undo.");
        var input = number.GetVisualDescendants().OfType<TextBox>().First(); input.Focus(); number.Text = "27";
        Require(vm.Project.Slices[0].Source.X == 24, "Text input was committed too early.");
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Require(vm.Project.Slices[0].Source.X == 27, "Enter did not commit numeric input.");
        number.Text = "29"; window.FindControl<SliceCanvas>("SourceCanvas")!.Focus(); Dispatcher.UIThread.RunJobs();
        Require(vm.Project.Slices[0].Source.X == 29, "Leaving the field did not commit numeric input.");
        Dispatcher.UIThread.RunJobs();
        var secondId = vm.Layers[1].Id;
        var second = window.GetVisualDescendants().OfType<SliceCard>().First(x => (x.DataContext as SliceCardViewModel)?.Id == secondId);
        var start = card.TranslatePoint(new Point(7, 18), window)!.Value;
        window.MouseDown(start, MouseButton.Left); window.MouseMove(start + new Point(0, 7), RawInputModifiers.LeftMouseButton);
        var end = second.TranslatePoint(new Point(7, second.Bounds.Height / 2 + 12), window)!.Value;
        window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        Require(card.Opacity == 0 && card.Height == 0, "Dragged card must detach completely from its source slot.");
        var overlay = window.FindControl<Canvas>("LayerDragOverlay")!;
        Require(overlay.Children.Any(x => x.Name == "LayerDragGhost"), "Detached card was not rendered above the list.");
        Require(overlay.Children.Any(x => x.Name == "LayerInsertionIndicator" && x.IsVisible), "Insertion line must show between cards.");
        using (var dragFrame = window.CaptureRenderedFrame()) dragFrame!.Save(Path.Combine(output, "layer-drag.png"), PngBitmapEncoderOptions.Default);
        window.MouseUp(end, MouseButton.Left);
        Require(vm.Layers[1].Id == firstId, "Dragging layer card did not reorder layers.");
        vm.Session.Undo(); Require(vm.Layers[0].Id == firstId, "Reorder undo did not restore layers.");
        Dispatcher.UIThread.RunJobs(); using var refreshed = window.CaptureRenderedFrame();
        card = window.FindControl<LayerList>("LayersList")!.GetVisualDescendants().OfType<SliceCard>().First(x => (x.DataContext as SliceCardViewModel)?.Id == firstId);
        start = card.TranslatePoint(new Point(7, 18), window)!.Value;
        window.MouseDown(start, MouseButton.Left); window.MouseMove(start + new Point(0, 35), RawInputModifiers.LeftMouseButton);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.MouseUp(start + new Point(0, 35), MouseButton.Left);
        Require(vm.Layers[0].Id == firstId && card.Opacity == 1, "Escape must restore the card and cancel reordering.");
        Require(!overlay.Children.Any(x => x.Name == "LayerInsertionIndicator"), "Insertion line must disappear after cancellation.");
        var many = Enumerable.Range(0, 24).Select(i => Slice.Create($"Layer {i}", new(i * 4, 0, 4, 100), i * 4, 0)).ToArray();
        vm.Session.Reset(new SlicerProject { Source = new("test.png", 100, 100), CanvasWidth = 100, CanvasHeight = 100, Slices = many });
        var canvas = window.FindControl<SliceCanvas>("SourceCanvas")!; canvas.Fit();
        Dispatcher.UIThread.RunJobs(); using var manyLayout = window.CaptureRenderedFrame();
        var list = window.FindControl<LayerList>("LayersList")!;
        var scroll = list.FindAncestorOfType<ScrollViewer>()!; scroll.Offset = default;
        var selectionPoint = canvas.TranslatePoint(new Point(canvas.Bounds.Width / 2, canvas.Bounds.Height / 2), window)!.Value;
        window.MouseDown(selectionPoint, MouseButton.Left); window.MouseUp(selectionPoint, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Require(vm.SelectedId == many[12].Id && scroll.Offset.Y > 0, $"Canvas selection did not reveal the selected layer card: selected={Array.FindIndex(many, x => x.Id == vm.SelectedId)}, offset={scroll.Offset.Y}, extent={scroll.Extent.Height}, viewport={scroll.Viewport.Height}.");
        var selectedCard = list.GetVisualDescendants().OfType<SliceCard>().First(x => x.DataContext is SliceCardViewModel model && model.Id == many[12].Id);
        var cardCenter = selectedCard.TranslatePoint(new Point(0, selectedCard.Bounds.Height / 2), scroll)!.Value.Y;
        Require(Math.Abs(cardCenter - scroll.Viewport.Height / 2) < 3, "Selected card was not centered in the list viewport.");
        vm.Session.Reset(new SlicerProject { Source = new("test.png", 100, 100), CanvasWidth = 100, CanvasHeight = 100,
            Slices = Enumerable.Range(0, 4).Select(i => Slice.Create($"Direction {i}", new(0, 0, 40, 40), i % 2 * 50, i / 2 * 50) with { Rotation = i * 90 }).ToArray() });
        vm.ShowDirectionMarkers = true;
        Require(vm.Project.Export.DirectionMarkers && window.FindControl<CheckBox>("DirectionMarkerCheckBox")!.IsChecked == true, "Marker checkbox did not update project.");
        vm.Session.Undo(); Require(!vm.ShowDirectionMarkers, "Marker toggle undo did not synchronize checkbox.");
        vm.Session.Redo(); Require(vm.ShowDirectionMarkers, "Marker toggle redo did not synchronize checkbox.");
        Dispatcher.UIThread.RunJobs();
        using (var markers = window.CaptureRenderedFrame()) markers!.Save(Path.Combine(output, "direction-markers.png"), PngBitmapEncoderOptions.Default);
    }
    private static void TestCanvasGestures()
    {
        var slice = Slice.Create("A", new(10, 10, 20, 20), 10, 10);
        var project = new SlicerProject { Source = new("test.png", 100, 100), CanvasWidth = 100, CanvasHeight = 100, Slices = [slice] };
        var canvas = new SliceCanvas { Project = project, SelectedId = slice.Id };
        var window = new Window { Width = 400, Height = 400, Content = canvas }; window.Show(); Dispatcher.UIThread.RunJobs();
        Slice? edited = null; canvas.SliceEdited += x => edited = x;
        canvas.SliceSelected += x => canvas.SelectedId = x;
        window.MouseDown(new(74, 74), MouseButton.Left);
        window.MouseMove(new(110, 110), RawInputModifiers.LeftMouseButton);
        window.MouseUp(new(110, 110), MouseButton.Left);
        Require(edited?.Source.X == 20 && edited.Source.Y == 20, "Source drag did not preserve pixel coordinates.");
        Require(edited!.Source.Width == 20 && edited.Destination.Width == 20, "Drag unexpectedly scaled slice.");
        canvas.Project = project with { Slices = [slice with { Locked = true }] }; edited = null;
        window.MouseDown(new(74, 74), MouseButton.Left); window.MouseMove(new(110, 110), RawInputModifiers.LeftMouseButton); window.MouseUp(new(110, 110), MouseButton.Left);
        Require(edited is null, "Locked slice moved."); window.Close();
    }
    private static void TestMirroredPreview()
    {
        using var bitmap = new WriteableBitmap(new PixelSize(7, 5), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using (var locked = bitmap.Lock())
            for (var y = 0; y < 5; y++) for (var x = 0; x < 7; x++)
            {
                byte[] color = [(byte)((x + y) * 15), (byte)(y * 40 + 10), (byte)(x * 30 + 20), 255];
                System.Runtime.InteropServices.Marshal.Copy(color, 0, locked.Address + y * locked.RowBytes + x * 4, 4);
            }
        var canvas = new SliceCanvas { IsOutput = true, Preview = bitmap };
        var window = new Window { Width = 400, Height = 400, Content = canvas }; window.Show();
        foreach (var angle in new[] { 0, 90, 180, 270 }) foreach (var mirror in new[] { MirrorMode.None, MirrorMode.Horizontal, MirrorMode.Vertical })
        {
            var width = angle is 90 or 270 ? 5 : 7; var height = angle is 90 or 270 ? 7 : 5;
            canvas.Project = new SlicerProject { Source = new("synthetic.png", 7, 5), CanvasWidth = width, CanvasHeight = height,
                Slices = [Slice.Create("A", new(0, 0, 7, 5), 0, 0) with { Rotation = angle, Mirror = mirror, Destination = new(0, 0, width, height) }] };
            Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame(); using var png = new MemoryStream(); frame!.Save(png, PngBitmapEncoderOptions.Default);
            using var pixels = SkiaSharp.SKBitmap.Decode(png.ToArray());
            var scale = Math.Min((canvas.Bounds.Width - 40) / width, (canvas.Bounds.Height - 40) / height);
            for (var y = 0; y < 5; y++) for (var x = 0; x < 7; x++)
            {
                var (dx, dy) = angle switch { 90 => (4-y,x), 180 => (6-x,4-y), 270 => (y,6-x), _ => (x,y) };
                if (mirror == MirrorMode.Horizontal) dx = width - 1 - dx;
                if (mirror == MirrorMode.Vertical) dy = height - 1 - dy;
                var point = canvas.TranslatePoint(new Point((canvas.Bounds.Width-width*scale)/2+(dx+0.5)*scale, (canvas.Bounds.Height-height*scale)/2+(dy+0.5)*scale), window)!.Value;
                var actual = pixels.GetPixel((int)point.X, (int)point.Y);
                // Preview filtering may shift channels slightly; neighbouring source pixels differ by 30/40.
                Require(Math.Abs(actual.Red-(x*30+20))<8 && Math.Abs(actual.Green-(y*40+10))<8 && Math.Abs(actual.Blue-((x+y)*15))<8, $"Preview mismatch: {angle}°, {mirror}, pixel {x},{y}; actual {actual.Red},{actual.Green},{actual.Blue}, point {point}, scale {scale}.");
            }
        }
        window.Close(); Console.WriteLine("All rotation/mirror combinations verified in the rendered preview.");
    }
    private static void TestMagnetAndSharedBoundary()
    {
        var a = Slice.Create("A", new(10, 20, 20, 30), 0, 0); var b = Slice.Create("B", new(45, 20, 20, 30), 0, 30);
        var project = new SlicerProject { Source = new("test.png", 100, 100), CanvasWidth = 100, CanvasHeight = 100, Slices = [a, b] };
        var canvas = new SliceCanvas { Project = project, SelectedId = a.Id };
        var window = new Window { Width = 400, Height = 400, Content = canvas }; window.Show(); Dispatcher.UIThread.RunJobs();
        Slice? resized = null; canvas.SliceEdited += slice => resized = slice;
        window.MouseDown(new(128, 146), MouseButton.Left);
        window.MouseMove(new(178.4, 146), RawInputModifiers.LeftMouseButton);
        window.MouseUp(new(178.4, 146), MouseButton.Left);
        Require(resized?.Source.Width == 35 && resized.Source.X == 10, "Resize did not snap to neighboring edge.");
        window.Close();
        foreach (var vertical in new[] { true, false })
        {
            a = Slice.Create("A", vertical ? new(0, 0, 50, 100) : new(0, 0, 100, 50), 0, 0);
            b = Slice.Create("B", vertical ? new(50, 0, 50, 100) : new(0, 50, 100, 50), 0, 100);
            var session = new ProjectSession(); session.Reset(project with { Slices = [a, b] });
            canvas = new SliceCanvas { Project = session.Current, SelectedId = a.Id };
            var updates = 0;
            canvas.SlicesEdited += pair => { updates++; session.Apply(session.Current with { Slices = pair }); canvas.Project = session.Current; };
            window = new Window { Width = 400, Height = 400, Content = canvas }; window.Show(); Dispatcher.UIThread.RunJobs();
            var start = vertical ? new Point(200, 390) : new Point(390, 200);
            var end = vertical ? new Point(236, 390) : new Point(390, 236);
            window.MouseDown(start, MouseButton.Left); window.MouseMove(end, RawInputModifiers.LeftMouseButton); window.MouseUp(end, MouseButton.Left);
            Require(updates == 1, "Shared boundary must emit a single atomic edit.");
            Require(vertical ? session.Current.Slices[0].Source.Width == 60 && session.Current.Slices[1].Source.X == 60
                : session.Current.Slices[0].Source.Height == 60 && session.Current.Slices[1].Source.Y == 60, "Shared boundary did not resize both regions.");
            session.Undo(); Require(session.Current.Slices.SequenceEqual(new[] { a, b }) && !session.CanUndo, "One undo must restore both slices.");
            window.Close();
        }
    }
}
