using System.Text.Json;
using LedSlicer.Application;
using LedSlicer.Domain;
using Xunit;

namespace LedSlicer.Tests;

public class SliceRotationTests
{
    [Fact] public void FourClicksRestoreGeometryAndRotationSurvivesSerialization()
    {
        var original = Slice.Create("A", new(5, 6, 70, 30), 10, 20);
        var slice = original.RotateClockwise();
        Assert.Equal(90, slice.Rotation); Assert.Equal(new PixelRect(10, 20, 30, 70), slice.Destination);
        Assert.Equal(slice, JsonSerializer.Deserialize<Slice>(JsonSerializer.Serialize(slice)));
        var resized = SliceGeometry.WithSource(slice, new(5, 6, 60, 25));
        Assert.Equal(new PixelRect(10, 20, 25, 60), resized.Destination);
        for (var i = 0; i < 3; i++) slice = slice.RotateClockwise();
        Assert.Equal(original, slice);
        Assert.Equal(original with { Locked = true }, (original with { Locked = true }).RotateClockwise());
    }
    [Fact] public void ValidationUsesRotatedDimensionsAndRejectsUnsupportedAngle()
    {
        var slice = Slice.Create("A", new(0, 0, 70, 30), 0, 0).RotateClockwise();
        var project = new SlicerProject { Source = new("a.png", 70, 30), CanvasWidth = 30, CanvasHeight = 70, Slices = [slice] };
        Assert.Empty(project.Validate());
        Assert.NotEmpty((project with { Slices = [slice with { Rotation = 45 }] }).Validate());
    }
}
