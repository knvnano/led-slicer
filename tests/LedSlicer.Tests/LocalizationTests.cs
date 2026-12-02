using System.Text.Json;
using LedSlicer.Domain;
using Xunit;

namespace LedSlicer.Tests;

public class LocalizationTests
{
    [Fact] public void CatalogsAreCompleteAndFormatPlaceholdersMatch()
    {
        using var ruStream = typeof(Localizer).Assembly.GetManifestResourceStream("LedSlicer.Domain.Localization.ru.json")!;
        using var enStream = typeof(Localizer).Assembly.GetManifestResourceStream("LedSlicer.Domain.Localization.en.json")!;
        var ru = JsonSerializer.Deserialize<Dictionary<string, string>>(ruStream)!;
        var en = JsonSerializer.Deserialize<Dictionary<string, string>>(enStream)!;
        Assert.Equal(ru.Keys.Order(), en.Keys.Order());
        foreach (var key in ru.Keys)
        {
            Assert.False(string.IsNullOrWhiteSpace(en[key]));
            static string[] Fields(string text) => System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+(?:[^}]*)\}").Select(m => m.Value).Order().ToArray();
            Assert.Equal(Fields(ru[key]), Fields(en[key]));
        }
    }
}
