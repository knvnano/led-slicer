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
        _path = path ?? Path.Combine(DataDirectory, "settings.json");
        try { if (File.Exists(_path)) Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonProjectStore.JsonOptions) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
    }
    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(settings.FfmpegPath) || string.IsNullOrWhiteSpace(settings.FfprobePath))
            throw new ArgumentException("Укажите путь к FFmpeg и ffprobe.");
        if (settings.PreviewMaxWidth is < 320 or > 3840 || settings.SnapSize is < 1 or > 256)
            throw new ArgumentException("Предпросмотр: 320–3840 px; шаг сетки: 1–256 px.");
        await AtomicJson.WriteAsync(_path, settings, cancellationToken); Current = settings;
    }
}
