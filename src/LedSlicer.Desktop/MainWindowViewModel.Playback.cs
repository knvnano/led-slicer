using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private double _playbackPosition;
    [ObservableProperty] private double _duration;
    private CancellationTokenSource? _playbackCancellation, _seekCancellation;
    private int _previewVersion;
    private bool _settingPosition;
    public bool IsVideo => Project.Source is { IsImage: false };
    public string PlayLabel => IsPlaying ? "Ⅱ Пауза" : "▶ Смотреть";
    public string TimeLabel => $"{TimeSpan.FromSeconds(Math.Max(0, PlaybackPosition)):hh\\:mm\\:ss} / {TimeSpan.FromSeconds(Math.Max(0, Duration)):hh\\:mm\\:ss}";
    partial void OnIsPlayingChanged(bool value) => OnPropertyChanged(nameof(PlayLabel));
    partial void OnPlaybackPositionChanged(double value)
    {
        OnPropertyChanged(nameof(TimeLabel));
        if (!_settingPosition && Project.Source is { IsImage: false }) { PausePlayback(); _ = SeekAsync(value); }
    }
    private void UpdateTimeline()
    {
        PausePlayback(); Duration = Project.Source?.DurationSeconds ?? 0;
        _settingPosition = true; PlaybackPosition = 0; _settingPosition = false;
        OnPropertyChanged(nameof(IsVideo)); OnPropertyChanged(nameof(TimeLabel));
    }
    [RelayCommand] private void TogglePlayback()
    {
        if (IsPlaying) PausePlayback(); else if (IsVideo && !IsBusy) _ = PlayAsync();
    }
    private void PausePlayback()
    {
        _playbackCancellation?.Cancel(); _seekCancellation?.Cancel();
        _previewVersion++; IsPlaying = false;
    }
    private async Task SeekAsync(double seconds)
    {
        if (Project.Source is not { } source) return;
        var version = ++_previewVersion;
        using var cancellation = new CancellationTokenSource(); _seekCancellation = cancellation;
        try
        {
            await Task.Delay(100, cancellation.Token);
            var bytes = await preview.GetFrameAsync(source, Math.Clamp(seconds, 0, Math.Max(0, Duration - 0.001)), cancellation.Token);
            if (version != _previewVersion) return;
            using var stream = new MemoryStream(bytes); ReplacePreview(new Bitmap(stream));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (version == _previewVersion) Status = ex.Message; }
        finally { if (ReferenceEquals(_seekCancellation, cancellation)) _seekCancellation = null; }
    }
    private async Task PlayAsync()
    {
        if (Project.Source is not { } source) return;
        PausePlayback(); var version = ++_previewVersion;
        using var cancellation = new CancellationTokenSource(); _playbackCancellation = cancellation;
        IsPlaying = true;
        try
        {
            var start = PlaybackPosition >= Duration - 0.1 ? 0 : PlaybackPosition;
            await foreach (var frame in preview.StreamAsync(source, start, cancellation.Token))
            {
                if (version != _previewVersion) break;
                var bitmap = new WriteableBitmap(new PixelSize(frame.Width, frame.Height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
                using (var locked = bitmap.Lock())
                    for (var y = 0; y < frame.Height; y++) Marshal.Copy(frame.Bgra, y * frame.Width * 4, locked.Address + y * locked.RowBytes, frame.Width * 4);
                ReplacePreview(bitmap);
                _settingPosition = true; PlaybackPosition = frame.Seconds; _settingPosition = false;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (version == _previewVersion) Status = ex.Message; }
        finally { if (ReferenceEquals(_playbackCancellation, cancellation)) { _playbackCancellation = null; IsPlaying = false; } }
    }
    private void ReplacePreview(Bitmap bitmap) { var old = PreviewBitmap; PreviewBitmap = bitmap; old?.Dispose(); }
}
