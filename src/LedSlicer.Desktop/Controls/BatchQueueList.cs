using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace LedSlicer.Desktop.Controls;

public sealed class BatchQueueList : ListBox
{
    public BatchQueueList() => AddHandler(PointerPressedEvent, BeginDrag, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    protected override Type StyleKeyOverride => typeof(ListBox);
    private BatchJobViewModel? _dragged, _target;
    private ListBoxItem? _container;
    private Canvas? _overlay;
    private Border? _indicator;
    private IPointer? _pointer;
    private Point _start;
    private bool _moving, _after;
    private double _line;
    private void BeginDrag(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel { CanEditBatch: true } || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        if (e.Source is not Visual source || source.GetSelfAndVisualAncestors().Any(x => x is Button or TextBox)) return;
        var item = source.GetSelfAndVisualAncestors().OfType<ListBoxItem>().FirstOrDefault();
        if (item?.DataContext is not BatchJobViewModel row) return;
        _dragged = row; _container = item; _start = e.GetPosition(this);
        _pointer = e.Pointer; Focus();
        e.Pointer.Capture(this); e.Handled = true;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragged is null || DataContext is not MainWindowViewModel { CanEditBatch: true }) return;
        var point = e.GetPosition(this);
        if (!_moving && Math.Abs(point.Y - _start.Y) + Math.Abs(point.X - _start.X) < 5) return;
        _moving = true; if (_container is not null) _container.Opacity = .45;
        var rows = this.GetVisualDescendants().OfType<ListBoxItem>().Where(x => x.DataContext is BatchJobViewModel)
            .Select(x => (Item: x, Point: x.TranslatePoint(default, this))).Where(x => x.Point is not null).OrderBy(x => x.Point!.Value.Y).ToArray();
        if (rows.Length == 0) return;
        var target = rows.FirstOrDefault(x => point.Y < x.Point!.Value.Y + x.Item.Bounds.Height);
        if (target.Item is null) target = rows[^1];
        _target = (BatchJobViewModel)target.Item.DataContext!;
        _after = point.Y >= target.Point!.Value.Y + target.Item.Bounds.Height / 2;
        _line = _after ? target.Point.Value.Y + target.Item.Bounds.Height : target.Point.Value.Y;
        _overlay ??= (TopLevel.GetTopLevel(this) as Window)?.FindControl<Canvas>("LayerDragOverlay");
        if (_overlay is not null)
        {
            if (_indicator is null)
            {
                _indicator = new Border { Name = "BatchInsertionIndicator", Height = 3, Background = Brush.Parse("#FF9D42"), IsHitTestVisible = false };
                _overlay.Children.Add(_indicator);
            }
            var origin = this.TranslatePoint(new Point(4, Math.Clamp(_line, 1.5, Math.Max(1.5, Bounds.Height - 1.5))), _overlay) ?? default;
            _indicator.Width = Math.Max(1, Bounds.Width - 8);
            Canvas.SetLeft(_indicator, origin.X); Canvas.SetTop(_indicator, origin.Y - 1.5);
        }
        var scroll = this.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (scroll is not null && (point.Y < 20 || point.Y > Bounds.Height - 20))
            scroll.Offset = new Vector(scroll.Offset.X, Math.Clamp(scroll.Offset.Y + (point.Y < 20 ? -12 : 12), 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));
        InvalidateVisual(); e.Handled = true;
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var source = _dragged; var target = _target; var after = _after; var moving = _moving;
        ResetDrag(); e.Pointer.Capture(null);
        if (moving && source is not null && target is not null && DataContext is MainWindowViewModel vm) vm.MoveBatchJob(source.Id, target.Id, after);
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); ResetDrag(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.Key == Key.Escape) { var pointer = _pointer; ResetDrag(); pointer?.Capture(null); e.Handled = true; } else base.OnKeyDown(e); }
    private void ResetDrag()
    {
        if (_container is not null) _container.Opacity = 1;
        if (_indicator is not null) _overlay?.Children.Remove(_indicator);
        _indicator = null; _overlay = null; _pointer = null; _container = null;
        _dragged = _target = null; _moving = false; InvalidateVisual();
    }
}
