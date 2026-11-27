using System.Globalization;
using System.Text;
using System.Text.Json;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure.FFmpeg;

public sealed partial class MediaService(ISettingsService settings, ProcessRunner runner) : IMediaProbeService, IPreviewService
{
    public async Task<ToolInfo> CheckToolsAsync(CancellationToken cancellationToken = default)
    {
        settings.RefreshTools();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var ffmpeg = await runner.RunAsync(settings.Current.FfmpegPath, ["-version"], timeout.Token);
        var ffprobe = await runner.RunAsync(settings.Current.FfprobePath, ["-version"], timeout.Token);
        return new(Encoding.UTF8.GetString(ffmpeg).Split('\n')[0], Encoding.UTF8.GetString(ffprobe).Split('\n')[0]);
    }
    public async Task<MediaSource> ProbeAsync(string path, CancellationToken cancellationToken = default)
    {
        settings.RefreshTools();
        path = Path.GetFullPath(path);
        if (!File.Exists(path)) throw new FileNotFoundException("Исходный файл не найден.", path);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var json = await runner.RunAsync(settings.Current.FfprobePath,
            ["-v", "error", "-show_streams", "-show_format", "-of", "json", path], timeout.Token);
        return ParseProbe(path, Encoding.UTF8.GetString(json));
    }
    public static MediaSource ParseProbe(string path, string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var streams = root.GetProperty("streams").EnumerateArray().ToArray();
        var stream = streams.FirstOrDefault(x => Text(x, "codec_type") == "video" &&
            (!x.TryGetProperty("disposition", out var d) || !d.TryGetProperty("attached_pic", out var a) || a.GetInt32() == 0));
        if (stream.ValueKind == JsonValueKind.Undefined) throw new InvalidDataException("В файле нет видеопотока или изображения.");
        var width = stream.GetProperty("width").GetInt32(); var height = stream.GetProperty("height").GetInt32();
        var rotation = 0;
        if (stream.TryGetProperty("side_data_list", out var side))
            foreach (var item in side.EnumerateArray())
                if (item.TryGetProperty("rotation", out var angle)) rotation = (int)Math.Round(angle.GetDouble());
        if (rotation % 90 != 0) throw new InvalidDataException("Для этой версии требуется поворот видео, кратный 90°.");
        if (Math.Abs(rotation % 180) == 90) (width, height) = (height, width);
        if (width <= 0 || height <= 0 || (long)width * height > 100_000_000) throw new InvalidDataException("Некорректный или слишком большой кадр (лимит 100 Мп).");
        var duration = Number(Text(stream, "duration"));
        if (duration <= 0 && stream.TryGetProperty("tags", out var tags))
        {
            var parts = Text(tags, "DURATION").Split(':');
            if (parts.Length == 3) duration = Number(parts[0]) * 3600 + Number(parts[1]) * 60 + Number(parts[2]);
        }
        if (duration <= 0 && root.TryGetProperty("format", out var format)) duration = Number(Text(format, "duration"));
        var fps = Fraction(Text(stream, "avg_frame_rate"));
        if (fps <= 0) fps = Fraction(Text(stream, "r_frame_rate"));
        var audio = streams.FirstOrDefault(x => Text(x, "codec_type") == "audio");
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var image = new[] { ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff", ".webp" }.Contains(ext)
            && (duration <= 0 || Text(stream, "nb_frames") == "1");
        var bitDepth = (int)Number(Text(stream, "bits_per_raw_sample"));
        if (bitDepth <= 0)
        {
            var pixelFormat = Text(stream, "pix_fmt");
            var match = System.Text.RegularExpressions.Regex.Match(pixelFormat, @"(?:p|gray|rgb|bgr|rgba|bgra)(9|10|12|14|16|48|64)(?:le|be)?$");
            bitDepth = match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 8;
            if (bitDepth is 48 or 64) bitDepth = 16;
        }
        return new(path, width, height, image ? 0 : duration, fps, image,
            audio.ValueKind != JsonValueKind.Undefined, Text(audio, "codec_name"), rotation, Text(stream, "sample_aspect_ratio"), bitDepth, Text(stream, "color_transfer"));
    }
    public async Task<byte[]> GetFrameAsync(MediaSource source, double seconds, CancellationToken cancellationToken = default)
    {
        var size = PreviewGeometry.Fit(source.Width, source.Height, settings.Current.PreviewMaxWidth);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var args = new List<string> { "-v", "error", "-nostdin" };
        if (!source.IsImage)
        {
            var lastFrame = source.DurationSeconds > 0 ? Math.Max(0, source.DurationSeconds - 1 / Math.Max(1, source.FramesPerSecond)) : Math.Max(0, seconds);
            args.AddRange(["-ss", Math.Clamp(seconds, 0, lastFrame).ToString("0.######", CultureInfo.InvariantCulture)]);
        }
        args.AddRange(["-i", source.Path, "-map", "0:V:0", "-frames:v", "1", "-vf",
            $"scale={size.Width}:{size.Height},setsar=1", "-f", "image2pipe", "-c:v", "png", "pipe:1"]);
        return await runner.RunAsync(settings.Current.FfmpegPath, args, timeout.Token);
    }
    private static string Text(JsonElement element, string name) => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) ? value.ToString() : "";
    private static double Number(string value) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) && double.IsFinite(result) ? result : 0;
    private static double Fraction(string value) { var parts = value.Split('/'); return parts.Length == 2 && Number(parts[1]) != 0 ? Number(parts[0]) / Number(parts[1]) : Number(value); }
}
