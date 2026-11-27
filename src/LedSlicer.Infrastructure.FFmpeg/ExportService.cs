using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure.FFmpeg;

public sealed class ExportService(ISettingsService settings, ProcessRunner runner, ICompositionService composition) : IExportService
{
    public async Task ExportAsync(SlicerProject project, string destination, IProgress<ExportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        project = project with { Slices = project.Slices.ToArray() };
        var filter = composition.BuildFilter(project);
        var source = project.Source!;
        if (!File.Exists(source.Path)) throw new FileNotFoundException("Исходник не найден.", source.Path);
        destination = Path.GetFullPath(destination);
        if (string.Equals(Path.GetFullPath(source.Path), destination, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new InvalidOperationException("Нельзя перезаписать исходный файл.");
        if (File.Exists(destination)) throw new IOException("Файл назначения уже существует. Выберите новое имя.");
        if (!source.IsImage || project.Export.Profile is not (ExportProfile.Png or ExportProfile.Jpeg))
            throw new InvalidOperationException("На этом этапе доступен экспорт изображений PNG и JPEG.");
        var extension = project.Export.Profile == ExportProfile.Png ? ".png" : ".jpg";
        if (!Path.GetExtension(destination).Equals(extension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"Для выбранного профиля требуется расширение {extension}.");
        var temp = Path.Combine(Path.GetDirectoryName(destination)!, $".ledslicer-{Guid.NewGuid():N}{extension}");
        var args = new List<string> { "-hide_banner", "-v", "error", "-nostdin", "-n", "-i", source.Path,
            "-filter_complex", filter, "-map", "[out]", "-frames:v", "1", "-an" };
        args.AddRange(project.Export.Profile == ExportProfile.Png ? ["-c:v", "png", "-pix_fmt", "rgba"] : new[] { "-c:v", "mjpeg", "-q:v", "2", "-pix_fmt", "yuvj444p" });
        args.Add(temp);
        try
        {
            await runner.RunAsync(settings.Current.FfmpegPath, args, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temp, destination);
            progress?.Report(new(1, 0, ""));
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
