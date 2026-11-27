using LedSlicer.Domain;

namespace LedSlicer.Application;

public sealed class ProjectSession
{
    private readonly List<SlicerProject> _undo = [];
    private readonly List<SlicerProject> _redo = [];
    public SlicerProject Current { get; private set; } = new();
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public bool IsDirty { get; private set; }
    public event Action? Changed;
    private static SlicerProject Copy(SlicerProject project) => project with { Slices = [.. project.Slices] };

    public void Apply(SlicerProject project)
    {
        _undo.Add(Copy(Current));
        if (_undo.Count > 100) _undo.RemoveAt(0);
        Current = Copy(project);
        _redo.Clear();
        IsDirty = true;
        Changed?.Invoke();
    }

    public void Reset(SlicerProject project, bool isDirty = false)
    {
        Current = Copy(project); _undo.Clear(); _redo.Clear(); IsDirty = isDirty; Changed?.Invoke();
    }
    public void MarkSaved() { IsDirty = false; Changed?.Invoke(); }
    public void Undo()
    {
        if (!CanUndo) return;
        _redo.Add(Copy(Current)); Current = _undo[^1]; _undo.RemoveAt(_undo.Count - 1);
        IsDirty = true; Changed?.Invoke();
    }
    public void Redo()
    {
        if (!CanRedo) return;
        _undo.Add(Copy(Current)); Current = _redo[^1]; _redo.RemoveAt(_redo.Count - 1);
        IsDirty = true; Changed?.Invoke();
    }
}
