using LedSlicer.Application;
using LedSlicer.Domain;
using System.Globalization;
using System.Text;

namespace LedSlicer.Infrastructure.FFmpeg;

public sealed class ExportService(ISettingsService settings, ProcessRunner runner, ICompositionService composition) : IExportService
{
    public async Task ExportAsync(SlicerProject project, string destination, IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        project = project with { Slices = project.Slices.ToArray() };
        var filter = composition.BuildFilter(project);
        var source = project.Source!;
        if (source.ColorTransfer is "smpte2084" or "arib-std-b67")
            throw new InvalidOperationException(L.T("Text0089"));
        if (source.BitDepth > 8 && project.Export.Profile is ExportProfile.Png or ExportProfile.Ffv1)
            throw new InvalidOperationException(L.T("Text0090"));
        if (!File.Exists(source.Path)) throw new FileNotFoundException(L.T("Text0091"), source.Path);
        destination = Path.GetFullPath(destination);
        if (string.Equals(Path.GetFullPath(source.Path), destination, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidOperationException(L.T("Text0092"));
        if (File.Exists(destination)) throw new IOException(L.T("Text0093"));
        var image = project.Export.Profile is ExportProfile.Png or ExportProfile.Jpeg;
        if (source.IsImage != image) throw new InvalidOperationException(L.T("Text0094"));
        if (project.Export.Quality is < 0 or > 51 || !double.IsFinite(project.Export.FramesPerSecond) || project.Export.FramesPerSecond is < 0 or > 240)
            throw new ArgumentException(L.T("Text0095"));
        if (project.Export.Profile == ExportProfile.H264 && (project.CanvasWidth % 2 != 0 || project.CanvasHeight % 2 != 0))
            throw new InvalidOperationException(L.T("Text0096"));
        var (extension, encoder, pixelFormat) = project.Export.Profile switch
        {
            ExportProfile.Png => (".png", "png", "rgba"), ExportProfile.Jpeg => (".jpg", "mjpeg", "yuvj444p"),
            ExportProfile.H264 => (".mp4", "libx264", "yuv420p"), ExportProfile.Ffv1 => (".mkv", "ffv1", "bgr0"),
            _ => throw new ArgumentException(L.T("Text0097"))
        };
        if (!Path.GetExtension(destination).Equals(extension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(L.F("Text0098", extension));
        var temp = Path.Combine(Path.GetDirectoryName(destination)!, $".ledslicer-{Guid.NewGuid():N}{extension}");
        var filterFile = temp + ".filter";
        await CheckCapabilitiesAsync(encoder, cancellationToken);
        var args = new List<string> { "-hide_banner", "-v", "error", "-nostdin", "-n", "-i", source.Path,
            "-/filter_complex", filterFile, "-map", "[out]", "-c:v", encoder, "-pix_fmt", pixelFormat };
        if (image) args.AddRange(["-frames:v", "1", "-an"]);
        else
        {
            args.AddRange(["-fps_mode", "vfr", "-map_metadata", "-1"]);
            if (project.Export.FramesPerSecond > 0) args.AddRange(["-r", project.Export.FramesPerSecond.ToString("0.######", CultureInfo.InvariantCulture), "-fps_mode", "cfr"]);
            if (project.Export.Audio == AudioMode.Mute || !source.HasAudio) args.Add("-an");
            else
            {
                var copy = project.Export.Audio == AudioMode.Auto && (project.Export.Profile == ExportProfile.Ffv1 || new[] { "aac", "mp3", "alac" }.Contains(source.AudioCodec));
                args.AddRange(["-map", "0:a:0?", "-c:a", copy ? "copy" : project.Export.Profile == ExportProfile.H264 ? "aac" : "flac"]);
            }
        }
        if (project.Export.Profile == ExportProfile.H264) args.AddRange(["-crf", project.Export.Quality.ToString(CultureInfo.InvariantCulture), "-preset", "medium", "-movflags", "+faststart"]);
        if (project.Export.Profile == ExportProfile.Ffv1) args.AddRange(["-level", "3", "-g", "1", "-slicecrc", "1"]);
        if (project.Export.Profile == ExportProfile.Jpeg) args.AddRange(["-q:v", "2"]);
        args.AddRange(["-progress", "pipe:1", "-nostats"]);
        args.Add(temp);
        var seconds = 0d; var speed = "";
        try
        {
            await File.WriteAllTextAsync(filterFile, filter, new UTF8Encoding(false), cancellationToken);
            await runner.RunAsync(settings.Current.FfmpegPath, args, cancellationToken, line =>
            {
                var pair = line.Split('=', 2); if (pair.Length != 2) return;
                if (pair[0] == "out_time_us" && double.TryParse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var microseconds)) seconds = microseconds / 1_000_000;
                if (pair[0] == "speed") speed = pair[1];
                if (pair[0] == "progress") progress?.Report(new(source.DurationSeconds > 0 ? Math.Clamp(seconds / source.DurationSeconds, 0, 0.999) : 0, seconds, speed));
            });
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temp, destination);
            progress?.Report(new(1, 0, ""));
        }
        finally { if (File.Exists(temp)) File.Delete(temp); if (File.Exists(filterFile)) File.Delete(filterFile); }
    }
    private async Task CheckCapabilitiesAsync(string encoder, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var encoders = Encoding.UTF8.GetString(await runner.RunAsync(settings.Current.FfmpegPath, ["-v", "error", "-encoders"], timeout.Token));
        if (!encoders.Split('\n').Any(x => x.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1) == encoder))
            throw new InvalidOperationException(L.F("Text0099", encoder));
        var filters = Encoding.UTF8.GetString(await runner.RunAsync(settings.Current.FfmpegPath, ["-v", "error", "-filters"], timeout.Token));
        foreach (var required in new[] { "split", "crop", "overlay", "pad", "format", "setsar", "lutrgb", "scale" })
            if (!filters.Split('\n').Any(x => x.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ElementAtOrDefault(1) == required))
                throw new InvalidOperationException(L.F("Text0100", required));
    }
}
