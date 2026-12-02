using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace LedSlicer.Desktop.Localization;

public sealed class Loc : MarkupExtension
{
    public string Key { get; set; } = "";
    public Loc() { }
    public Loc(string key) => Key = key;
    public override object ProvideValue(IServiceProvider serviceProvider) => new Binding($"[{Key}]") { Source = L.Instance, Mode = BindingMode.OneWay };
}
