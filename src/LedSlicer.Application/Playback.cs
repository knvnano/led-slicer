using LedSlicer.Domain;

namespace LedSlicer.Application;

public sealed record PlaybackState(long Generation, MediaSource? Source, double Position, bool IsPlaying, string PreviewInfo = "")
{
    public double Duration => Source?.DurationSeconds ?? 0;
    public double LastFramePosition => Math.Max(0, Duration - 1 / Math.Max(1, Source?.FramesPerSecond ?? 1));
}
public sealed record PlaybackVisual(long Generation, double Position, PreviewFrame? Raw = null, byte[]? Png = null);

public interface IPlaybackService : IDisposable
{
    PlaybackState State { get; }
    event Action<PlaybackState>? StateChanged;
    event Func<PlaybackVisual, Task>? FrameReady;
    event Action<Exception>? Failed;
    void Load(MediaSource? source);
    Task PlayAsync();
    void Pause();
    Task SeekAsync(double seconds);
    void SetScrubbing(bool active) { }
    void SetLooping(bool active) { }
}
