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
    private Point _grabOffset;
    private IPointer? _pointer;
    public SliceCard()
    {
        InitializeComponent();
        Focusable = true;
        AddHandler(PointerPressedEvent, Pressed, RoutingStrategies.Tunnel);
        PointerMoved += Moved; PointerReleased += Released;
        PointerCaptureLost += (_, _) => FinishDrag(false);
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || _dragStart is null) return;
            var pointer = _pointer; FinishDrag(false); pointer?.Capture(null); e.Handled = true;
        };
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
        Focus(); _grabOffset = e.GetPosition(this); _pointer = e.Pointer;
        _dragStart = e.GetPosition(_list); e.Pointer.Capture(this); e.Handled = true;
    }
    private void Moved(object? sender, PointerEventArgs e)
    {
        if (_dragStart is not { } start || _list is null || Model is not { } model) return;
        var point = e.GetPosition(_list);
        if (!_dragging && Math.Abs(point.Y - start.Y) + Math.Abs(point.X - start.X) < 5) return;
        if (!_dragging)
        {
            if (!_list.BeginDrag(this, _grabOffset)) return;
            _dragging = true;
        }
        _list.UpdateDrag(model.Id, point); e.Handled = true;
    }
    private void Released(object? sender, PointerReleasedEventArgs e)
    {
        FinishDrag(true); e.Pointer.Capture(null);
    }
    private void FinishDrag(bool commit)
    {
        var list = _list; var dragging = _dragging;
        _dragStart = null; _dragging = false; _list = null; _pointer = null;
        if (dragging) list?.FinishDrag(commit);
        Opacity = 1;
    }
}
