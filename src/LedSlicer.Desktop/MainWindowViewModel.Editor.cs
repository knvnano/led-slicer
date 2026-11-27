using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Domain;
using System.Collections.ObjectModel;

namespace LedSlicer.Desktop;

public partial class MainWindowViewModel
{
    public ObservableCollection<SliceCardViewModel> Layers { get; } = [];
    [ObservableProperty] private SlicerProject _project = new();
    [ObservableProperty] private Slice? _selectedSlice;
    [ObservableProperty] private bool _drawMode;
    [ObservableProperty] private int _canvasWidth = 1920;
    [ObservableProperty] private int _canvasHeight = 1080;
    [ObservableProperty] private int _splitCount = 3;
    public Guid? SelectedId => SelectedSlice?.Id;
    public bool HasSource => Project.Source is not null;
    public bool CanAddLayer => HasSource && Project.Slices.Length < 128;
    public string ValidationText => HasSource ? string.Join("\n", Project.Validate()) : "";
    public string CanvasInfo => $"{Project.CanvasWidth} × {Project.CanvasHeight} · {Project.Slices.Length} фрагм.";
    public void Initialize()
    {
        InitializePlayback();
        Session.Changed += RefreshProject; RefreshProject();
        InitializeSettings(); log.Added += LogAdded; RefreshLogs();
    }
    private void RefreshProject()
    {
        var id = SelectedSlice?.Id; Project = Session.Current;
        SelectedSlice = Project.Slices.FirstOrDefault(x => x.Id == id) ?? Project.Slices.FirstOrDefault();
        SynchronizeLayers();
        CanvasWidth = Project.CanvasWidth; CanvasHeight = Project.CanvasHeight;
        OnPropertyChanged(nameof(ValidationText)); OnPropertyChanged(nameof(CanvasInfo));
        OnPropertyChanged(nameof(SelectedId));
        OnPropertyChanged(nameof(HasSource)); OnPropertyChanged(nameof(CanAddLayer)); AddSliceCommand.NotifyCanExecuteChanged();
    }
    partial void OnSelectedSliceChanged(Slice? value)
    {
        OnPropertyChanged(nameof(SelectedId));
        foreach (var card in Layers) card.IsSelected = card.Id == value?.Id;
    }
    public void SelectSlice(Guid? id) => SelectedSlice = Project.Slices.FirstOrDefault(x => x.Id == id);
    public void EditSlice(Slice slice)
    {
        TryEditSlices([slice]);
    }
    public void EditSlices(Slice[] slices) => TryEditSlices(slices);
    public bool TryEditSlices(Slice[] slices)
    {
        foreach (var slice in slices)
        {
            var previous = Project.Slices.FirstOrDefault(x => x.Id == slice.Id);
            if (previous is null) return false;
            if (previous.Locked && slice with { Locked = previous.Locked } != previous)
            { Status = "Сначала разблокируйте слой."; return false; }
            if (slice.Source.Width < 1 || slice.Source.Height < 1 || slice.Destination.Width < 1 || slice.Destination.Height < 1
                || Project.Source is { } source && !slice.Source.Fits(source.Width, source.Height))
            { Status = "Область вырезания должна находиться внутри исходника; размеры должны быть положительными."; return false; }
        }
        var updates = slices.ToDictionary(x => x.Id);
        var next = Project.Slices.Select(x => updates.GetValueOrDefault(x.Id, x)).ToArray();
        if (!next.SequenceEqual(Project.Slices)) Session.Apply(Project with { Slices = next });
        return true;
    }
    private void SynchronizeLayers()
    {
        var ids = Project.Slices.Select(x => x.Id).ToHashSet();
        for (var i = Layers.Count - 1; i >= 0; i--) if (!ids.Contains(Layers[i].Id)) Layers.RemoveAt(i);
        for (var i = 0; i < Project.Slices.Length; i++)
        {
            var slice = Project.Slices[i];
            var card = Layers.FirstOrDefault(x => x.Id == slice.Id);
            if (card is null) { card = new(this, slice); Layers.Insert(i, card); }
            else { var index = Layers.IndexOf(card); if (index != i) Layers.Move(index, i); card.Update(slice); }
            card.IsSelected = card.Id == SelectedId;
        }
    }
    public void MoveSlice(Guid dragged, Guid target, bool after)
    {
        if (dragged == target || Project.Slices.FirstOrDefault(x => x.Id == dragged) is not { Locked: false } slice) return;
        var items = Project.Slices.Where(x => x.Id != dragged).ToList();
        var index = items.FindIndex(x => x.Id == target); if (index < 0) return;
        items.Insert(index + (after ? 1 : 0), slice);
        if (!items.SequenceEqual(Project.Slices)) Session.Apply(Project with { Slices = items.ToArray() });
    }
    public void CreateSlice(PixelRect rect)
    {
        if (Project.Slices.Length >= 128 || Project.Source is null) return;
        var slice = Slice.Create($"Фрагмент {Project.Slices.Length + 1}", rect, 0, 0);
        Session.Apply(Project with { Slices = [.. Project.Slices, slice] }); SelectSlice(slice.Id); DrawMode = false;
    }
    [RelayCommand(CanExecute = nameof(CanAddLayer))] private void AddSlice()
    {
        if (Project.Source is not { } source) { Status = "Сначала откройте исходник."; return; }
        CreateSlice(new(0, 0, Math.Max(1, source.Width / 3), source.Height));
    }
    [RelayCommand] private void ApplyCanvas()
    {
        if (CanvasWidth is < 1 or > 32768 || CanvasHeight is < 1 or > 32768 || (long)CanvasWidth * CanvasHeight > 100_000_000)
        { Status = "Некорректный размер холста: до 32768 px по стороне и до 100 Мп."; return; }
        if (Project.CanvasWidth != CanvasWidth || Project.CanvasHeight != CanvasHeight)
            Session.Apply(Project with { CanvasWidth = CanvasWidth, CanvasHeight = CanvasHeight });
    }
    [RelayCommand] private void EqualSplit()
    {
        if (Project.Source is not { } source || SplitCount < 1 || SplitCount > Math.Min(128, source.Width)) return;
        if ((long)source.Height * SplitCount > 32768) { Status = "Слишком высокая раскладка: уменьшите число частей."; return; }
        var slices = new List<Slice>(); var x = 0;
        for (var i = 0; i < SplitCount; i++)
        {
            var width = source.Width / SplitCount + (i < source.Width % SplitCount ? 1 : 0);
            slices.Add(Slice.Create($"{i + 1}", new(x, 0, width, source.Height), 0, i * source.Height)); x += width;
        }
        Session.Apply(Project with { CanvasWidth = slices.Max(x => x.Source.Width), CanvasHeight = source.Height * SplitCount, Slices = slices.ToArray() });
    }
    [RelayCommand] private void LedPreset()
    {
        if (Project.Source is not { Width: 5616, Height: 468 }) { Status = "Пресет рассчитан на исходник 5616 × 468. Автомасштабирование отключено."; return; }
        Session.Apply(SlicerProject.LedPreset(Project.Source) with { Export = Project.Export });
    }
    [RelayCommand] private void DeleteSlice()
    {
        if (SelectedSlice is not { Locked: false } slice) return;
        Session.Apply(Project with { Slices = Project.Slices.Where(x => x.Id != slice.Id).ToArray() });
    }
    [RelayCommand] private void DuplicateSlice()
    {
        if (SelectedSlice is not { } slice || Project.Slices.Length >= 128) return;
        var copy = slice with { Id = Guid.NewGuid(), Name = slice.Name + " копия", Locked = false };
        Session.Apply(Project with { Slices = [.. Project.Slices, copy] }); SelectSlice(copy.Id);
    }
    [RelayCommand] private void Undo() => Session.Undo();
    [RelayCommand] private void Redo() => Session.Redo();
    public async Task LoadProjectAsync(string path)
    {
        PausePlayback();
        var project = await store.LoadAsync(path);
        if (project.Source is { } source)
        {
            if (!File.Exists(source.Path))
            {
                var old = PreviewBitmap; PreviewBitmap = null; old?.Dispose();
                Session.Reset(project); UpdateTimeline(); SourceInfo = "Исходник не найден: " + source.Path;
                ProfileIndex = (int)project.Export.Profile; Quality = project.Export.Quality;
                OutputFps = project.Export.FramesPerSecond; AudioIndex = (int)project.Export.Audio;
                Status = "Проект открыт. Нажмите «Найти исходник», чтобы восстановить связь.";
                return;
            }
            var actual = await probe.ProbeAsync(source.Path);
            if (actual.Width != source.Width || actual.Height != source.Height)
                throw new InvalidDataException("Размеры исходника изменились. Откройте его как новый источник.");
            var bytes = await preview.GetFrameAsync(actual, 0);
            using var stream = new MemoryStream(bytes); var bitmap = new Avalonia.Media.Imaging.Bitmap(stream);
            ReplacePreview(bitmap);
            SourceInfo = $"{Path.GetFileName(actual.Path)} · {actual.Width} × {actual.Height}";
            project = project with { Source = actual };
        }
        Session.Reset(project); ProfileIndex = (int)project.Export.Profile; Quality = project.Export.Quality;
        OutputFps = project.Export.FramesPerSecond; AudioIndex = (int)project.Export.Audio;
        UpdateTimeline(); Status = "Проект загружен.";
    }
    public async Task RelinkSourceAsync(string path)
    {
        var actual = await probe.ProbeAsync(path);
        if (Project.Source is not { } previous || actual.Width != previous.Width || actual.Height != previous.Height)
            throw new InvalidDataException("Новый файл должен иметь те же размеры, что исходник проекта.");
        PausePlayback();
        var bytes = await preview.GetFrameAsync(actual, 0);
        using var stream = new MemoryStream(bytes); ReplacePreview(new Avalonia.Media.Imaging.Bitmap(stream));
        Session.Reset(Project with { Source = actual }, true); UpdateTimeline();
        SourceInfo = $"{Path.GetFileName(path)} · {actual.Width} × {actual.Height}";
        Status = "Связь с исходником восстановлена.";
    }
}

