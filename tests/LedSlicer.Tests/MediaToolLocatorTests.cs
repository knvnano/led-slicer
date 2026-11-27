using LedSlicer.Infrastructure;
using Xunit;

namespace LedSlicer.Tests;

public class MediaToolLocatorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "led-tool-locator-" + Guid.NewGuid().ToString("N"));
    private string Tool => OperatingSystem.IsWindows() ? "ffprobe.exe" : "ffprobe";
    private string Create(string relative)
    {
        var path = Path.Combine(_root, relative); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, ""); return path;
    }
    [Fact] public void FindsLocalBundleAndRepairsStaleAbsolutePath()
    {
        var bundled = Create(Path.Combine("output", "tools", Tool)); var output = Path.Combine(_root, "output");
        Assert.Equal(bundled, MediaToolLocator.Resolve("ffprobe", "ffprobe", output));
        Assert.Equal(bundled, MediaToolLocator.Resolve(Path.Combine(_root, "moved", Tool), "ffprobe", output));
    }
    [Fact] public void FindsDownloadedToolsFromVisualStudioOutput()
    {
        Create("LedSlicer.sln");
        var tool = Create(Path.Combine("tools", "ffmpeg", "test-build", "bin", Tool));
        var output = Path.Combine(_root, "src", "LedSlicer.Desktop", "bin", "Debug", "net10.0"); Directory.CreateDirectory(output);
        Assert.Equal(tool, MediaToolLocator.Resolve("ffprobe", "ffprobe", output));
    }
    [Fact] public void RespectsExplicitExistingExecutableAndCustomCommand()
    {
        var configured = Create(Path.Combine("custom", Tool)); Create(Path.Combine("output", "tools", Tool));
        Assert.Equal(configured, MediaToolLocator.Resolve(configured, "ffprobe", Path.Combine(_root, "output")));
        Assert.Equal("my-custom-probe", MediaToolLocator.Resolve("my-custom-probe", "ffprobe", Path.Combine(_root, "output")));
    }
    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }
}
