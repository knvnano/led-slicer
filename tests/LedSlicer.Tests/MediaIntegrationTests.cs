using System.Text;
using LedSlicer.Application;
using LedSlicer.Domain;
using LedSlicer.Infrastructure.FFmpeg;
using Xunit;

namespace LedSlicer.Tests;

public sealed class TestSettings : ISettingsService
{
    public AppSettings Current { get; private set; } = new(
        Environment.GetEnvironmentVariable("LEDSLICER_FFMPEG") ?? "ffmpeg",
        Environment.GetEnvironmentVariable("LEDSLICER_FFPROBE") ?? "ffprobe");
    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default) { Current = settings; return Task.CompletedTask; }
}

public class MediaIntegrationTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "ledslicer-tests-" + Guid.NewGuid().ToString("N"));
    private readonly TestSettings _settings = new();
    private readonly ProcessRunner _runner = new();
    public MediaIntegrationTests() => Directory.CreateDirectory(_directory);
    private string FilePath(string name) => Path.Combine(_directory, name);
    private async Task<(string Path, byte[] Pixels)> CreateImage(int width, int height)
    {
        var pixels = new byte[width * height * 3];
        for (var y = 0; y < height; y++) for (var x = 0; x < width; x++)
        { var i = (y * width + x) * 3; pixels[i] = (byte)(x % 251); pixels[i + 1] = (byte)(y % 253); pixels[i + 2] = (byte)((x + y) % 255); }
        var path = FilePath("исходник с пробелами.ppm");
        await using var stream = File.Create(path);
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n")); await stream.WriteAsync(pixels);
        return (path, pixels);
    }
    private async Task<byte[]> DecodeRgb(string path) => await _runner.RunAsync(_settings.Current.FfmpegPath,
        ["-v", "error", "-i", path, "-map", "0:V:0", "-frames:v", "1", "-f", "rawvideo", "-pix_fmt", "rgb24", "pipe:1"]);
    [Fact] public async Task BatchExportsTwoRealVideosUsingTheSameTransformedLayout()
    {
        var (image, pixels) = await CreateImage(13, 9);
        var inputs = new List<BatchInput>();
        foreach (var name in new[] { "batch-one.mkv", "batch-two.mkv" })
        {
            var path = FilePath(name);
            await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-i", image, "-c:v", "ffv1", "-pix_fmt", "bgr0", path]);
            inputs.Add(new(Guid.NewGuid(), path));
        }
        var media = new MediaService(_settings, _runner);
        var template = new SlicerProject { Source = await media.ProbeAsync(inputs[0].Path), CanvasWidth = 12, CanvasHeight = 10,
            Export = new(ExportProfile.Ffv1), Slices = [Slice.Create("A", new(3, 1, 7, 5), 2, 1).RotateClockwise() with { Mirror = MirrorMode.Vertical }] };
        var service = new LedSlicer.Infrastructure.BatchExportService(media, new ExportService(_settings, _runner, new CompositionService()));
        var results = await service.RunAsync(new(template, inputs, FilePath("batch-output")), new());
        Assert.All(results, result => Assert.Equal(BatchStatus.Completed, result.Status));
        var expected = new byte[12 * 10 * 3];
        for (var y = 0; y < 5; y++) for (var x = 0; x < 7; x++)
            Buffer.BlockCopy(pixels, ((y + 1) * 13 + x + 3) * 3, expected, ((1 + 6 - x) * 12 + 2 + 4 - y) * 3, 3);
        foreach (var result in results) Assert.Equal(expected, await DecodeRgb(result.OutputPath!));
    }
    public static IEnumerable<object[]> MirrorCases =>
        from angle in new[] { 0, 90, 180, 270 }
        from mirror in new[] { MirrorMode.Horizontal, MirrorMode.Vertical }
        from video in new[] { false, true }
        select new object[] { angle, mirror, video };
    [Theory] [MemberData(nameof(MirrorCases))]
    public async Task MirroredCropsRemainExactAfterRotation(int angle, MirrorMode mirror, bool video)
    {
        var (path, original) = await CreateImage(13, 9);
        if (video)
        {
            var input = FilePath("mirror-source.mkv");
            await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-i", path, "-c:v", "ffv1", "-pix_fmt", "bgr0", input]); path = input;
        }
        var slice = Slice.Create("mirror", new(3, 1, 7, 5), 2, 1) with { Mirror = mirror };
        for (var turn = 0; turn < angle / 90; turn++) slice = slice.RotateClockwise();
        var project = new SlicerProject { Source = new(path, 13, 9, IsImage: !video), CanvasWidth = 12, CanvasHeight = 10,
            Slices = [slice], Export = new(video ? ExportProfile.Ffv1 : ExportProfile.Png) };
        var output = FilePath(video ? "mirror.mkv" : "mirror.png");
        await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var expected = new byte[12 * 10 * 3];
        var width = angle is 90 or 270 ? 5 : 7; var height = angle is 90 or 270 ? 7 : 5;
        for (var y = 0; y < 5; y++) for (var x = 0; x < 7; x++)
        {
            var (dx, dy) = angle switch { 90 => (4-y,x), 180 => (6-x,4-y), 270 => (y,6-x), _ => (x,y) };
            if (mirror == MirrorMode.Horizontal) dx = width - 1 - dx; else dy = height - 1 - dy;
            Buffer.BlockCopy(original, ((y + 1) * 13 + x + 3) * 3, expected, ((dy + 1) * 12 + dx + 2) * 3, 3);
        }
        Assert.Equal(expected, await DecodeRgb(output));
    }
    [Fact] public async Task ManyMarkersExportWithoutWindowsCommandLineLimit()
    {
        var (path, _) = await CreateImage(40, 24);
        var project = new SlicerProject { Source = new(path, 40, 24), CanvasWidth = 40 * 96, CanvasHeight = 24,
            Slices = Enumerable.Range(0, 96).Select(i => Slice.Create($"Part {i}", new(0, 0, 40, 24), i * 40, 0)).ToArray(),
            Export = new(DirectionMarkers: true) };
        Assert.True(new CompositionService().BuildFilter(project).Length > 32768);
        var output = FilePath("many-markers.png");
        await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var actual = await DecodeRgb(output);
        for (var i = 0; i < 96; i++)
        {
            var index = (8 * project.CanvasWidth + i * 40 + 19) * 3;
            Assert.Equal(new byte[] { 255, 224, 102 }, actual[index..(index + 3)]);
        }
        Assert.Empty(Directory.GetFiles(_directory, "*.filter"));
    }
    [Theory]
    [InlineData(0, false)] [InlineData(90, false)] [InlineData(180, false)] [InlineData(270, false)]
    [InlineData(0, true)] [InlineData(90, true)] [InlineData(180, true)] [InlineData(270, true)]
    public async Task DirectionMarkerIsBurnedIntoEveryOrientation(int angle, bool video)
    {
        var (path, pixels) = await CreateImage(40, 24);
        if (video)
        {
            var videoPath = FilePath("marker-source.mkv");
            await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-i", path, "-c:v", "ffv1", "-pix_fmt", "bgr0", videoPath]);
            path = videoPath;
        }
        var slice = Slice.Create("arrow", new(0, 0, 40, 24), 0, 0);
        for (var turn = 0; turn < angle / 90; turn++) slice = slice.RotateClockwise();
        var project = new SlicerProject { Source = new(path, 40, 24, IsImage: !video), CanvasWidth = slice.Destination.Width,
            CanvasHeight = slice.Destination.Height, Slices = [slice], Export = new(video ? ExportProfile.Ffv1 : ExportProfile.Png, DirectionMarkers: true) };
        var expected = new byte[40 * 24 * 3];
        for (var y = 0; y < 24; y++) for (var x = 0; x < 40; x++)
        {
            var (dx, dy) = angle switch { 90 => (23 - y, x), 180 => (39 - x, 23 - y), 270 => (y, 39 - x), _ => (x, y) };
            var destination = (dy * project.CanvasWidth + dx) * 3;
            Buffer.BlockCopy(pixels, (y * 40 + x) * 3, expected, destination, 3);
            if (x >= 15 && x < 25 && y >= 7 && y < 17) Array.Clear(expected, destination, 3);
            var arrow = y is >= 8 and <= 11 && Math.Abs(x - 19) <= y - 8 || y is >= 12 and <= 15 && x is >= 19 and <= 20;
            if (arrow) { expected[destination] = 255; expected[destination + 1] = 224; expected[destination + 2] = 102; }
        }
        var output = FilePath(video ? "marked.mkv" : "marked.png");
        await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        Assert.Equal(expected, await DecodeRgb(output));
        foreach (var mirror in new[] { MirrorMode.Horizontal, MirrorMode.Vertical })
        {
            var mirroredProject = project with { Slices = [slice with { Mirror = mirror }] };
            var mirroredOutput = FilePath($"marker-{mirror}{(video ? ".mkv" : ".png")}");
            await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(mirroredProject, mirroredOutput);
            var mirroredPixels = new byte[expected.Length];
            for (var y = 0; y < project.CanvasHeight; y++) for (var x = 0; x < project.CanvasWidth; x++)
            {
                var dx = mirror == MirrorMode.Horizontal ? project.CanvasWidth - 1 - x : x;
                var dy = mirror == MirrorMode.Vertical ? project.CanvasHeight - 1 - y : y;
                Buffer.BlockCopy(expected, (y * project.CanvasWidth + x) * 3, mirroredPixels, (dy * project.CanvasWidth + dx) * 3, 3);
            }
            Assert.Equal(mirroredPixels, await DecodeRgb(mirroredOutput));
        }
    }
    [Theory]
    [InlineData(0)] [InlineData(90)] [InlineData(180)] [InlineData(270)]
    public async Task RotatedCropExportsEveryPixelExactly(int angle)
    {
        var (path, original) = await CreateImage(13, 9);
        var slice = Slice.Create("rotate", new(3, 1, 7, 5), 2, 1);
        for (var i = 0; i < angle / 90; i++) slice = slice.RotateClockwise();
        var project = new SlicerProject { Source = new(path, 13, 9), CanvasWidth = 12, CanvasHeight = 10, Slices = [slice] };
        var output = FilePath("rotated.png");
        await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var expected = new byte[12 * 10 * 3];
        for (var y = 0; y < 5; y++) for (var x = 0; x < 7; x++)
        {
            var (dx, dy) = angle switch { 90 => (4 - y, x), 180 => (6 - x, 4 - y), 270 => (y, 6 - x), _ => (x, y) };
            Buffer.BlockCopy(original, ((y + 1) * 13 + x + 3) * 3, expected, ((dy + 1) * 12 + dx + 2) * 3, 3);
        }
        Assert.Equal(expected, await DecodeRgb(output));
    }
    [Fact] [Trait("Category", "Integration")]
    public async Task LedPresetExportsEveryPixelAndBlackPaddingExactly()
    {
        var (path, original) = await CreateImage(5616, 468);
        var project = SlicerProject.LedPreset(new(path, 5616, 468));
        var output = FilePath("результат.png");
        await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var actual = await DecodeRgb(output); var expected = new byte[2496 * 1404 * 3];
        foreach (var slice in project.Slices)
            for (var y = 0; y < slice.Source.Height; y++)
                Buffer.BlockCopy(original, ((slice.Source.Y + y) * 5616 + slice.Source.X) * 3,
                    expected, ((slice.Destination.Y + y) * 2496 + slice.Destination.X) * 3, slice.Source.Width * 3);
        Assert.Equal(expected, actual);
        var metadata = await new MediaService(_settings, _runner).ProbeAsync(output);
        Assert.Equal(2496, metadata.Width); Assert.Equal(1404, metadata.Height); Assert.True(metadata.IsImage);
    }
    [Fact] [Trait("Category", "Integration")]
    public async Task OddCoordinatesAndOverlappingLayersRemainExact()
    {
        var (path, original) = await CreateImage(19, 11);
        var project = new SlicerProject { Source = new(path, 19, 11), CanvasWidth = 17, CanvasHeight = 13,
            Slices = [Slice.Create("one", new(1, 3, 7, 5), 1, 1), Slice.Create("two", new(11, 1, 5, 3), 3, 3)] };
        var output = FilePath("odd.png");
        await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var actual = await DecodeRgb(output); var expected = new byte[17 * 13 * 3];
        foreach (var s in project.Slices) for (var y = 0; y < s.Source.Height; y++)
            Buffer.BlockCopy(original, ((s.Source.Y + y) * 19 + s.Source.X) * 3,
                expected, ((s.Destination.Y + y) * 17 + s.Destination.X) * 3, s.Source.Width * 3);
        Assert.Equal(expected, actual);
    }
    public void Dispose() => Directory.Delete(_directory, true);

    [Fact] [Trait("Category", "Integration")]
    public async Task HourLongVideoExportsAndSeeksAtTheEnd()
    {
        var path = FilePath("one-hour.mkv");
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i", "testsrc=size=64x32:rate=1:duration=3600", "-c:v", "ffv1", "-pix_fmt", "bgr0", path]);
        var service = new MediaService(_settings, _runner); var source = await service.ProbeAsync(path);
        Assert.InRange(source.DurationSeconds, 3599.9, 3600.1);
        Assert.NotEmpty(await service.GetFrameAsync(source, source.DurationSeconds));
        var project = new SlicerProject { Source = source, CanvasWidth = 32, CanvasHeight = 64, Export = new(ExportProfile.Ffv1),
            Slices = [Slice.Create("A", new(0, 0, 32, 32), 0, 0), Slice.Create("B", new(32, 0, 32, 32), 0, 32)] };
        var output = FilePath("one-hour-output.mkv"); await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        Assert.InRange((await service.ProbeAsync(output)).DurationSeconds, 3599.9, 3600.1);
    }

    [Fact] public async Task DeepColorAndHdrAreNotSilentlyConvertedInExactMode()
    {
        var project = SlicerProject.LedPreset(new("source.png", 5616, 468, BitDepth: 16));
        var service = new ExportService(_settings, _runner, new CompositionService());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(project, FilePath("deep.png")));
        Assert.Contains("8 бит", error.Message);
        project = project with { Source = project.Source! with { BitDepth = 8, ColorTransfer = "smpte2084" } };
        error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(project, FilePath("hdr.png")));
        Assert.Contains("HDR", error.Message);
    }
    [Fact] [Trait("Category", "Integration")]
    public async Task AlphaCompositesOverOpaqueBlack()
    {
        var raw = FilePath("alpha.rgba"); await File.WriteAllBytesAsync(raw, [255, 0, 0, 128, 0, 255, 0, 255, 0, 0, 255, 0]);
        var source = FilePath("alpha.png");
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-f", "rawvideo", "-pixel_format", "rgba", "-video_size", "3x1", "-i", raw, "-frames:v", "1", source]);
        var project = new SlicerProject { Source = new(source, 3, 1), CanvasWidth = 5, CanvasHeight = 3, Slices = [Slice.Create("A", new(0, 0, 3, 1), 1, 1)] };
        var output = FilePath("alpha-output.png"); await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var rgb = await DecodeRgb(output); var expected = new byte[5 * 3 * 3]; expected[(5 + 1) * 3] = 128; expected[(5 + 2) * 3 + 1] = 255;
        Assert.Equal(expected, rgb);
    }
    [Fact] [Trait("Category", "Integration")]
    public async Task RotatedVideoMatchesTheDisplayedSourceFrame()
    {
        var basic = FilePath("rotation-base.mp4"); var path = FilePath("rotated.mp4");
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i", "testsrc=size=64x32:rate=5:duration=1", "-c:v", "libx264", "-pix_fmt", "yuv420p", basic]);
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-display_rotation", "90", "-i", basic, "-c", "copy", path]);
        var source = await new MediaService(_settings, _runner).ProbeAsync(path); Assert.Equal(32, source.Width); Assert.Equal(64, source.Height);
        var project = new SlicerProject { Source = source, CanvasWidth = 32, CanvasHeight = 64, Export = new(ExportProfile.Ffv1), Slices = [Slice.Create("A", new(0, 0, 32, 64), 0, 0)] };
        var output = FilePath("rotated-output.mkv"); await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        Assert.Equal(await DecodeRgb(path), await DecodeRgb(output));
    }

    [Theory] [InlineData(1)] [InlineData(3)] [InlineData(10)] [Trait("Category", "Integration")]
    public async Task ArbitrarySliceCountPreservesPixels(int count)
    {
        var (path, original) = await CreateImage(30, 6);
        var width = 30 / count;
        var slices = Enumerable.Range(0, count).Select(i => Slice.Create(i.ToString(), new(i * width, 0, width, 6), 0, i * 6)).ToArray();
        var project = new SlicerProject { Source = new(path, 30, 6), CanvasWidth = width, CanvasHeight = count * 6, Slices = slices };
        var output = FilePath("slices.png"); await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var expected = new byte[original.Length];
        foreach (var slice in slices) for (var y = 0; y < 6; y++)
            Buffer.BlockCopy(original, (y * 30 + slice.Source.X) * 3, expected, (slice.Destination.Y + y) * width * 3, width * 3);
        Assert.Equal(expected, await DecodeRgb(output));
    }

    [Fact] [Trait("Category", "Integration")]
    public async Task VfrTimestampsArePreserved()
    {
        var path = FilePath("vfr-source.mkv");
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i", "testsrc=size=64x32:rate=5:duration=1",
            "-vf", "setpts=if(lt(N\\,3)\\,N/(5*TB)\\,(N+2)/(5*TB))", "-fps_mode", "vfr", "-c:v", "ffv1", path]);
        var source = await new MediaService(_settings, _runner).ProbeAsync(path);
        var project = new SlicerProject { Source = source, CanvasWidth = 64, CanvasHeight = 32, Export = new(ExportProfile.Ffv1), Slices = [Slice.Create("A", new(0, 0, 64, 32), 0, 0)] };
        var output = FilePath("vfr-output.mkv"); await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var originalPts = await _runner.RunAsync(_settings.Current.FfprobePath, ["-v", "error", "-select_streams", "v:0", "-show_entries", "frame=best_effort_timestamp_time", "-of", "csv=p=0", path]);
        var actualPts = await _runner.RunAsync(_settings.Current.FfprobePath, ["-v", "error", "-select_streams", "v:0", "-show_entries", "frame=best_effort_timestamp_time", "-of", "csv=p=0", output]);
        Assert.Equal(originalPts, actualPts);
    }

    [Fact] [Trait("Category", "Integration")]
    public async Task CancelledExportDoesNotPublishOrLeaveTemporaryFile()
    {
        var path = FilePath("cancel-source.mkv");
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i", "testsrc=size=64x32:rate=30:duration=2", "-c:v", "ffv1", path]);
        var source = await new MediaService(_settings, _runner).ProbeAsync(path);
        var project = new SlicerProject { Source = source, CanvasWidth = 64, CanvasHeight = 32,
            Export = new(ExportProfile.H264), Slices = [Slice.Create("A", new(0, 0, 64, 32), 0, 0)] };
        using var cancellation = new CancellationTokenSource();
        var progress = new ImmediateProgress(_ => cancellation.Cancel());
        var output = FilePath("cancel-output.mp4");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output, progress, cancellation.Token));
        Assert.False(File.Exists(output)); Assert.Empty(Directory.GetFiles(_directory, ".ledslicer-*"));
    }
    private sealed class ImmediateProgress(Action<ExportProgress> action) : IProgress<ExportProgress>
    { public void Report(ExportProgress value) => action(value); }

    [Fact] [Trait("Category", "Integration")]
    public async Task ProcessCancellationAndOutputLimitTerminateDecoder()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _runner.RunAsync(_settings.Current.FfmpegPath,
            ["-v", "error", "-re", "-f", "lavfi", "-i", "testsrc=size=64x32:rate=30", "-f", "null", "-"], cancellation.Token));
        await Assert.ThrowsAsync<InvalidDataException>(() => _runner.RunAsync(_settings.Current.FfmpegPath,
            ["-v", "error", "-f", "lavfi", "-i", "testsrc=size=64x32:rate=30", "-frames:v", "1", "-f", "rawvideo", "pipe:1"], maxOutputBytes: 16));
    }
    [Fact] [Trait("Category", "Integration")]
    public async Task ExportProtectsSourceAndExistingDestination()
    {
        var (path, _) = await CreateImage(19, 11);
        var project = new SlicerProject { Source = new(path, 19, 11), CanvasWidth = 19, CanvasHeight = 11,
            Slices = [Slice.Create("A", new(0, 0, 19, 11), 0, 0)] };
        var service = new ExportService(_settings, _runner, new CompositionService());
        var original = await File.ReadAllBytesAsync(path);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ExportAsync(project, path));
        Assert.Equal(original, await File.ReadAllBytesAsync(path));
        var output = FilePath("existing.png"); await File.WriteAllTextAsync(output, "keep");
        await Assert.ThrowsAsync<IOException>(() => service.ExportAsync(project, output));
        Assert.Equal("keep", await File.ReadAllTextAsync(output));
    }
    [Fact] public async Task MissingFfmpegHasActionableError()
    {
        var error = await Assert.ThrowsAsync<MediaToolUnavailableException>(() => _runner.RunAsync(FilePath("missing-ffmpeg"), ["-version"]));
        Assert.Contains("настройки", error.Message);
    }

    [Theory] [InlineData(ExportProfile.Ffv1, ".mkv")] [InlineData(ExportProfile.H264, ".mp4")]
    [Trait("Category", "Integration")]
    public async Task VideoExportPreservesDurationAudioAndLosslessPixels(ExportProfile profile, string extension)
    {
        var path = FilePath("source.mkv");
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i",
            "testsrc=size=64x32:rate=5:duration=1", "-f", "lavfi", "-i", "sine=frequency=440:duration=1",
            "-c:v", "ffv1", "-pix_fmt", "bgr0", "-c:a", "flac", path]);
        var source = await new MediaService(_settings, _runner).ProbeAsync(path);
        var project = new SlicerProject { Source = source, CanvasWidth = 32, CanvasHeight = 64,
            Export = new(profile), Slices = [Slice.Create("A", new(0, 0, 32, 32), 0, 0), Slice.Create("B", new(32, 0, 32, 32), 0, 32)] };
        var output = FilePath("video" + extension);
        await new ExportService(_settings, _runner, new CompositionService()).ExportAsync(project, output);
        var result = await new MediaService(_settings, _runner).ProbeAsync(output);
        Assert.Equal(32, result.Width); Assert.Equal(64, result.Height); Assert.True(result.HasAudio);
        Assert.InRange(result.DurationSeconds, 0.99, 1.1);
        if (profile == ExportProfile.H264) Assert.Equal("aac", result.AudioCodec);
        else
        {
            var original = await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-i", path, "-map", "0:V:0", "-f", "rawvideo", "-pix_fmt", "rgb24", "pipe:1"]);
            var actual = await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-i", output, "-map", "0:V:0", "-f", "rawvideo", "-pix_fmt", "rgb24", "pipe:1"]);
            Assert.Equal(5 * 64 * 32 * 3, actual.Length);
            var expected = new byte[actual.Length];
            for (var f = 0; f < 5; f++) foreach (var slice in project.Slices) for (var y = 0; y < 32; y++)
                Buffer.BlockCopy(original, (f * 64 * 32 + y * 64 + slice.Source.X) * 3,
                    expected, (f * 32 * 64 + (slice.Destination.Y + y) * 32) * 3, 32 * 3);
            Assert.Equal(expected, actual);
        }
    }

    [Fact] [Trait("Category", "Integration")]
    public async Task PlaybackStreamsBoundedFramesAndCancels()
    {
        var path = FilePath("preview.mkv");
        await _runner.RunAsync(_settings.Current.FfmpegPath, ["-v", "error", "-f", "lavfi", "-i",
            "testsrc=size=64x32:rate=5:duration=1", "-c:v", "ffv1", "-pix_fmt", "bgr0", path]);
        var service = new MediaService(_settings, _runner);
        var source = await service.ProbeAsync(path);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var count = 0;
        await foreach (var frame in service.StreamAsync(source, 0, cancellation.Token))
        {
            Assert.Equal(64 * 32 * 4, frame.Bgra.Length);
            if (++count == 2) break;
        }
        Assert.Equal(2, count);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        { await foreach (var _ in service.StreamAsync(source, 0, cancellation.Token)) { } });
    }
}
