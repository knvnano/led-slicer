using LedSlicer.Application;
using LedSlicer.Infrastructure;
using Xunit;

namespace LedSlicer.Tests;

public class InfrastructureTests
{
    [Fact] public void MultipleInstancesCanWriteTheSameLog()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            using (var first = new LogFeed(directory))
            using (var second = new LogFeed(directory))
            {
                first.Write("INFO", "first-instance"); second.Write("INFO", "second-instance");
            }
            var text = File.ReadAllText(Path.Combine(directory, "ledslicer.log"));
            Assert.Contains("first-instance", text); Assert.Contains("second-instance", text);
        }
        finally { Directory.Delete(directory, true); }
    }
    [Fact] public async Task SettingsPersistAndRejectInvalidValues()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var path = Path.Combine(directory, "settings.json");
        try
        {
            var service = new SettingsService(path);
            await service.SaveAsync(new("ffmpeg-custom", "probe-custom", 800, false, 8));
            var loaded = new SettingsService(path);
            Assert.Equal(800, loaded.Current.PreviewMaxWidth); Assert.False(loaded.Current.Animations);
            await Assert.ThrowsAsync<ArgumentException>(() => service.SaveAsync(new(PreviewMaxWidth: 0)));
            Assert.Equal(800, service.Current.PreviewMaxWidth);
            await File.WriteAllTextAsync(path, "{\"PreviewMaxWidth\":0}");
            Assert.Equal(1600, new SettingsService(path).Current.PreviewMaxWidth);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
    [Fact] public void LogFeedIsBoundedAndWritesFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            using (var log = new LogFeed(directory))
            {
                var events = 0; log.Added += _ => events++;
                for (var i = 0; i < 1100; i++) log.Write("INFO", $"event {i}");
                Assert.Equal(1000, log.Entries.Count); Assert.Equal(1100, events);
                Assert.Equal("event 1099", log.Entries[^1].Message);
            }
            Assert.Contains("event 1099", File.ReadAllText(Path.Combine(directory, "ledslicer.log")));
        }
        finally { Directory.Delete(directory, true); }
    }
}
