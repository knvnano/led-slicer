using LedSlicer.Infrastructure.FFmpeg;
using Xunit;

namespace LedSlicer.Tests;

public class ProbeTests
{
    [Fact] public void VideoTimelineDoesNotFollowLongerAudioTrack()
    {
        var source = MediaService.ParseProbe("input.mp4", """
        {"streams":[{"codec_type":"video","width":320,"height":160,"duration":"1.0","avg_frame_rate":"0/0","r_frame_rate":"25/1"},
        {"codec_type":"audio","duration":"2.0"}],"format":{"duration":"2.0"}}
        """);
        Assert.Equal(1, source.DurationSeconds); Assert.Equal(25, source.FramesPerSecond);
        var mkv = MediaService.ParseProbe("input.mkv", """
        {"streams":[{"codec_type":"video","width":320,"height":160,"tags":{"DURATION":"00:00:01.000000000"}}],"format":{"duration":"2.0"}}
        """);
        Assert.Equal(1, mkv.DurationSeconds);
    }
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
