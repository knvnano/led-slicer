using System.Runtime.CompilerServices;
using LedSlicer.Application;
using LedSlicer.Domain;
using LedSlicer.Infrastructure;
using Xunit;

namespace LedSlicer.Tests;

public class PlaybackTests
{
    [Fact] public async Task SlowDecoderCancellationDoesNotBlockCallerOrStateLock()
    {
        using var release = new ManualResetEventSlim();
        var preview = new SlowCancellationPreview(release); using var service = new PlaybackService(preview);
        service.Load(Video); var playing = service.PlayAsync(); await preview.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        var timer = System.Diagnostics.Stopwatch.StartNew(); service.Pause(); timer.Stop();
        try
        {
            Assert.True(timer.Elapsed < TimeSpan.FromMilliseconds(500), $"Pause blocked for {timer.Elapsed}.");
            await preview.Cancelling.Task.WaitAsync(TimeSpan.FromSeconds(2));
            await Task.Run(() => service.Load(new("photo.png", 4, 2))).WaitAsync(TimeSpan.FromSeconds(1));
        }
        finally { release.Set(); }
        await playing.WaitAsync(TimeSpan.FromSeconds(3));
    }
    [Fact] public async Task SeekPublishesOnlyTargetPositionWithoutBouncingBack()
    {
        using var service = new PlaybackService(new FakePreview()); service.Load(Video); await service.SeekAsync(1);
        var positions = new List<double>(); service.StateChanged += state => positions.Add(state.Position);
        await service.SeekAsync(3);
        Assert.NotEmpty(positions); Assert.All(positions, value => Assert.Equal(3, value));
    }
    private sealed class SlowCancellationPreview(ManualResetEventSlim release) : IPreviewService
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelling { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<byte[]> GetFrameAsync(MediaSource source, double seconds, CancellationToken cancellationToken = default) => Task.FromResult(new byte[] { 1 });
        public async IAsyncEnumerable<PreviewFrame> StreamAsync(MediaSource source, double seconds, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var waiting = Task.Delay(Timeout.Infinite, cancellationToken);
            using var registration = cancellationToken.Register(() => { Cancelling.TrySetResult(); release.Wait(TimeSpan.FromSeconds(3)); });
            Started.TrySetResult(); await waiting; yield break;
        }
    }
    private static readonly MediaSource Video = new("video.mkv", 4, 2, 5, 25, false);
    [Fact] public async Task AllConsumersReceiveTheSameFramesAndNaturalEndShowsLastFrame()
    {
        var preview = new FakePreview(); using var service = new PlaybackService(preview);
        var first = new List<PlaybackVisual>(); var second = new List<PlaybackVisual>();
        service.FrameReady += frame => { first.Add(frame); return Task.CompletedTask; };
        service.FrameReady += frame => { second.Add(frame); return Task.CompletedTask; };
        service.Load(Video); await service.PlayAsync();
        Assert.Equal(4, first.Count); Assert.Equal(first.Count, second.Count);
        for (var i = 0; i < first.Count; i++) Assert.Same(first[i], second[i]);
        Assert.False(service.State.IsPlaying); Assert.Equal(4.96, service.State.Position, 6);
        Assert.NotNull(first[^1].Png); Assert.Equal(1, preview.MaximumActive);
    }
    [Fact] public async Task RapidSeeksCancelOlderRequestsAndReuseSingleDecoder()
    {
        var preview = new FakePreview(); using var service = new PlaybackService(preview);
        var delivered = new List<double>();
        service.FrameReady += frame => { delivered.Add(frame.Position); return Task.CompletedTask; };
        service.Load(Video);
        await Task.WhenAll(service.SeekAsync(1), service.SeekAsync(2), service.SeekAsync(3));
        Assert.Equal(new[] { 3d }, delivered); Assert.Equal(3, service.State.Position);
        await service.SeekAsync(999); Assert.Equal(4.96, service.State.Position, 6);
        await service.SeekAsync(-10); Assert.Equal(0, service.State.Position);
        Assert.Equal(1, preview.MaximumActive);
    }
    [Fact] public async Task PauseKeepsPositionAndChangingSourceRejectsOldFrames()
    {
        var preview = new FakePreview(); using var service = new PlaybackService(preview);
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.FrameReady += frame => { first.TrySetResult(); return Task.CompletedTask; };
        service.Load(Video); var playing = service.PlayAsync(); await first.Task.WaitAsync(TimeSpan.FromSeconds(2));
        service.Pause(); var position = service.State.Position; await playing;
        Assert.False(service.State.IsPlaying); Assert.Equal(position, service.State.Position);
        var pending = service.SeekAsync(3); service.Load(new("photo.png", 4, 2)); await pending;
        Assert.True(service.State.Source!.IsImage); Assert.Equal(0, service.State.Position);
        await service.PlayAsync(); Assert.False(service.State.IsPlaying);
    }
    private sealed class FakePreview : IPreviewService
    {
        private int _active;
        public int MaximumActive { get; private set; }
        private void Enter() { _active++; MaximumActive = Math.Max(MaximumActive, _active); }
        public async Task<byte[]> GetFrameAsync(MediaSource source, double seconds, CancellationToken cancellationToken = default)
        {
            Enter(); try { await Task.Delay(10, cancellationToken); return [1]; } finally { _active--; }
        }
        public async IAsyncEnumerable<PreviewFrame> StreamAsync(MediaSource source, double seconds, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Enter();
            try
            {
                for (var i = 0; i < 3; i++) { await Task.Delay(30, cancellationToken); yield return new(4, 2, seconds + i / 12d, new byte[32]); }
            }
            finally { _active--; }
        }
    }
}
