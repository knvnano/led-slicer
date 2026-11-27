using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace LedSlicer.Desktop.Controls;

public sealed class CompactNumberBox : NumericUpDown
{
    protected override Type StyleKeyOverride => typeof(CompactNumberBox);
    private decimal _wheelRemainder;
    public event EventHandler? Committed;
    public CompactNumberBox()
    {
        ShowButtonSpinner = false; ClipValueToMinMax = true; FormatString = "0";
        Increment = 4; Height = 26; MinHeight = 26; FontSize = 11; Padding = new Thickness(6, 2);
        VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center;
        AddHandler(PointerWheelChangedEvent, WheelChanged, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, CommitKey, RoutingStrategies.Tunnel);
    }
    public void CommitInput()
    {
        if (decimal.TryParse(Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var value))
            SetCurrentValue(ValueProperty, Math.Clamp(decimal.Truncate(value), Minimum, Maximum));
        Text = (Value ?? Minimum).ToString("0", CultureInfo.CurrentCulture);
        Committed?.Invoke(this, EventArgs.Empty);
    }
    private void CommitKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        CommitInput(); e.Handled = true;
    }
    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        // Defer until the inner TextBox has finished updating NumericUpDown.Value.
        Dispatcher.UIThread.Post(CommitInput, DispatcherPriority.Input);
    }
    private void WheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (IsReadOnly || !IsEffectivelyEnabled || e.Delta.Y == 0) return;
        var step = Increment * (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 2 : 1)
            / (e.KeyModifiers.HasFlag(KeyModifiers.Control) ? 4 : 1);
        _wheelRemainder += (decimal)e.Delta.Y * step;
        var change = decimal.Truncate(_wheelRemainder); _wheelRemainder -= change;
        if (change != 0)
        {
            var next = Math.Clamp((Value ?? Minimum) + change, Minimum, Maximum);
            SetCurrentValue(ValueProperty, next);
            Text = next.ToString("0", CultureInfo.CurrentCulture);
            Committed?.Invoke(this, EventArgs.Empty);
        }
        e.Handled = true;
    }
}
