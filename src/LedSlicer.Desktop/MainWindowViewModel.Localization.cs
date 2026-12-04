using CommunityToolkit.Mvvm.Input;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    public bool IsRussian => L.Instance.Language == "ru";
    public bool IsEnglish => L.Instance.Language == "en";
    private readonly SemaphoreSlim _languageSave = new(1, 1);
    [RelayCommand] private Task RussianAsync() => ChangeLanguageAsync("ru");
    [RelayCommand] private Task EnglishAsync() => ChangeLanguageAsync("en");
    public async Task ChangeLanguageAsync(string language)
    {
        L.Instance.SetLanguage(language);
        OnPropertyChanged(nameof(IsRussian)); OnPropertyChanged(nameof(IsEnglish));
        await _languageSave.WaitAsync();
        try { await Settings.SaveAsync(Settings.Current with { Language = L.Instance.Language }); }
        catch (Exception ex) { log.Write("WARN", "Could not save interface language.", ex); }
        finally { _languageSave.Release(); }
    }
    private void LanguageChanged()
    {
        if (_disposed) return;
        var profile = ProfileIndex; var audio = AudioIndex; var level = LogLevelIndex;
        var batchProfile = BatchProfileIndex;
        var exportMode = ExportModeIndex;
        Status = L.Instance.Translate(Status); ExportStatus = L.Instance.Translate(ExportStatus);
        SettingsStatus = L.Instance.Translate(SettingsStatus); ToolsInfo = L.Instance.Translate(ToolsInfo);
        ErrorMessage = L.Instance.Translate(ErrorMessage); GpuLoadDescription = L.Instance.Translate(GpuLoadDescription);
        CpuLoadLabel = L.Instance.Translate(CpuLoadLabel); GpuLoadLabel = L.Instance.Translate(GpuLoadLabel);
        SourceInfo = Project.Source is { } source ? $"{Path.GetFileName(source.Path)} · {source.Width} × {source.Height} · {(source.IsImage ? L.T("Text0025") : L.F("Text0026", source.DurationSeconds))}" : L.T("Text0023");
        OnPropertyChanged((string?)null);
        foreach (var layer in Layers) layer.RefreshLocalization();
        foreach (var row in BatchJobs) row.Refresh();
        ExportModeIndex = exportMode;
        ProfileIndex = profile; AudioIndex = audio; LogLevelIndex = level;
        BatchProfileIndex = batchProfile;
    }
}
