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
