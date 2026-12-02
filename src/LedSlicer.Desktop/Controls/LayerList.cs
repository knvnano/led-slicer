using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Avalonia.Animation;
using Avalonia.Media;
using Avalonia.Threading;

namespace LedSlicer.Desktop.Controls;

public sealed class LayerList : ItemsControl
{
    protected override Type StyleKeyOverride => typeof(ItemsControl);
    private (Guid Dragged, Guid Target, bool After)? _drop;
    private Canvas? _overlay;
    private Border? _ghost, _indicator, _caption;
    private SliceCard? _source;
    private Point _grabOffset;
    private double _sourceHeight;
    public LayerList()
    {
        ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 7 });
        ItemTemplate = new FuncDataTemplate<SliceCardViewModel>((item, _) => new SliceCard { DataContext = item });
    }
    internal bool BeginDrag(SliceCard source, Point grabOffset)
    {
        if (source.DataContext is not SliceCardViewModel { Locked: false } model) return false;
        _overlay = (TopLevel.GetTopLevel(this) as Window)?.FindControl<Canvas>("LayerDragOverlay");
        if (_overlay is null) return false;
        _source = source; _sourceHeight = source.Height; _grabOffset = grabOffset;
        _ghost = new Border { Name = "LayerDragGhost", Width = source.Bounds.Width, Height = source.Bounds.Height,
            CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.Parse("#191E27")),
            BoxShadow = BoxShadows.Parse("0 14 30 0 #99000000"),
            BorderBrush = new SolidColorBrush(Color.Parse("#FF9D42")), BorderThickness = new Thickness(1),
            IsHitTestVisible = false, ZIndex = 1,
            Child = new SliceCard { DataContext = model, IsHitTestVisible = false } };
        var origin = source.TranslatePoint(default, _overlay) ?? default;
        Canvas.SetLeft(_ghost, origin.X); Canvas.SetTop(_ghost, origin.Y);
        _indicator = new Border { Name = "LayerInsertionIndicator", Height = 3, Width = Math.Max(1, source.Bounds.Width - 4),
            CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(Color.Parse("#FF9D42")),
            BoxShadow = BoxShadows.Parse("0 0 6 0 #99FF9D42"), IsHitTestVisible = false, IsVisible = false, ZIndex = 2 };
        _caption = new Border { Name = "LayerInsertionCaption", Width = 140, CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 4),
            Background = new SolidColorBrush(Color.Parse("#39281B")), BorderBrush = new SolidColorBrush(Color.Parse("#FF9D42")), BorderThickness = new Thickness(1),
            IsHitTestVisible = false, IsVisible = false, ZIndex = 3,
            Child = new TextBlock { FontSize = 11, Foreground = new SolidColorBrush(Color.Parse("#FFD2A5")), TextTrimming = TextTrimming.CharacterEllipsis } };
        _overlay.Children.Add(_ghost); _overlay.Children.Add(_indicator); _overlay.Children.Add(_caption);
        source.Opacity = 0; source.Height = 0;
        this.UpdateLayout();
        if (DataContext is MainWindowViewModel { Animations: true })
        {
            var scale = new ScaleTransform(1, 1) { Transitions = new Transitions
                { new DoubleTransition { Property = ScaleTransform.ScaleXProperty, Duration = TimeSpan.FromMilliseconds(100) },
                    new DoubleTransition { Property = ScaleTransform.ScaleYProperty, Duration = TimeSpan.FromMilliseconds(100) } } };
            _ghost.RenderTransformOrigin = RelativePoint.Center; _ghost.RenderTransform = scale;
            scale.ScaleX = scale.ScaleY = 1.02;
            _indicator.Transitions = new Transitions { new DoubleTransition { Property = Canvas.TopProperty, Duration = TimeSpan.FromMilliseconds(85) } };
        }
        return true;
    }
    public void CenterCard(Guid id)
    {
        if (_source is not null) return;
        var card = this.GetVisualDescendants().OfType<SliceCard>().FirstOrDefault(x => x.DataContext is SliceCardViewModel model && model.Id == id);
        var scroll = this.FindAncestorOfType<ScrollViewer>();
        if (card is null || scroll is null || card.TranslatePoint(default, scroll) is not { } point) return;
        var offset = scroll.Offset.Y + point.Y + card.Bounds.Height / 2 - scroll.Viewport.Height / 2;
        scroll.Offset = new Vector(scroll.Offset.X, Math.Clamp(offset, 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));
    }
    internal void UpdateDrag(Guid dragged, Point point)
    {
        _drop = null;
        if (_overlay is null || _ghost is null || _indicator is null) return;
        var pointer = this.TranslatePoint(point, _overlay) ?? default;
        Canvas.SetLeft(_ghost, pointer.X - _grabOffset.X); Canvas.SetTop(_ghost, pointer.Y - _grabOffset.Y);
        if (point.X < -24 || point.X > Bounds.Width + 24) { _indicator.IsVisible = false; if (_caption is not null) _caption.IsVisible = false; return; }
        var cards = this.GetVisualDescendants().OfType<SliceCard>().ToArray();
        var target = cards.Where(x => (x.DataContext as SliceCardViewModel)?.Id != dragged)
            .Select(x => (Card: x, Top: x.TranslatePoint(default, this)?.Y ?? 0))
            .OrderBy(x => Math.Abs(point.Y - (x.Top + x.Card.Bounds.Height / 2))).FirstOrDefault();
        if (target.Card?.DataContext is not SliceCardViewModel model) { _indicator.IsVisible = false; return; }
        var after = point.Y >= target.Top + target.Card.Bounds.Height / 2;
        var insertionPoint = this.TranslatePoint(new Point(2, target.Top + (after ? target.Card.Bounds.Height + 3.5 : -3.5)), _overlay) ?? default;
        var transitions = _indicator.Transitions;
        if (!_indicator.IsVisible) _indicator.Transitions = null;
        Canvas.SetLeft(_indicator, insertionPoint.X); Canvas.SetTop(_indicator, insertionPoint.Y - 1.5);
        _indicator.Transitions = transitions;
        if (_caption?.Child is TextBlock caption)
        {
            var ordered = cards.Where(x => (x.DataContext as SliceCardViewModel)?.Id != dragged).OrderBy(x => x.TranslatePoint(default, this)?.Y ?? 0).ToArray();
            var index = Array.IndexOf(ordered, target.Card);
            var previous = after ? model : index > 0 ? ordered[index - 1].DataContext as SliceCardViewModel : null;
            var next = !after ? model : index + 1 < ordered.Length ? ordered[index + 1].DataContext as SliceCardViewModel : null;
            caption.Text = previous is null ? L.F("Text0002", next?.Name) : next is null ? L.F("Text0003", previous.Name) : L.F("Text0004", previous.Name, next.Name);
            Canvas.SetLeft(_caption, insertionPoint.X - 146); Canvas.SetTop(_caption, insertionPoint.Y - 13); _caption.IsVisible = true;
        }
        _indicator.IsVisible = true; _drop = (dragged, model.Id, after);
    }
    internal void FinishDrag(bool commit)
    {
        var drop = _drop; _drop = null;
        var source = _source; var ghost = _ghost; var indicator = _indicator; var overlay = _overlay; var caption = _caption;
        var sourceModel = source?.DataContext;
        _source = null; _ghost = _indicator = _caption = null; _overlay = null;
        if (indicator is not null) overlay?.Children.Remove(indicator);
        if (caption is not null) overlay?.Children.Remove(caption);
        if (source is not null) { source.Height = _sourceHeight; source.Opacity = 1; }
        if (commit && drop is { } move && DataContext is MainWindowViewModel vm) vm.MoveSlice(move.Dragged, move.Target, move.After);
        if (ghost is null || overlay is null) return;
        ghost.Classes.Add("settling");
        if (DataContext is not MainWindowViewModel { Animations: true }) { overlay.Children.Remove(ghost); return; }
        // Commit once, then settle the detached card over its new position.
        Dispatcher.UIThread.Post(() =>
        {
            this.UpdateLayout();
            var target = this.GetVisualDescendants().OfType<SliceCard>().FirstOrDefault(x => ReferenceEquals(x.DataContext, sourceModel));
            ghost.Transitions = new Transitions
            {
                new DoubleTransition { Property = Canvas.LeftProperty, Duration = TimeSpan.FromMilliseconds(140) },
                new DoubleTransition { Property = Canvas.TopProperty, Duration = TimeSpan.FromMilliseconds(140) },
                new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(140) }
            };
            if (target?.TranslatePoint(default, overlay) is { } position) { Canvas.SetLeft(ghost, position.X); Canvas.SetTop(ghost, position.Y); }
            ghost.RenderTransform = null; ghost.Opacity = 0;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(170) };
            timer.Tick += (_, _) => { timer.Stop(); overlay.Children.Remove(ghost); ghost.Child = null; }; timer.Start();
        }, DispatcherPriority.Loaded);
    }
}
