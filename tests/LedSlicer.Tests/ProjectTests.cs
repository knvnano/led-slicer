using LedSlicer.Application;
using LedSlicer.Domain;
using LedSlicer.Infrastructure;
using Xunit;

namespace LedSlicer.Tests;

public class ProjectTests
{
    [Fact] public void PresetCoversExactSourceAndFitsOutput()
    {
        var project = SlicerProject.LedPreset(new("source.png", 5616, 468));
        Assert.Empty(project.Validate());
        Assert.Equal(5616, project.Slices.Sum(x => x.Source.Width));
        Assert.Equal(4784, project.Slices[2].Source.X);
        Assert.Equal(936, project.Slices[2].Destination.Y);
    }
    [Fact] public void InvalidBoundsAndUnrequestedScalingAreRejected()
    {
        var project = new SlicerProject { Source = new("s", 10, 10), Slices =
            [Slice.Create("A", new(9, 0, 2, 10), 1920, 0) with { Destination = new(1920, 0, 3, 10) }] };
        Assert.Equal(3, project.Validate().Length);
        Assert.False(new PixelRect(int.MaxValue, 0, 100, 100).Fits(int.MaxValue, 100));
    }
    [Fact] public void UndoRedoAndBranchPreserveSnapshots()
    {
        var session = new ProjectSession();
        session.Apply(SlicerProject.LedPreset()); session.Apply(session.Current with { CanvasWidth = 3000 });
        session.Undo(); Assert.Equal(2496, session.Current.CanvasWidth);
        session.Redo(); Assert.Equal(3000, session.Current.CanvasWidth);
        session.Undo(); session.Apply(session.Current with { CanvasWidth = 2700 }); Assert.False(session.CanRedo);
    }
    [Fact] public async Task ProjectRoundTripResolvesRelativeSource()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "project.ledslicer.json");
            var source = Path.Combine(directory, "контент с пробелами.png");
            var store = new JsonProjectStore();
            await store.SaveAsync(path, SlicerProject.LedPreset(new(source, 5616, 468)));
            var loaded = await store.LoadAsync(path);
            Assert.Equal(source, loaded.Source!.Path); Assert.Empty(loaded.Validate());
            Assert.DoesNotContain(directory.Replace("\\", "\\\\"), await File.ReadAllTextAsync(path));
        }
        finally { Directory.Delete(directory, true); }
    }
}
