using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace LedSlicer.Desktop.Controls;

public sealed class LoadChart : Control
{
    public static readonly StyledProperty<double?[]> SamplesProperty = AvaloniaProperty.Register<LoadChart, double?[]>(nameof(Samples), []);
    public static readonly StyledProperty<Color> LineColorProperty = AvaloniaProperty.Register<LoadChart, Color>(nameof(LineColor), Color.Parse("#85E6C4"));
    public double?[] Samples { get => GetValue(SamplesProperty); set => SetValue(SamplesProperty, value); }
    public Color LineColor { get => GetValue(LineColorProperty); set => SetValue(LineColorProperty, value); }
    static LoadChart() => AffectsRender<LoadChart>(SamplesProperty, LineColorProperty);
    public LoadChart() { Height = 90; ClipToBounds = true; }
    public override void Render(DrawingContext context)
    {
        var area = new Rect(0, 0, Bounds.Width, Bounds.Height);
        context.FillRectangle(new SolidColorBrush(Color.Parse("#10151D")), area);
        var grid = new Pen(new SolidColorBrush(Color.Parse("#2A3341")), 1);
        for (var i = 0; i <= 4; i++) context.DrawLine(grid, new(0, i * Bounds.Height / 4), new(Bounds.Width, i * Bounds.Height / 4));
        for (var i = 1; i < 6; i++) context.DrawLine(grid, new(i * Bounds.Width / 6, 0), new(i * Bounds.Width / 6, Bounds.Height));
        var pen = new Pen(new SolidColorBrush(LineColor), 2); Point? previous = null;
        var samples = Samples.TakeLast(60).ToArray();
        for (var i = 0; i < samples.Length; i++)
        {
            if (samples[i] is not { } value || !double.IsFinite(value)) { previous = null; continue; }
            var point = new Point((60 - samples.Length + i) * Math.Max(0, Bounds.Width - 2) / 59 + 1, 1 + (1 - Math.Clamp(value, 0, 100) / 100) * Math.Max(0, Bounds.Height - 2));
            if (previous is { } last) context.DrawLine(pen, last, point);
            context.DrawEllipse(new SolidColorBrush(LineColor), null, point, 1.5, 1.5); previous = point;
        }
        var label = new FormattedText("100%", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 9, Brushes.SlateGray);
        context.DrawText(label, new(5, 3));
    }
}
