using System.Text;
using LedSlicer.Application;
using LedSlicer.Domain;

namespace LedSlicer.Infrastructure.FFmpeg;

public sealed class CompositionService : ICompositionService
{
    public string BuildFilter(SlicerProject project)
    {
        var errors = project.Validate();
        if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors));
        var filter = new StringBuilder($"[0:V:0]format=rgba,setsar=1,split={project.Slices.Length + 1}[bg]");
        for (var i = 0; i < project.Slices.Length; i++) filter.Append($"[s{i}]");
        filter.Append($";[bg]crop=1:1:0:0:exact=1,lutrgb=r=0:g=0:b=0:a=255,pad={project.CanvasWidth}:{project.CanvasHeight}:0:0:color=black[b0]");
        for (var i = 0; i < project.Slices.Length; i++)
        {
            var slice = project.Slices[i]; var r = slice.Source; var d = slice.Destination;
            filter.Append($";[s{i}]crop={r.Width}:{r.Height}:{r.X}:{r.Y}:exact=1");
            filter.Append(slice.Rotation switch { 90 => ",transpose=clock", 180 => ",hflip,vflip", 270 => ",transpose=cclock", _ => "" });
            if (slice.RotatedWidth != d.Width || slice.RotatedHeight != d.Height) filter.Append($",scale={d.Width}:{d.Height}:flags=lanczos");
            filter.Append(slice.Mirror switch { MirrorMode.Horizontal => ",hflip", MirrorMode.Vertical => ",vflip", _ => "" });
            if (project.Export.DirectionMarkers)
                foreach (var box in DirectionMarker.Boxes(d.Width, d.Height, slice.Rotation, slice.Mirror))
                {
                    var b = box.Rect;
                    filter.Append($",drawbox=x={b.X}:y={b.Y}:w={b.Width}:h={b.Height}:color={(box.Foreground ? "0xFFE066" : "black")}:t=fill");
                }
            filter.Append($"[c{i}];[b{i}][c{i}]overlay=x={d.X}:y={d.Y}:format=rgb:shortest=1:repeatlast=0[b{i + 1}]");
        }
        filter.Append($";[b{project.Slices.Length}]setsar=1[out]");
        return filter.ToString();
    }
}
