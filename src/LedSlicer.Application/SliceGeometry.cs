using LedSlicer.Domain;

namespace LedSlicer.Application;

public sealed record SharedBoundary(Guid First, Guid Second, bool Vertical, int Position, int Start, int End, int HandleEnd);

public static class SliceGeometry
{
    public static SharedBoundary[] FindSharedBoundaries(IEnumerable<Slice> slices)
    {
        var items = slices.Where(x => !x.Locked).ToArray(); var result = new List<SharedBoundary>();
        for (var i = 0; i < items.Length; i++) for (var j = i + 1; j < items.Length; j++)
        {
            var a = items[i]; var b = items[j];
            if (a.Source.X > b.Source.X) (a, b) = (b, a);
            var start = Math.Max(a.Source.Y, b.Source.Y); var end = Math.Min(a.Source.Y + a.Source.Height, b.Source.Y + b.Source.Height);
            if (a.Source.X + a.Source.Width == b.Source.X && end > start)
                result.Add(new(a.Id, b.Id, true, b.Source.X, start, end, Math.Max(a.Source.Y + a.Source.Height, b.Source.Y + b.Source.Height)));
            a = items[i]; b = items[j]; if (a.Source.Y > b.Source.Y) (a, b) = (b, a);
            start = Math.Max(a.Source.X, b.Source.X); end = Math.Min(a.Source.X + a.Source.Width, b.Source.X + b.Source.Width);
            if (a.Source.Y + a.Source.Height == b.Source.Y && end > start)
                result.Add(new(a.Id, b.Id, false, b.Source.Y, start, end, Math.Max(a.Source.X + a.Source.Width, b.Source.X + b.Source.Width)));
        }
        return result.ToArray();
    }
    public static Slice WithSource(Slice slice, PixelRect source) => slice with { Source = source,
        Destination = slice.AllowScaling ? slice.Destination : slice.Destination with {
            Width = slice.Rotation is 90 or 270 ? source.Height : source.Width,
            Height = slice.Rotation is 90 or 270 ? source.Width : source.Height } };

    public static Slice[] MoveBoundary(Slice first, Slice second, bool vertical, int position)
    {
        var a = first.Source; var b = second.Source;
        if (first.Locked || second.Locked) return [first, second];
        if (vertical)
        {
            position = Math.Clamp(position, a.X + 1, b.X + b.Width - 1);
            return [WithSource(first, a with { Width = position - a.X }), WithSource(second, b with { X = position, Width = b.X + b.Width - position })];
        }
        position = Math.Clamp(position, a.Y + 1, b.Y + b.Height - 1);
        return [WithSource(first, a with { Height = position - a.Y }), WithSource(second, b with { Y = position, Height = b.Y + b.Height - position })];
    }
    public static int SnapEdge(int value, IEnumerable<int> edges, double tolerance)
    {
        var best = value; var distance = tolerance;
        foreach (var edge in edges)
            if (Math.Abs((long)edge - value) <= distance) { distance = Math.Abs((long)edge - value); best = edge; }
        return best;
    }
}
