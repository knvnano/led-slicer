using System.Text.Json;
using LedSlicer.Domain;
using Xunit;

namespace LedSlicer.Tests;

public class SliceMirrorTests
{
    [Fact] public void MirrorCyclesPreserveGeometryAndRoundTrip()
    {
        var original = Slice.Create("A", new(3, 5, 70, 30), 10, 20).RotateClockwise();
        var horizontal = original.CycleMirror();
        Assert.Equal(MirrorMode.Horizontal, horizontal.Mirror);
        Assert.Equal(original.Source, horizontal.Source); Assert.Equal(original.Destination, horizontal.Destination);
        Assert.Equal(horizontal, JsonSerializer.Deserialize<Slice>(JsonSerializer.Serialize(horizontal)));
        var vertical = horizontal.CycleMirror(); Assert.Equal(MirrorMode.Vertical, vertical.Mirror);
        Assert.Equal(original, vertical.CycleMirror());
        Assert.Equal(horizontal with { Locked = true }, (horizontal with { Locked = true }).CycleMirror());
        var oldJson = JsonSerializer.Serialize(original).Replace(",\"Mirror\":0", "");
        Assert.Equal(MirrorMode.None, JsonSerializer.Deserialize<Slice>(oldJson)!.Mirror);
    }
    [Fact] public void InvalidMirrorModesAreRejected()
    {
        var slice = Slice.Create("A", new(0, 0, 10, 10), 0, 0) with { Mirror = (MirrorMode)99 };
        Assert.NotEmpty(new SlicerProject { Source = new("a.png", 10, 10), CanvasWidth = 10, CanvasHeight = 10, Slices = [slice] }.Validate());
    }
}
