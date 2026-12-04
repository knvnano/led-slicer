using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Application;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private bool _loopPlayback;
    partial void OnLoopPlaybackChanged(bool value) => playback.SetLooping(value);
    public Task TogglePlaybackAsync()
    {
        if (!CanPlayback) return Task.CompletedTask;
        if (playback.State.IsPlaying) { playback.Pause(); return Task.CompletedTask; }
        return playback.PlayAsync();
    }
    [ObservableProperty] private double _playbackPosition;
    [ObservableProperty] private double _duration;
    [ObservableProperty] private double _lastFramePosition;
    [ObservableProperty] private string _playbackInfo = "";
    private bool _settingPosition;
    public bool IsVideo => Project.Source is { IsImage: false };
    public bool CanPlayback => IsVideo && !IsBusy;
    public bool CanPause => CanPlayback && IsPlaying;
    public string TimeLabel => $"{FormatTime(PlaybackPosition)} / {FormatTime(Duration)}";
    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return $"{(int)time.TotalHours:00}:{time.Minutes:00}:{time.Seconds:00}.{time.Milliseconds:000}";
    }
    private void InitializePlayback()
    {
        playback.FrameReady += PlaybackFrameReady;
        playback.StateChanged += PlaybackStateChanged;
        playback.Failed += PlaybackFailed;
    }
    partial void OnIsBusyChanged(bool value) { NotifyPlaybackCommands(); NotifyBatchState(); }
    partial void OnIsPlayingChanged(bool value) => NotifyPlaybackCommands();
    private void NotifyPlaybackCommands()
    {
        OnPropertyChanged(nameof(CanPlayback)); OnPropertyChanged(nameof(CanPause));
        PlayCommand.NotifyCanExecuteChanged(); PauseCommand.NotifyCanExecuteChanged();
        FirstFrameCommand.NotifyCanExecuteChanged(); LastFrameCommand.NotifyCanExecuteChanged();
    }
    partial void OnPlaybackPositionChanged(double value)
    {
        OnPropertyChanged(nameof(TimeLabel));
        if (!_settingPosition && CanPlayback) _ = playback.SeekAsync(value);
    }
    private void UpdateTimeline()
    {
        playback.Load(Project.Source); OnPropertyChanged(nameof(IsVideo)); NotifyPlaybackCommands();
    }
    [RelayCommand(CanExecute = nameof(CanPlayback))] private Task PlayAsync() => playback.PlayAsync();
    [RelayCommand(CanExecute = nameof(CanPause))] private void Pause() => playback.Pause();
    [RelayCommand(CanExecute = nameof(CanPlayback))] private Task FirstFrameAsync() => playback.SeekAsync(0);
    [RelayCommand(CanExecute = nameof(CanPlayback))] private Task LastFrameAsync() => playback.SeekAsync(playback.State.LastFramePosition);
    private void PausePlayback() => playback.Pause();
    public void SetPlaybackScrubbing(bool active) => playback.SetScrubbing(active);
    private void PlaybackStateChanged(PlaybackState state)
    {
        void Apply()
        {
            if (_disposed || state.Generation != playback.State.Generation) return;
            IsPlaying = state.IsPlaying; Duration = state.Duration; LastFramePosition = state.LastFramePosition;
            PlaybackInfo = state.PreviewInfo;
            _settingPosition = true;
            try { PlaybackPosition = state.Position; }
            finally { _settingPosition = false; }
            OnPropertyChanged(nameof(TimeLabel));
        }
        if (Dispatcher.UIThread.CheckAccess()) Apply(); else Dispatcher.UIThread.Post(Apply);
    }
    private async Task PlaybackFrameReady(PlaybackVisual frame)
    {
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_disposed || frame.Generation != playback.State.Generation) return;
            if (frame.Raw is { } raw)
            {
                var bitmap = new WriteableBitmap(new PixelSize(raw.Width, raw.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
                using (var locked = bitmap.Lock())
                    for (var y = 0; y < raw.Height; y++) Marshal.Copy(raw.Bgra, y * raw.Width * 4, locked.Address + y * locked.RowBytes, raw.Width * 4);
                ReplacePreview(bitmap);
            }
            else if (frame.Png is { } png)
            {
                using var stream = new MemoryStream(png); ReplacePreview(new Bitmap(stream));
            }
        });
    }
    private void PlaybackFailed(Exception exception) => Dispatcher.UIThread.Post(() => { if (!_disposed) ReportError(exception); });
    private void ReplacePreview(Bitmap bitmap) { var old = PreviewBitmap; PreviewBitmap = bitmap; old?.Dispose(); }
}
