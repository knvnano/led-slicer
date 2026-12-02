using LedSlicer.Domain;

namespace LedSlicer.Application;

public interface IProjectStore
{
    Task SaveAsync(string path, SlicerProject project, CancellationToken cancellationToken = default);
    Task<SlicerProject> LoadAsync(string path, CancellationToken cancellationToken = default);
}

public sealed record AppSettings(string FfmpegPath = "ffmpeg", string FfprobePath = "ffprobe",
    int PreviewMaxWidth = 1600, bool Animations = true, int SnapSize = 1, string Language = "ru");
public interface ISettingsService
{
    AppSettings Current { get; }
    void RefreshTools() { }
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
}

public sealed record ToolInfo(string FfmpegVersion, string FfprobeVersion);
public interface IMediaProbeService
{
    Task<MediaSource> ProbeAsync(string path, CancellationToken cancellationToken = default);
    Task<ToolInfo> CheckToolsAsync(CancellationToken cancellationToken = default);
}

public interface IPreviewService
{
    Task<byte[]> GetFrameAsync(MediaSource source, double seconds, CancellationToken cancellationToken = default);
    IAsyncEnumerable<PreviewFrame> StreamAsync(MediaSource source, double seconds, CancellationToken cancellationToken = default);
}
public sealed record PreviewFrame(int Width, int Height, double Seconds, byte[] Bgra);

public interface ICompositionService { string BuildFilter(SlicerProject project); }
public sealed record ExportProgress(double Fraction, double Seconds, string Speed);
public interface IExportService
{
    Task ExportAsync(SlicerProject project, string destination, IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

public sealed record LogEntry(DateTimeOffset Time, string Level, string Message);
public interface ILogFeed
{
    IReadOnlyList<LogEntry> Entries { get; }
    event Action<LogEntry>? Added;
    void Write(string level, string message, Exception? exception = null);
}
