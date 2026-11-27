using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace LedSlicer.Desktop.Controls;

public partial class SliceCard : UserControl
{
    private Point? _dragStart;
    private bool _dragging;
    private LayerList? _list;
    public SliceCard()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, Pressed, RoutingStrategies.Tunnel);
        PointerMoved += Moved; PointerReleased += Released;
        PointerCaptureLost += (_, _) => FinishDrag(false);
    }
    private SliceCardViewModel? Model => DataContext as SliceCardViewModel;
    private void NumberFinished(object? sender, EventArgs e) => Model?.Commit();
    private void NameFinished(object? sender, FocusChangedEventArgs e) => Model?.Commit();
    private void NameKeyDown(object? sender, KeyEventArgs e) { if (e.Key == Key.Enter) { Model?.Commit(); e.Handled = true; } }
    private void Pressed(object? sender, PointerPressedEventArgs e)
    {
        if (Model is not { } model || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        model.SelectCommand.Execute(null);
        var source = e.Source as Control;
        if (source is not null && source.GetSelfAndVisualAncestors().Any(x => x is TextBox or Button or NumericUpDown or CheckBox)) return;
        _list = this.FindAncestorOfType<LayerList>();
        if (_list is null) return;
        _dragStart = e.GetPosition(_list); e.Pointer.Capture(this); e.Handled = true;
    }
    private void Moved(object? sender, PointerEventArgs e)
    {
        if (_dragStart is not { } start || _list is null || Model is not { } model) return;
        var point = e.GetPosition(_list);
        if (!_dragging && Math.Abs(point.Y - start.Y) + Math.Abs(point.X - start.X) < 5) return;
        _dragging = true; Opacity = 0.55;
        _list.UpdateDrag(model.Id, point); e.Handled = true;
    }
    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        FinishDrag(true); e.Pointer.Capture(null);
    }
    private void FinishDrag(bool commit)
    {
        if (_dragging) _list?.FinishDrag(commit);
        _dragStart = null; _dragging = false; Opacity = 1; _list = null;
    }
    internal void MarkDrop(bool before, bool after) { Frame.Classes.Set("dropBefore", before); Frame.Classes.Set("dropAfter", after); }
}
