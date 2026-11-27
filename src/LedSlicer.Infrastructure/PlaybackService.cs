using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure;

/// <summary>One decoder and one clock shared by all preview surfaces; consumers acknowledge each frame.</summary>
public sealed class PlaybackService(IPreviewService preview) : IPlaybackService
{
    private long _generation;
    private CancellationTokenSource? _cancellation;
    private Task _operation = Task.CompletedTask;
    private bool _disposed;
    private readonly object _gate = new();
    public PlaybackState State { get; private set; } = new(0, null, 0, false);
    public event Action<PlaybackState>? StateChanged;
    public event Func<PlaybackVisual, Task>? FrameReady;
    public event Action<Exception>? Failed;

    public void Load(MediaSource? source)
    {
        var generation = CancelCurrent(); Publish(new(generation, source, 0, false));
    }
    public void Pause()
    {
        var generation = CancelCurrent();
        Publish(State with { Generation = generation, IsPlaying = false });
    }
    private long CancelCurrent()
    {
        CancellationTokenSource? cancellation;
        long generation;
        lock (_gate)
        {
            generation = Interlocked.Increment(ref _generation);
            cancellation = _cancellation; _cancellation = null;
        }
        // Cancellation runs arbitrary decoder callbacks synchronously. Never hold the state lock here.
        if (cancellation is not null) _ = CancelDecoderAsync(cancellation);
        return generation;
    }
    private async Task CancelDecoderAsync(CancellationTokenSource cancellation)
    {
        try { await cancellation.CancelAsync().ConfigureAwait(false); }
        catch (ObjectDisposedException) { /* The decoder already completed. */ }
        catch (Exception ex) { if (!_disposed) Failed?.Invoke(ex); }
    }
    public Task PlayAsync()
    {
        if (_disposed || State.Source is not { IsImage: false } source || State.IsPlaying) return Task.CompletedTask;
        var position = State.Position >= State.LastFramePosition ? 0 : State.Position;
        return Start(source, position, true);
    }
    public Task SeekAsync(double seconds)
    {
        if (_disposed || State.Source is not { IsImage: false } source) return Task.CompletedTask;
        return Start(source, Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, State.LastFramePosition), false);
    }
    private Task Start(MediaSource source, double position, bool play)
    {
        var generation = CancelCurrent(); var previous = _operation;
        var cancellation = new CancellationTokenSource(); lock (_gate) _cancellation = cancellation;
        Publish(new(generation, source, position, play));
        // Even a completed previous task must not start a decoder on the UI synchronization context.
        _operation = Task.Run(() => RunAsync(previous, source, position, play, generation, cancellation));
        return _operation;
    }
    private async Task RunAsync(Task previous, MediaSource source, double position, bool play, long generation, CancellationTokenSource cancellation)
    {
        try
        {
            // Stop/await the previous decoder before opening a new one, including rapid seeks.
            await previous.ConfigureAwait(false);
            cancellation.Token.ThrowIfCancellationRequested();
            if (play)
            {
                await foreach (var frame in preview.StreamAsync(source, position, cancellation.Token).ConfigureAwait(false))
                {
                    if (generation != _generation || _disposed) return;
                    var time = State.Duration > 0 ? Math.Clamp(frame.Seconds, 0, State.LastFramePosition) : Math.Max(0, frame.Seconds);
                    Publish(new(generation, source, time, true));
                    await DeliverAsync(new(generation, time, Raw: frame)).ConfigureAwait(false);
                }
                if (generation == _generation && !_disposed && State.Duration > 0)
                {
                    var last = State.LastFramePosition;
                    var png = await preview.GetFrameAsync(source, last, cancellation.Token).ConfigureAwait(false);
                    if (generation == _generation && !_disposed)
                    { Publish(new(generation, source, last, true)); await DeliverAsync(new(generation, last, Png: png)).ConfigureAwait(false); }
                }
            }
            else
            {
                await Task.Delay(80, cancellation.Token).ConfigureAwait(false);
                var png = await preview.GetFrameAsync(source, position, cancellation.Token).ConfigureAwait(false);
                if (generation == _generation && !_disposed) await DeliverAsync(new(generation, position, Png: png)).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (generation == _generation && !_disposed) Failed?.Invoke(ex); }
        finally
        {
            lock (_gate) { if (ReferenceEquals(_cancellation, cancellation)) _cancellation = null; }
            cancellation.Dispose();
            if (generation == _generation && !_disposed) Publish(State with { IsPlaying = false });
        }
    }
    private async Task DeliverAsync(PlaybackVisual frame)
    {
        if (FrameReady is not { } listeners) return;
        foreach (var listener in listeners.GetInvocationList().Cast<Func<PlaybackVisual, Task>>())
        {
            if (frame.Generation != _generation || _disposed) return;
            await listener(frame).ConfigureAwait(false);
        }
    }
    private void Publish(PlaybackState state)
    {
        lock (_gate) { if (_disposed || state.Generation != _generation) return; State = state; }
        StateChanged?.Invoke(state);
    }
    public void Dispose() { if (_disposed) return; Pause(); _disposed = true; }
}
