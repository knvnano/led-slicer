using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LedSlicer.Domain;

public sealed class Localizer : INotifyPropertyChanged
{
    public static Localizer Instance { get; } = new();
    private readonly Dictionary<string, string> _ru = Read("ru");
    private readonly Dictionary<string, string> _en = Read("en");
    public string Language { get; private set; } = "ru";
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Changed;
    public string this[string key] => (Language == "en" ? _en : _ru).GetValueOrDefault(key, _ru.GetValueOrDefault(key, key));
    public static string T(string key) => Instance[key];
    public static string F(string key, params object?[] values) => string.Format(CultureInfo.GetCultureInfo(Instance.Language), T(key), values);
    public void SetLanguage(string language)
    {
        language = language == "en" ? "en" : "ru";
        if (Language == language) return;
        Language = language;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        Changed?.Invoke();
    }
    public string Translate(string value)
    {
        var target = Language == "en" ? _en : _ru;
        foreach (var source in new[] { _ru, _en })
        {
            foreach (var pair in source)
                if (pair.Value == value) return target.GetValueOrDefault(pair.Key, value);
            foreach (var pair in source.Where(x => x.Value.Contains("{0")))
            {
                var ids = new List<string>();
                var pattern = "^"; var cursor = 0;
                foreach (Match placeholder in Regex.Matches(pair.Value, @"\{(\d+)(?:[^}]*)\}"))
                {
                    pattern += Regex.Escape(pair.Value[cursor..placeholder.Index]) + "(.*?)";
                    ids.Add(placeholder.Groups[1].Value); cursor = placeholder.Index + placeholder.Length;
                }
                pattern += Regex.Escape(pair.Value[cursor..]) + "$";
                var match = Regex.Match(value, pattern, RegexOptions.Singleline);
                if (!match.Success) continue;
                return Regex.Replace(target.GetValueOrDefault(pair.Key, pair.Value), @"\{(\d+)(?:[^}]*)\}", p =>
                {
                    var index = ids.IndexOf(p.Groups[1].Value);
                    return index >= 0 ? match.Groups[index + 1].Value : p.Value;
                });
            }
        }
        return value;
    }
    private static Dictionary<string, string> Read(string language)
    {
        using var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"LedSlicer.Domain.Localization.{language}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}
