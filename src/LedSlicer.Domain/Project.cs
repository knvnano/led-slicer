namespace LedSlicer.Domain;

public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public bool Fits(int width, int height) => X >= 0 && Y >= 0 && Width > 0 && Height > 0
        && (long)X + Width <= width && (long)Y + Height <= height;
}

public sealed record MediaSource(string Path, int Width, int Height, double DurationSeconds = 0,
    double FramesPerSecond = 0, bool IsImage = true, bool HasAudio = false, string AudioCodec = "",
    int Rotation = 0, string SampleAspectRatio = "1:1", int BitDepth = 8, string ColorTransfer = "");

public enum MirrorMode { None, Horizontal, Vertical }

public sealed record Slice(Guid Id, string Name, PixelRect Source, PixelRect Destination,
    bool AllowScaling = false, bool Locked = false, int Rotation = 0, MirrorMode Mirror = MirrorMode.None)
{
    public Slice CycleMirror() => Locked ? this : this with { Mirror = Mirror switch {
        MirrorMode.None => MirrorMode.Horizontal, MirrorMode.Horizontal => MirrorMode.Vertical, _ => MirrorMode.None } };
    [System.Text.Json.Serialization.JsonIgnore] public int RotatedWidth => Rotation is 90 or 270 ? Source.Height : Source.Width;
    [System.Text.Json.Serialization.JsonIgnore] public int RotatedHeight => Rotation is 90 or 270 ? Source.Width : Source.Height;
    public Slice RotateClockwise() => Locked ? this : this with { Rotation = (Rotation + 90) % 360,
        Destination = Destination with { Width = Destination.Height, Height = Destination.Width } };
    public static Slice Create(string name, PixelRect source, int x, int y) =>
        new(Guid.NewGuid(), name, source, new(x, y, source.Width, source.Height));
}

public enum ExportProfile { Png, Jpeg, H264, Ffv1 }
public enum AudioMode { Auto, Encode, Mute }
public sealed record ExportOptions(ExportProfile Profile = ExportProfile.Png, int Quality = 18,
    double FramesPerSecond = 0, AudioMode Audio = AudioMode.Auto, bool DirectionMarkers = false);

public sealed record SlicerProject
{
    public int SchemaVersion { get; init; } = 1;
    public string Name { get; init; } = L.T("Text0077");
    public MediaSource? Source { get; init; }
    public int CanvasWidth { get; init; } = 1920;
    public int CanvasHeight { get; init; } = 1080;
    public Slice[] Slices { get; init; } = [];
    public ExportOptions Export { get; init; } = new();

    public static SlicerProject LedPreset(MediaSource? source = null) => new()
    {
        Name = "LED 5616 × 468", Source = source, CanvasWidth = 2496, CanvasHeight = 1404,
        Slices = [Slice.Create("A", new(0, 0, 2496, 468), 0, 0),
            Slice.Create("B", new(2496, 0, 2288, 468), 0, 468),
            Slice.Create("C", new(4784, 0, 832, 468), 0, 936)]
    };

    public string[] Validate(bool requireSource = true)
    {
        var errors = new List<string>();
        if (SchemaVersion != 1) errors.Add(L.T("Text0078"));
        if (CanvasWidth is < 1 or > 32768 || CanvasHeight is < 1 or > 32768)
            errors.Add(L.T("Text0079"));
        if ((long)CanvasWidth * CanvasHeight > 100_000_000) errors.Add(L.T("Text0080"));
        if (requireSource && Source is null) errors.Add(L.T("Text0081"));
        if (Slices.Length == 0) errors.Add(L.T("Text0082"));
        if (Slices.Length > 128) errors.Add(L.T("Text0083"));
        if (Slices.Select(x => x.Id).Distinct().Count() != Slices.Length) errors.Add(L.T("Text0084"));
        foreach (var slice in Slices)
        {
            if (Source is { } source && !slice.Source.Fits(source.Width, source.Height))
                errors.Add(L.F("Text0085", slice.Name));
            if (!slice.Destination.Fits(CanvasWidth, CanvasHeight)) errors.Add(L.F("Text0086", slice.Name));
            if (slice.Rotation is not (0 or 90 or 180 or 270)) errors.Add(L.F("Text0087", slice.Name));
            if (!Enum.IsDefined(slice.Mirror)) errors.Add(L.F("MirrorInvalid", slice.Name));
            if (!slice.AllowScaling && (slice.RotatedWidth != slice.Destination.Width || slice.RotatedHeight != slice.Destination.Height))
                errors.Add(L.F("Text0088", slice.Name));
        }
        return errors.ToArray();
    }
}
