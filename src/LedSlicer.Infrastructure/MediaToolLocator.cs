namespace LedSlicer.Infrastructure;

public static class MediaToolLocator
{
    public static string UserToolsDirectory => Path.Combine(SettingsService.DataDirectory, "tools");
    public static string Resolve(string configured, string name, string? baseDirectory = null, string? userToolsDirectory = null)
    {
        var executable = name + (OperatingSystem.IsWindows() ? ".exe" : "");
        if (File.Exists(configured)) return Path.GetFullPath(configured);
        var automatic = configured == name || configured == executable;
        if (!automatic && !Path.IsPathRooted(configured)) return configured;
        baseDirectory ??= AppContext.BaseDirectory;
        var bundled = Path.Combine(baseDirectory, "tools", executable);
        if (File.Exists(bundled)) return bundled;
        var installed = Path.Combine(userToolsDirectory ?? UserToolsDirectory, executable);
        if (File.Exists(installed)) return installed;
        // Only inspect a known checkout, never unrelated parent directories.
        for (var directory = new DirectoryInfo(baseDirectory); directory is not null; directory = directory.Parent)
        {
            if (!File.Exists(Path.Combine(directory.FullName, "LedSlicer.sln"))) continue;
            var tools = Path.Combine(directory.FullName, "tools", "ffmpeg");
            if (Directory.Exists(tools))
                foreach (var build in Directory.EnumerateDirectories(tools).OrderByDescending(x => x, StringComparer.Ordinal))
                {
                    var candidate = Path.Combine(build, "bin", executable);
                    if (File.Exists(candidate)) return candidate;
                }
            break;
        }
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(directory)) continue;
            var candidate = Path.Combine(directory.Trim('"'), executable);
            if (File.Exists(candidate)) return candidate;
        }
        return configured;
    }
}
