using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure.Mpv;

/// <summary>One decoder and one reduced GPU render target, shared by both canvases.</summary>
public sealed class MpvPlaybackService : IPlaybackService
{
    private readonly ISettingsService _settings;
    private readonly ILogFeed _log;
    private readonly object _gate = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _worker;
    private PlaybackState _state = new(0, null, 0, false);
    private bool _disposed, _scrubbing, _looping;
    public void SetLooping(bool active) { lock (_gate) { if (_disposed) return; _looping = active; } _wake.Set(); }
    private long _seekRevision;
    private double _target;
    private long _seekTicks;
    public PlaybackState State { get { lock (_gate) return _state; } }
    public event Action<PlaybackState>? StateChanged;
    public event Func<PlaybackVisual, Task>? FrameReady;
    public event Action<Exception>? Failed;
    public MpvPlaybackService(ISettingsService settings, ILogFeed log)
    {
        _settings = settings; _log = log;
        _worker = new Thread(Work) { IsBackground = true, Name = "Led Slicer libmpv" }; _worker.Start();
    }
    public void Load(MediaSource? source)
    {
        lock (_gate) { if (_disposed) return; _state = new(_state.Generation + 1, source, 0, false); _seekRevision = 0; _scrubbing = false; }
        Notify();
    }
    public Task PlayAsync()
    {
        if (State.Position >= State.LastFramePosition) _ = SeekAsync(0);
        lock (_gate) { if (_disposed) return Task.CompletedTask; _state = _state with { IsPlaying = true }; }
        Notify(); return Task.CompletedTask;
    }
    public void Pause()
    {
        lock (_gate) { if (_disposed) return; _state = _state with { IsPlaying = false }; }
        Notify();
    }
    public Task SeekAsync(double seconds)
    {
        lock (_gate)
        {
            if (_disposed || !double.IsFinite(seconds)) return Task.CompletedTask;
            _target = Math.Clamp(seconds, 0, _state.LastFramePosition); _seekRevision++; _seekTicks = Stopwatch.GetTimestamp();
            _state = _state with { Position = _target };
        }
        Notify(); return Task.CompletedTask;
    }
    public void SetScrubbing(bool active)
    {
        lock (_gate) { if (_disposed) return; _scrubbing = active; _seekTicks = active ? Stopwatch.GetTimestamp() : 0; }
        _wake.Set();
    }
    private void Notify() { StateChanged?.Invoke(State); _wake.Set(); }
    private void Work()
    {
        long loaded = -1;
        while (true)
        {
            PlaybackState state;
            lock (_gate) { if (_disposed) return; state = _state; }
            if (state.Generation == loaded || state.Source is not { IsImage: false }) { _wake.WaitOne(20); continue; }
            loaded = state.Generation;
            try { RunSession(state); }
            catch (Exception ex)
            {
                if (State.Generation == loaded)
                {
                    lock (_gate) _state = _state with { IsPlaying = false };
                    StateChanged?.Invoke(State); Failed?.Invoke(ex);
                }
            }
        }
    }
    private void RunSession(PlaybackState initial)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("В этом прототипе поверхность libmpv реализована для Windows. Для Linux/macOS нужен адаптер OpenGL; экспорт остаётся доступен.");
        var source = initial.Source!;
        var size = PreviewSize(source.Width, source.Height, _settings.Current.PreviewMaxWidth);
        nint handle = 0;
        try
        {
            handle = MpvNative.mpv_create();
            if (handle == 0) throw new InvalidOperationException("Не удалось создать libmpv.");
            foreach (var (name, value) in new[] { ("config", "no"), ("vo", "libmpv"), ("hwdec", "auto-copy"), ("pause", "yes"), ("keep-open", "yes"), ("audio", "no"), ("sub", "no"), ("osd-level", "0"), ("terminal", "no"), ("cache", "yes"), ("demuxer-max-bytes", "64MiB"), ("demuxer-max-back-bytes", "16MiB") })
                MpvNative.Check(MpvNative.mpv_set_option_string(handle, name, value));
            MpvNative.Check(MpvNative.mpv_initialize(handle));
            using var renderer = new MpvFrameRenderer(handle, initial.Generation, size.Width, size.Height, DeliverAsync, _log);
            MpvNative.Command(handle, "loadfile", source.Path);
            _log.Write("INFO", $"libmpv: постоянный декодер, hwdec=auto-copy, предпросмотр {size.Width}×{size.Height}; без создания прокси-файла.");
            long sentRevision = 0; bool exactPending = false, loaded = false; bool? paused = true, appliedLoop = null;
            var lastSeek = Stopwatch.StartNew(); var lastState = Stopwatch.StartNew();
            string? decoder = null;
            while (true)
            {
                renderer.ThrowIfFailed();
                PlaybackState current; long revision, ticks; double target; bool scrubbing, looping;
                lock (_gate)
                {
                    if (_disposed || _state.Generation != initial.Generation) return;
                    current = _state; revision = _seekRevision; target = _target; ticks = _seekTicks; scrubbing = _scrubbing; looping = _looping;
                }
                for (var i = 0; i < 64; i++)
                {
                    var ev = Marshal.PtrToStructure<MpvNative.Event>(MpvNative.mpv_wait_event(handle, 0));
                    if (ev.Id == 0) break;
                    if (ev.Id == 8) loaded = true; // MPV_EVENT_FILE_LOADED
                    if (ev.Error < 0) throw new InvalidOperationException($"libmpv: команда завершилась с ошибкой {ev.Error}.");
                    if (ev.Id == 7 && !loaded) throw new InvalidOperationException("libmpv не смог открыть видео.");
                }
                if (!loaded) { _wake.WaitOne(5); continue; }
                if (appliedLoop != looping) { MpvNative.Check(MpvNative.mpv_set_property_string(handle, "loop-file", looping ? "inf" : "no")); appliedLoop = looping; }
                var quiet = ticks == 0 || Stopwatch.GetElapsedTime(ticks).TotalMilliseconds >= 150;
                var pending = revision != sentRevision;
                var shouldPause = !current.IsPlaying || scrubbing || pending || exactPending;
                if (paused != shouldPause) { MpvNative.Check(MpvNative.mpv_set_property_string(handle, "pause", shouldPause ? "yes" : "no")); paused = shouldPause; }
                if (pending && (quiet || lastSeek.ElapsedMilliseconds >= 70))
                {
                    MpvNative.Command(handle, "seek", target.ToString("R", CultureInfo.InvariantCulture), scrubbing || !quiet ? "absolute+keyframes" : "absolute+exact");
                    sentRevision = revision; exactPending = scrubbing || !quiet; lastSeek.Restart();
                }
                else if (exactPending && quiet && !scrubbing)
                {
                    MpvNative.Command(handle, "seek", target.ToString("R", CultureInfo.InvariantCulture), "absolute+exact");
                    exactPending = false; lastSeek.Restart();
                }
                var position = double.TryParse(MpvNative.Get(handle, "time-pos"), CultureInfo.InvariantCulture, out var p) ? p : current.Position;
                renderer.SetPosition(position);
                var seeking = MpvNative.Get(handle, "seeking") == "yes" || pending || exactPending || lastSeek.ElapsedMilliseconds < 100;
                if (!seeking && !scrubbing && lastState.ElapsedMilliseconds >= 80)
                {
                    var ended = MpvNative.Get(handle, "eof-reached") == "yes";
                    lock (_gate)
                    {
                        if (_state.Generation == initial.Generation && _seekRevision == sentRevision)
                            _state = _state with { Position = Math.Clamp(position, 0, _state.LastFramePosition), IsPlaying = _state.IsPlaying && (!ended || looping) };
                    }
                    StateChanged?.Invoke(State); lastState.Restart();
                    var actualDecoder = MpvNative.Get(handle, "hwdec-current");
                    if (actualDecoder != decoder && actualDecoder is not null)
                    {
                        decoder = actualDecoder;
                        var label = string.IsNullOrEmpty(decoder) || decoder == "no" ? "CPU" : decoder;
                        lock (_gate) if (_state.Generation == initial.Generation) _state = _state with { PreviewInfo = $"libmpv · {size.Width}×{size.Height} · {label}" };
                        _log.Write("INFO", $"libmpv: активный декодер — {label}.");
                    }
                }
                _wake.WaitOne(5);
            }
        }
        finally
        {
            if (handle != 0) MpvNative.mpv_terminate_destroy(handle);
        }
    }
    private async Task DeliverAsync(PlaybackVisual frame)
    {
        if (FrameReady is not { } handlers) return;
        foreach (Func<PlaybackVisual, Task> handler in handlers.GetInvocationList()) await handler(frame).ConfigureAwait(false);
    }
    public static (int Width, int Height) PreviewSize(int width, int height, int requestedWidth)
    {
        var scale = Math.Min(1, Math.Min(Math.Clamp(requestedWidth, 320, 1920) / (double)width, 1080.0 / height));
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
    public void Dispose()
    {
        lock (_gate) { if (_disposed) return; _disposed = true; }
        _wake.Set(); // Native teardown stays off the UI thread; worker is background.
    }
}
