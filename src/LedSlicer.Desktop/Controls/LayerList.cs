using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace LedSlicer.Desktop.Controls;

public sealed class LayerList : ItemsControl
{
    protected override Type StyleKeyOverride => typeof(ItemsControl);
    private (Guid Dragged, Guid Target, bool After)? _drop;
    public LayerList()
    {
        ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 7 });
        ItemTemplate = new FuncDataTemplate<SliceCardViewModel>((item, _) => new SliceCard { DataContext = item });
    }
    internal void UpdateDrag(Guid dragged, Point point)
    {
        _drop = null;
        var cards = this.GetVisualDescendants().OfType<SliceCard>().ToArray();
        foreach (var card in cards) card.MarkDrop(false, false);
        var target = cards.Where(x => (x.DataContext as SliceCardViewModel)?.Id != dragged)
            .Select(x => (Card: x, Top: x.TranslatePoint(default, this)?.Y ?? 0))
            .OrderBy(x => Math.Abs(point.Y - (x.Top + x.Card.Bounds.Height / 2))).FirstOrDefault();
        if (target.Card?.DataContext is not SliceCardViewModel model) return;
        var after = point.Y >= target.Top + target.Card.Bounds.Height / 2;
        target.Card.MarkDrop(!after, after); _drop = (dragged, model.Id, after);
    }
    internal void FinishDrag(bool commit)
    {
        var drop = _drop; _drop = null;
        foreach (var card in this.GetVisualDescendants().OfType<SliceCard>()) card.MarkDrop(false, false);
        if (commit && drop is { } move && DataContext is MainWindowViewModel vm) vm.MoveSlice(move.Dragged, move.Target, move.After);
    }
}
