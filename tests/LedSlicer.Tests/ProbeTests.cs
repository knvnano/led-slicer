using LedSlicer.Infrastructure.FFmpeg;
using Xunit;

namespace LedSlicer.Tests;

public class ProbeTests
{
    [Theory] [InlineData(5616, 468)] [InlineData(100, 1000000)] [InlineData(32768, 3000)]
    public void PreviewBoundsBothDimensions(int width, int height)
    {
        var size = PreviewGeometry.Fit(width, height, 1600);
        Assert.InRange(size.Width, 1, 1600); Assert.InRange(size.Height, 1, 2160);
    }
    [Fact] public void RotatedVideoUsesDisplayedDimensionsAndRetainsFractionalFps()
    {
        var source = MediaService.ParseProbe("input.mp4", """
        {"streams":[{"codec_type":"video","width":1920,"height":1080,"avg_frame_rate":"30000/1001",
        "duration":"12.5","side_data_list":[{"rotation":-90}]}, {"codec_type":"audio","codec_name":"aac"}]}
        """);
        Assert.Equal(1080, source.Width); Assert.Equal(1920, source.Height);
        Assert.InRange(source.FramesPerSecond, 29.97, 29.98); Assert.True(source.HasAudio);
    }
    [Fact] public void PngIsRecognizedWithoutInventedDuration()
    {
        var source = MediaService.ParseProbe("image.png", """
        {"streams":[{"codec_type":"video","width":5616,"height":468,"avg_frame_rate":"0/0"}]}
        """);
        Assert.True(source.IsImage); Assert.Equal(0, source.DurationSeconds);
    }
}
