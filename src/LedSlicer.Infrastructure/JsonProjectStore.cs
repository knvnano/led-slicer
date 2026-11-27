using System.Text.Json;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure;

public sealed class JsonProjectStore : IProjectStore
{
    public static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    public async Task SaveAsync(string path, SlicerProject project, CancellationToken cancellationToken = default)
    {
        path = Path.GetFullPath(path);
        var relative = project.Source is { } source
            ? project with { Source = source with { Path = Path.GetRelativePath(Path.GetDirectoryName(path)!, source.Path) } }
            : project;
        await AtomicJson.WriteAsync(path, relative, cancellationToken);
    }
    public async Task<SlicerProject> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(path);
        var project = await JsonSerializer.DeserializeAsync<SlicerProject>(stream, JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("Пустой файл проекта.");
        if (project.SchemaVersion != 1) throw new InvalidDataException("Версия проекта не поддерживается этой версией Led Slicer.");
        if (project.Slices is null || project.Export is null || project.Slices.Any(x => x is null))
            throw new InvalidDataException("Повреждена структура проекта.");
        if (project.Slices.Length > 128 || project.Source is { } media && (string.IsNullOrWhiteSpace(media.Path) || media.Width < 1 || media.Height < 1 || (long)media.Width * media.Height > 100_000_000))
            throw new InvalidDataException("Недопустимые размеры исходника или число фрагментов.");
        if (project.Source is { } source)
            project = project with { Source = source with { Path = Path.GetFullPath(source.Path, Path.GetDirectoryName(Path.GetFullPath(path))!) } };
        return project;
    }
}

internal static class AtomicJson
{
    public static async Task WriteAsync<T>(string path, T value, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(value, JsonProjectStore.JsonOptions), cancellationToken);
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
