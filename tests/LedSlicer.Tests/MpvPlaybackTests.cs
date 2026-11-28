using LedSlicer.Application;
using LedSlicer.Domain;
using LedSlicer.Infrastructure.Mpv;
using Xunit;

namespace LedSlicer.Tests;

public sealed class MpvPlaybackTests
{
    [Theory]
    [InlineData(5616, 468, 1600, 1600, 133)]
    [InlineData(3840, 2160, 1600, 1600, 900)]
    [InlineData(320, 480, 1600, 320, 480)]
    [InlineData(7680, 4320, 3840, 1920, 1080)]
    [InlineData(2160, 3840, 1600, 608, 1080)]
    public void PreviewIsBoundedWithoutUpscaling(int w, int h, int setting, int expectedW, int expectedH)
        => Assert.Equal((expectedW, expectedH), MpvPlaybackService.PreviewSize(w, h, setting));

    [Fact]
    public async Task RapidSeeksKeepOnlyLatestTargetAndRejectInvalidPositions()
    {
        using var service = new MpvPlaybackService(new Settings(), new Log());
        // Image state exercises controls without loading any native library.
        service.Load(new MediaSource("photo.png", 100, 100, DurationSeconds: 20, FramesPerSecond: 25));
        for (var i = 0; i < 1000; i++) await service.SeekAsync(i / 100.0);
        Assert.Equal(9.99, service.State.Position, 5);
        await service.SeekAsync(double.NaN); Assert.Equal(9.99, service.State.Position, 5);
        await service.SeekAsync(-1); Assert.Equal(0, service.State.Position);
        await service.SeekAsync(100); Assert.Equal(19.96, service.State.Position, 5);
        var generation = service.State.Generation;
        service.Load(null);
        Assert.True(service.State.Generation > generation);
        Assert.False(service.State.IsPlaying);
        Assert.Equal(0, service.State.Position);
    }
    private sealed class Settings : ISettingsService
    {
        public AppSettings Current { get; } = new();
        public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
    private sealed class Log : ILogFeed
    {
        public IReadOnlyList<LogEntry> Entries => [];
        public event Action<LogEntry>? Added { add { } remove { } }
        public void Write(string level, string message, Exception? exception = null) { }
    }
}
