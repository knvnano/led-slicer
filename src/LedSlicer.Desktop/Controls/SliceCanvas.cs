using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using LedSlicer.Domain;
using LedSlicer.Application;
using PixelRect = LedSlicer.Domain.PixelRect;

namespace LedSlicer.Desktop.Controls;

public sealed class SliceCanvas : Control
{
    public static readonly StyledProperty<SlicerProject?> ProjectProperty = AvaloniaProperty.Register<SliceCanvas, SlicerProject?>(nameof(Project));
    public static readonly StyledProperty<Bitmap?> PreviewProperty = AvaloniaProperty.Register<SliceCanvas, Bitmap?>(nameof(Preview));
    public static readonly StyledProperty<Guid?> SelectedIdProperty = AvaloniaProperty.Register<SliceCanvas, Guid?>(nameof(SelectedId));
    public static readonly StyledProperty<bool> IsOutputProperty = AvaloniaProperty.Register<SliceCanvas, bool>(nameof(IsOutput));
    public static readonly StyledProperty<bool> DrawModeProperty = AvaloniaProperty.Register<SliceCanvas, bool>(nameof(DrawMode));
    public static readonly StyledProperty<int> SnapSizeProperty = AvaloniaProperty.Register<SliceCanvas, int>(nameof(SnapSize), 1);
    public SlicerProject? Project { get => GetValue(ProjectProperty); set => SetValue(ProjectProperty, value); }
    public Bitmap? Preview { get => GetValue(PreviewProperty); set => SetValue(PreviewProperty, value); }
    public Guid? SelectedId { get => GetValue(SelectedIdProperty); set => SetValue(SelectedIdProperty, value); }
    public bool IsOutput { get => GetValue(IsOutputProperty); set => SetValue(IsOutputProperty, value); }
    public bool DrawMode { get => GetValue(DrawModeProperty); set => SetValue(DrawModeProperty, value); }
    public int SnapSize { get => GetValue(SnapSizeProperty); set => SetValue(SnapSizeProperty, value); }
    public event Action<Guid?>? SliceSelected;
    public event Action<Slice>? SliceEdited;
    public event Action<Slice[]>? SlicesEdited;
    public event Action<PixelRect>? RegionCreated;
    private double _zoom = 1;
    private Vector _pan;
    private Point _start, _last;
    private Slice? _editing, _original;
    private Slice? _partnerOriginal, _partnerEditing;
    private SharedBoundary? _boundary;
    private int? _snapGuideX, _snapGuideY;
    private int _corner = -1;
    private bool _panning, _drawing;
    private PixelRect? _drawRect;
    private static readonly Color[] Colors = [Color.Parse("#85E6C4"), Color.Parse("#82B4FF"), Color.Parse("#FFC783"), Color.Parse("#C5A2FF")];
    static SliceCanvas() => AffectsRender<SliceCanvas>(ProjectProperty, PreviewProperty, SelectedIdProperty, IsOutputProperty);
    public SliceCanvas() { Focusable = true; ClipToBounds = true; }
    public void Fit() { _zoom = 1; _pan = default; InvalidateVisual(); }
    private (double Scale, Point Origin, int Width, int Height) Transform()
    {
        var w = IsOutput ? Project?.CanvasWidth ?? 1920 : Project?.Source?.Width ?? 1920;
        var h = IsOutput ? Project?.CanvasHeight ?? 1080 : Project?.Source?.Height ?? 1080;
        w = Math.Max(1, w); h = Math.Max(1, h);
        var scale = Math.Max(0.0001, Math.Min(Math.Max(1, Bounds.Width - 40) / w, Math.Max(1, Bounds.Height - 40) / h)) * _zoom;
        return (scale, new Point((Bounds.Width - w * scale) / 2 + _pan.X, (Bounds.Height - h * scale) / 2 + _pan.Y), w, h);
    }
    private Point ToPixel(Point point) { var t = Transform(); return new((point.X - t.Origin.X) / t.Scale, (point.Y - t.Origin.Y) / t.Scale); }
    private Rect ToScreen(PixelRect rect) { var t = Transform(); return new(t.Origin.X + rect.X * t.Scale, t.Origin.Y + rect.Y * t.Scale, Math.Max(0, rect.Width * t.Scale), Math.Max(0, rect.Height * t.Scale)); }
    private PixelRect RectOf(Slice slice) => IsOutput ? slice.Destination : slice.Source;
    private Slice PreviewSlice(Slice slice) => _editing?.Id == slice.Id ? _editing : _partnerEditing?.Id == slice.Id ? _partnerEditing : slice;
    public override void Render(DrawingContext context)
    {
        context.FillRectangle(new SolidColorBrush(Color.Parse("#0C0F14")), Bounds.WithX(0).WithY(0));
        var t = Transform(); var canvas = new Rect(t.Origin, new Size(t.Width * t.Scale, t.Height * t.Scale));
        context.FillRectangle(Brushes.Black, canvas);
        using (context.PushClip(canvas))
        {
            if (!IsOutput && Preview is { } full) context.DrawImage(full, new Rect(full.Size), canvas);
            if (Project is { } project)
                for (var i = 0; i < project.Slices.Length; i++)
                {
                    var slice = PreviewSlice(project.Slices[i]);
                    var rect = ToScreen(RectOf(slice));
                    if (IsOutput && Preview is { } image && project.Source is { } source && slice.Source.Fits(source.Width, source.Height))
                    {
                        var crop = new Rect(slice.Source.X * image.Size.Width / source.Width, slice.Source.Y * image.Size.Height / source.Height,
                            slice.Source.Width * image.Size.Width / source.Width, slice.Source.Height * image.Size.Height / source.Height);
                        if (slice.Rotation == 0 && slice.Mirror == MirrorMode.None) context.DrawImage(image, crop, rect);
                        else
                        {
                            var center = rect.Center;
                            var transform = Matrix.CreateTranslation(-center.X, -center.Y)
                                * Matrix.CreateRotation(slice.Rotation * Math.PI / 180)
                                * Matrix.CreateScale(slice.Mirror == MirrorMode.Horizontal ? -1 : 1, slice.Mirror == MirrorMode.Vertical ? -1 : 1)
                                * Matrix.CreateTranslation(center.X, center.Y);
                            var target = slice.Rotation is 90 or 270
                                ? new Rect(center.X - rect.Height / 2, center.Y - rect.Width / 2, rect.Height, rect.Width) : rect;
                            using (context.PushTransform(transform)) context.DrawImage(image, crop, target);
                        }
                        if (project.Export.DirectionMarkers)
                            foreach (var box in DirectionMarker.Boxes(slice.Destination.Width, slice.Destination.Height, slice.Rotation, slice.Mirror))
                            {
                                var marker = box.Rect with { X = box.Rect.X + slice.Destination.X, Y = box.Rect.Y + slice.Destination.Y };
                                context.FillRectangle(box.Foreground ? new SolidColorBrush(Color.Parse("#FFE066")) : Brushes.Black, ToScreen(marker));
                            }
                    }
                }
            if (t.Scale >= 8)
            {
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), 1);
                var start = ToPixel(new(0, 0)); var end = ToPixel(new(Bounds.Width, Bounds.Height));
                for (var x = Math.Max(0, (int)start.X); x < Math.Min(t.Width, end.X + 1); x++) context.DrawLine(pen, new(t.Origin.X + x * t.Scale, 0), new(t.Origin.X + x * t.Scale, Bounds.Height));
                for (var y = Math.Max(0, (int)start.Y); y < Math.Min(t.Height, end.Y + 1); y++) context.DrawLine(pen, new(0, t.Origin.Y + y * t.Scale), new(Bounds.Width, t.Origin.Y + y * t.Scale));
            }
        }
        context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse("#384252")), 1), canvas);
        if (Project is { } p)
            for (var i = 0; i < p.Slices.Length; i++)
            {
                var slice = PreviewSlice(p.Slices[i]);
                var pixelRect = RectOf(slice); var rect = ToScreen(pixelRect);
                var selected = slice.Id == SelectedId;
                var valid = pixelRect.Fits(t.Width, t.Height);
                var brush = new SolidColorBrush(valid ? Colors[i % Colors.Length] : Avalonia.Media.Colors.Red);
                context.DrawRectangle(null, new Pen(brush, selected ? 2 : 1), rect);
                var text = new FormattedText($"{slice.Name}{(slice.Locked ? " · 🔒" : "")} · {pixelRect.Width}×{pixelRect.Height}", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 11, brush);
                context.FillRectangle(new SolidColorBrush(Color.Parse("#DE151A22")), new Rect(rect.X, rect.Y, Math.Min(text.Width + 10, Bounds.Width), 20));
                context.DrawText(text, new(rect.X + 5, rect.Y + 2));
                if (selected && !slice.Locked)
                {
                    if (!IsOutput || slice.AllowScaling)
                        foreach (var handle in Handles(rect)) context.FillRectangle(brush, new Rect(handle.X - 3, handle.Y - 3, 6, 6));
                    var guide = new Pen(new SolidColorBrush(Color.FromArgb(65, 133, 230, 196)), 1);
                    context.DrawLine(guide, new(rect.X, 0), new(rect.X, Bounds.Height));
                    context.DrawLine(guide, new(0, rect.Y), new(Bounds.Width, rect.Y));
                }
            }
        if (!IsOutput && Project is { } composition)
            foreach (var boundary in SliceGeometry.FindSharedBoundaries(composition.Slices.Select(PreviewSlice)))
            {
                var handle = BoundaryHandle(boundary);
                var brush = new SolidColorBrush(Color.Parse(_boundary?.First == boundary.First && _boundary.Second == boundary.Second ? "#FFD28A" : "#85E6C4"));
                if (boundary.Vertical)
                    context.DrawLine(new Pen(brush, 1.5), new(handle.Center.X, t.Origin.Y + boundary.Start * t.Scale), new(handle.Center.X, handle.Top));
                else
                    context.DrawLine(new Pen(brush, 1.5), new(t.Origin.X + boundary.Start * t.Scale, handle.Center.Y), new(handle.Left, handle.Center.Y));
                context.DrawRectangle(brush, null, handle, 2, 2);
            }
        var magneticPen = new Pen(new SolidColorBrush(Color.Parse("#FFC783")), 1);
        if (_snapGuideX is { } snapX) context.DrawLine(magneticPen, new(t.Origin.X + snapX * t.Scale, 0), new(t.Origin.X + snapX * t.Scale, Bounds.Height));
        if (_snapGuideY is { } snapY) context.DrawLine(magneticPen, new(0, t.Origin.Y + snapY * t.Scale), new(Bounds.Width, t.Origin.Y + snapY * t.Scale));
        if (_drawRect is { } drawing) context.DrawRectangle(new SolidColorBrush(Color.FromArgb(30, 133, 230, 196)), new Pen(Brushes.Aquamarine, 2), ToScreen(drawing));
        if (Preview is null)
        {
            var text = new FormattedText(L.T("Text0005"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 16, Brushes.SlateGray);
            context.DrawText(text, new(Math.Max(20, (Bounds.Width - text.Width) / 2), Math.Max(20, Bounds.Height / 2)));
        }
    }
    private static Point[] Corners(Rect r) => [r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft];
    private static Point[] Handles(Rect r) => [.. Corners(r), new(r.Left, r.Center.Y), new(r.Right, r.Center.Y), new(r.Center.X, r.Top), new(r.Center.X, r.Bottom)];
    private int HitHandle(Slice slice, Point point)
    {
        if (slice.Locked || IsOutput && !slice.AllowScaling) return -1;
        var handles = Handles(ToScreen(RectOf(slice)));
        for (var i = 0; i < handles.Length; i++) if (Math.Pow(handles[i].X - point.X, 2) + Math.Pow(handles[i].Y - point.Y, 2) <= 64) return i;
        return -1;
    }
    private Rect BoundaryHandle(SharedBoundary boundary)
    {
        var t = Transform();
        return boundary.Vertical ? new(t.Origin.X + boundary.Position * t.Scale - 3, t.Origin.Y + boundary.HandleEnd * t.Scale + 2, 6, 16)
            : new(t.Origin.X + boundary.HandleEnd * t.Scale + 2, t.Origin.Y + boundary.Position * t.Scale - 3, 16, 6);
    }
    private SharedBoundary? HitBoundary(Point point) => IsOutput || Project is null ? null
        : SliceGeometry.FindSharedBoundaries(Project.Slices).FirstOrDefault(x => BoundaryHandle(x).Inflate(4).Contains(point));
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e); Focus();
        var point = e.GetPosition(this); var properties = e.GetCurrentPoint(this).Properties;
        if (properties.IsMiddleButtonPressed) { _panning = true; _last = point; e.Pointer.Capture(this); e.Handled = true; return; }
        if (!properties.IsLeftButtonPressed || Project?.Source is null) return;
        _start = ToPixel(point); _corner = -1;
        var t = Transform();
        if (!DrawMode && HitBoundary(point) is { } boundary)
        {
            _boundary = boundary; _original = _editing = Project.Slices.First(x => x.Id == boundary.First);
            _partnerOriginal = _partnerEditing = Project.Slices.First(x => x.Id == boundary.Second);
            SliceSelected?.Invoke(boundary.First); e.Pointer.Capture(this); e.Handled = true; return;
        }
        if (e.ClickCount == 2) { Fit(); return; }
        if (!IsOutput && DrawMode)
        {
            _start = new(Math.Clamp(_start.X, 0, t.Width - 1), Math.Clamp(_start.Y, 0, t.Height - 1));
            _drawing = true; e.Pointer.Capture(this); e.Handled = true; return;
        }
        var selected = Project.Slices.FirstOrDefault(x => x.Id == SelectedId);
        var hit = selected is not null && HitHandle(selected, point) >= 0 ? selected
            : Project.Slices.Reverse().FirstOrDefault(x => ToScreen(RectOf(x)).Contains(point))
                ?? Project.Slices.Reverse().FirstOrDefault(x => ToScreen(RectOf(x)).Inflate(7).Contains(point));
        SliceSelected?.Invoke(hit?.Id);
        if (hit is null || hit.Locked || !hit.Source.Fits(Project.Source.Width, Project.Source.Height)) return;
        _corner = HitHandle(hit, point);
        _editing = _original = hit;
        e.Pointer.Capture(this); e.Handled = true;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var screen = e.GetPosition(this);
        if (_panning) { _pan += screen - _last; _last = screen; InvalidateVisual(); return; }
        var pixel = ToPixel(screen); var t = Transform();
        if (_drawing)
        {
            var x = Math.Clamp(Snap(Math.Min(_start.X, pixel.X)), 0, t.Width - 1);
            var y = Math.Clamp(Snap(Math.Min(_start.Y, pixel.Y)), 0, t.Height - 1);
            _drawRect = new(x, y, Math.Clamp(Snap(Math.Abs(pixel.X - _start.X)), 1, t.Width - x), Math.Clamp(Snap(Math.Abs(pixel.Y - _start.Y)), 1, t.Height - y));
            InvalidateVisual(); return;
        }
        if (_original is not { } original)
        {
            var hovered = HitBoundary(screen);
            Cursor = new Cursor(hovered is { Vertical: true } ? StandardCursorType.SizeWestEast : hovered is not null ? StandardCursorType.SizeNorthSouth : StandardCursorType.Arrow);
            return;
        }
        var r = RectOf(original); var dx = (int)Math.Round(pixel.X - _start.X); var dy = (int)Math.Round(pixel.Y - _start.Y);
        _snapGuideX = _snapGuideY = null;
        if (_boundary is { } boundary && _partnerOriginal is { } partner)
        {
            var position = Snap(boundary.Position + (boundary.Vertical ? dx : dy));
            var pair = SliceGeometry.MoveBoundary(original, partner, boundary.Vertical, position);
            _editing = pair[0]; _partnerEditing = pair[1]; InvalidateVisual(); return;
        }
        PixelRect updated;
        if (_corner < 0)
        {
            var x = SnapEdge(Snap(r.X + dx), r.Width, true); var y = SnapEdge(Snap(r.Y + dy), r.Height, false);
            if (!IsOutput) { x = Math.Clamp(x, 0, Math.Max(0, t.Width - r.Width)); y = Math.Clamp(y, 0, Math.Max(0, t.Height - r.Height)); }
            updated = r with { X = x, Y = y };
        }
        else
        {
            var left = _corner is 0 or 3 or 4 ? Math.Clamp(SnapResize(Snap(r.X + dx), true), 0, r.X + r.Width - 1) : r.X;
            var top = _corner is 0 or 1 or 6 ? Math.Clamp(SnapResize(Snap(r.Y + dy), false), 0, r.Y + r.Height - 1) : r.Y;
            var right = _corner is 1 or 2 or 5 ? Math.Clamp(SnapResize(Snap(r.X + r.Width + dx), true), r.X + 1, t.Width) : r.X + r.Width;
            var bottom = _corner is 2 or 3 or 7 ? Math.Clamp(SnapResize(Snap(r.Y + r.Height + dy), false), r.Y + 1, t.Height) : r.Y + r.Height;
            updated = new(left, top, right - left, bottom - top);
        }
        _editing = IsOutput ? original with { Destination = updated } : SliceGeometry.WithSource(original, updated);
        InvalidateVisual();
    }
    private int Snap(double value) => (int)Math.Round(value / Math.Max(1, SnapSize)) * Math.Max(1, SnapSize);
    private int SnapResize(int value, bool horizontal)
    {
        if (Project is null) return value;
        var t = Transform(); var edges = new List<int> { 0, horizontal ? t.Width : t.Height };
        foreach (var slice in Project.Slices.Where(x => x.Id != _original?.Id))
        {
            var r = RectOf(slice); edges.Add(horizontal ? r.X : r.Y); edges.Add(horizontal ? r.X + r.Width : r.Y + r.Height);
        }
        var snapped = SliceGeometry.SnapEdge(value, edges, 7 / t.Scale);
        if (edges.Contains(snapped)) { if (horizontal) _snapGuideX = snapped; else _snapGuideY = snapped; }
        return snapped;
    }
    private int SnapEdge(int value, int size, bool horizontal)
    {
        if (Project is null) return value;
        var t = Transform(); var edges = new List<int> { 0, horizontal ? t.Width : t.Height };
        foreach (var slice in Project.Slices.Where(x => x.Id != _original?.Id))
        {
            var r = RectOf(slice); edges.Add(horizontal ? r.X : r.Y); edges.Add(horizontal ? r.X + r.Width : r.Y + r.Height);
        }
        var best = value; var distance = 6 / t.Scale;
        foreach (var edge in edges)
            foreach (var candidate in new[] { edge, edge - size })
                if (Math.Abs(candidate - value) < distance) { distance = Math.Abs(candidate - value); best = candidate; }
        return best;
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var edited = _editing; var original = _original; var created = _drawRect;
        var partner = _partnerEditing; var partnerOriginal = _partnerOriginal;
        ResetGesture(); e.Pointer.Capture(null);
        if (edited is not null && partner is not null && (edited != original || partner != partnerOriginal)) SlicesEdited?.Invoke([edited, partner]);
        else if (edited is not null && edited != original) SliceEdited?.Invoke(edited);
        if (created is { } rect) RegionCreated?.Invoke(rect);
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); ResetGesture(); }
    private void ResetGesture()
    {
        _editing = _original = _partnerEditing = _partnerOriginal = null; _boundary = null;
        _snapGuideX = _snapGuideY = null; _drawing = _panning = false; _drawRect = null; InvalidateVisual();
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var screen = e.GetPosition(this); var pixel = ToPixel(screen);
        _zoom = Math.Clamp(_zoom * Math.Pow(1.2, e.Delta.Y), 0.1, 128);
        var after = Transform(); _pan += screen - new Point(after.Origin.X + pixel.X * after.Scale, after.Origin.Y + pixel.Y * after.Scale);
        InvalidateVisual(); e.Handled = true;
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape) { ResetGesture(); return; }
        var selected = Project?.Slices.FirstOrDefault(x => x.Id == SelectedId);
        if (selected is null || selected.Locked) return;
        var delta = e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 10 : 1;
        var dx = e.Key == Key.Left ? -delta : e.Key == Key.Right ? delta : 0;
        var dy = e.Key == Key.Up ? -delta : e.Key == Key.Down ? delta : 0;
        if (dx == 0 && dy == 0) return;
        var r = RectOf(selected); var next = r with { X = r.X + dx, Y = r.Y + dy };
        var t = Transform(); if (!IsOutput && !next.Fits(t.Width, t.Height)) return;
        SliceEdited?.Invoke(IsOutput ? selected with { Destination = next } : selected with { Source = next }); e.Handled = true;
    }
}
