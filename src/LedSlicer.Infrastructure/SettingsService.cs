using System.Text.Json;
using LedSlicer.Application;

namespace LedSlicer.Infrastructure;

public sealed class SettingsService : ISettingsService
{
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LedSlicer");
    private readonly string _path;
    public AppSettings Current { get; private set; } = new();
    public SettingsService(string? path = null)
    {
        var defaults = new AppSettings(MediaToolLocator.Resolve("ffmpeg", "ffmpeg"), MediaToolLocator.Resolve("ffprobe", "ffprobe"));
        Current = defaults;
        _path = path ?? Path.Combine(DataDirectory, "settings.json");
        try
        {
            if (File.Exists(_path)) Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonProjectStore.JsonOptions) ?? defaults;
            Validate(Current);
            Current = ResolveTools(Current);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or ArgumentException) { Current = defaults; }
    }
    private static AppSettings ResolveTools(AppSettings settings) => settings with
    { FfmpegPath = MediaToolLocator.Resolve(settings.FfmpegPath, "ffmpeg"), FfprobePath = MediaToolLocator.Resolve(settings.FfprobePath, "ffprobe") };
    public void RefreshTools() => Current = ResolveTools(Current);
    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        Validate(settings);
        settings = ResolveTools(settings);
        await AtomicJson.WriteAsync(_path, settings, cancellationToken); Current = settings;
    }
    private static void Validate(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.FfmpegPath) || string.IsNullOrWhiteSpace(settings.FfprobePath))
            throw new ArgumentException("Укажите путь к FFmpeg и ffprobe.");
        if (settings.PreviewMaxWidth is < 320 or > 3840 || settings.SnapSize is < 1 or > 256)
            throw new ArgumentException("Предпросмотр: 320–3840 px; шаг сетки: 1–256 px.");
    }
}
