namespace LedSlicer.Domain;

public readonly record struct MarkerBox(PixelRect Rect, bool Foreground);

// Integer rectangles shared by preview and FFmpeg; orientation follows clockwise slice rotation.
public static class DirectionMarker
{
    public static IEnumerable<MarkerBox> Boxes(int width, int height, int rotation, MirrorMode mirror = MirrorMode.None)
    {
        var odd = rotation is 90 or 270;
        var w = odd ? height : width; var h = odd ? width : height;
        var size = Math.Max(1, Math.Min(64, Math.Min(w, h) / 3));
        var x = (w - size) / 2; var y = (h - size) / 2;
        var margin = Math.Max(1, size / 8);
        var left = Math.Max(0, x - margin); var top = Math.Max(0, y - margin);
        yield return Transform(new(left, top, Math.Min(w, x + size + margin) - left, Math.Min(h, y + size + margin) - top), false);
        var head = Math.Max(1, size / 2);
        for (var row = 0; row < head; row++)
        {
            var half = head == 1 ? 0 : row * ((size - 1) / 2) / (head - 1);
            yield return Transform(new(x + (size - 1) / 2 - half, y + row, half * 2 + 1, 1), true);
        }
        if (size > head)
        {
            var shaft = Math.Max(1, size / 3);
            yield return Transform(new(x + (size - shaft) / 2, y + head, shaft, size - head), true);
        }
        MarkerBox Transform(PixelRect rect, bool foreground)
        {
            var rotated = rotation switch {
            90 => new(h - rect.Y - rect.Height, rect.X, rect.Height, rect.Width),
            180 => new(w - rect.X - rect.Width, h - rect.Y - rect.Height, rect.Width, rect.Height),
            270 => new(rect.Y, w - rect.X - rect.Width, rect.Height, rect.Width),
            _ => rect
            };
            return new(mirror switch {
                MirrorMode.Horizontal => rotated with { X = width - rotated.X - rotated.Width },
                MirrorMode.Vertical => rotated with { Y = height - rotated.Y - rotated.Height },
                _ => rotated }, foreground);
        }
    }
}
