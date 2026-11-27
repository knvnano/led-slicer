using LedSlicer.Application;
using LedSlicer.Domain;
using Xunit;

namespace LedSlicer.Tests;

public class SliceGeometryTests
{
    [Fact] public void SharedBoundaryRequiresActualContactAndUnlockedSlices()
    {
        var a = Slice.Create("A", new(0, 0, 50, 100), 0, 0);
        var b = Slice.Create("B", new(50, 0, 50, 100), 0, 100);
        var seam = Assert.Single(SliceGeometry.FindSharedBoundaries([a, b]));
        Assert.True(seam.Vertical); Assert.Equal(50, seam.Position);
        Assert.Empty(SliceGeometry.FindSharedBoundaries([a, b with { Locked = true }]));
        Assert.Empty(SliceGeometry.FindSharedBoundaries([a, b with { Source = b.Source with { X = 51 } }]));
        Assert.Empty(SliceGeometry.FindSharedBoundaries([a, b with { Source = b.Source with { Y = 100 } }]));
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public void BoundaryDragPreservesOuterEdgesAndOneToOneDimensions(bool vertical)
    {
        var a = Slice.Create("A", vertical ? new(0, 0, 50, 100) : new(0, 0, 100, 50), 0, 0);
        var b = Slice.Create("B", vertical ? new(50, 0, 50, 100) : new(0, 50, 100, 50), 0, 100);
        var pair = SliceGeometry.MoveBoundary(a, b, vertical, 65);
        if (vertical)
        {
            Assert.Equal(65, pair[0].Source.Width); Assert.Equal(65, pair[1].Source.X);
            Assert.Equal(100, pair[1].Source.X + pair[1].Source.Width);
        }
        else
        {
            Assert.Equal(65, pair[0].Source.Height); Assert.Equal(65, pair[1].Source.Y);
            Assert.Equal(100, pair[1].Source.Y + pair[1].Source.Height);
        }
        foreach (var slice in pair)
        {
            Assert.Equal(slice.Source.Width, slice.Destination.Width); Assert.Equal(slice.Source.Height, slice.Destination.Height);
            Assert.True(slice.Source.Fits(100, 100));
        }
        Assert.Equal(10000, pair.Sum(x => x.Source.Width * x.Source.Height));
    }
    [Fact] public void BoundaryClampsToPositiveSizesAndPreservesExplicitScaling()
    {
        var a = Slice.Create("A", new(0, 0, 50, 100), 0, 0) with { AllowScaling = true };
        var b = Slice.Create("B", new(50, 0, 50, 100), 0, 100);
        var pair = SliceGeometry.MoveBoundary(a, b, true, 1000);
        Assert.Equal(99, pair[0].Source.Width); Assert.Equal(1, pair[1].Source.Width);
        Assert.Equal(a.Destination, pair[0].Destination);
        pair = SliceGeometry.MoveBoundary(a, b, true, -1000);
        Assert.Equal(1, pair[0].Source.Width); Assert.Equal(99, pair[1].Source.Width);
    }
    [Fact] public void MagnetUsesNearestEdgeWithinScreenTolerance()
    {
        Assert.Equal(50, SliceGeometry.SnapEdge(48, [0, 50, 100], 3));
        Assert.Equal(46, SliceGeometry.SnapEdge(46, [0, 50, 100], 3));
        Assert.Equal(51, SliceGeometry.SnapEdge(50, [49, 51, 100], 3));
    }
}
