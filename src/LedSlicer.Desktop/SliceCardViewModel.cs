using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LedSlicer.Domain;

namespace LedSlicer.Desktop;

public partial class SliceCardViewModel : ObservableObject
{
    private readonly MainWindowViewModel _owner;
    private bool _synchronizing;
    public Slice Model { get; private set; }
    public Guid Id => Model.Id;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private int _sourceX;
    [ObservableProperty] private int _sourceY;
    [ObservableProperty] private int _sourceWidth;
    [ObservableProperty] private int _sourceHeight;
    [ObservableProperty] private int _destinationX;
    [ObservableProperty] private int _destinationY;
    [ObservableProperty] private int _destinationWidth;
    [ObservableProperty] private int _destinationHeight;
    [ObservableProperty] private bool _allowScaling;
    [ObservableProperty] private bool _locked;
    [ObservableProperty] private bool _isSelected;
    public bool CanScale => AllowScaling && !Locked;
    public string LockIcon => Locked ? "●" : "○";
    public string RotationLabel => $"{Model.Rotation}°";
    public bool IsMirrored => Model.Mirror != MirrorMode.None;
    public double MirrorIconAngle => Model.Mirror == MirrorMode.Vertical ? 90 : 0;
    public string MirrorTooltip => L.T(Model.Mirror switch { MirrorMode.Horizontal => "MirrorHorizontal", MirrorMode.Vertical => "MirrorVertical", _ => "MirrorNone" });
    public void RefreshLocalization() => OnPropertyChanged(nameof(MirrorTooltip));
    public SliceCardViewModel(MainWindowViewModel owner, Slice model) { _owner = owner; Model = model; Update(model); }
    public void Update(Slice slice)
    {
        _synchronizing = true;
        try
        {
            Model = slice; Name = slice.Name;
            OnPropertyChanged(nameof(RotationLabel));
            OnPropertyChanged(nameof(IsMirrored)); OnPropertyChanged(nameof(MirrorIconAngle)); RefreshLocalization();
            SourceX = slice.Source.X; SourceY = slice.Source.Y; SourceWidth = slice.Source.Width; SourceHeight = slice.Source.Height;
            DestinationX = slice.Destination.X; DestinationY = slice.Destination.Y;
            DestinationWidth = slice.Destination.Width; DestinationHeight = slice.Destination.Height;
            AllowScaling = slice.AllowScaling; Locked = slice.Locked;
        }
        finally { _synchronizing = false; }
    }
    public void Commit()
    {
        if (_synchronizing || Model.Locked) return;
        var candidate = Model with { Name = string.IsNullOrWhiteSpace(Name) ? Model.Name : Name.Trim(),
            Source = new(SourceX, SourceY, SourceWidth, SourceHeight),
            Destination = new(DestinationX, DestinationY, AllowScaling ? DestinationWidth : Model.Rotation is 90 or 270 ? SourceHeight : SourceWidth,
                AllowScaling ? DestinationHeight : Model.Rotation is 90 or 270 ? SourceWidth : SourceHeight),
            AllowScaling = AllowScaling };
        if (!_owner.TryEditSlices([candidate])) Update(Model);
    }
    partial void OnAllowScalingChanged(bool value) { OnPropertyChanged(nameof(CanScale)); if (!_synchronizing) Commit(); }
    partial void OnLockedChanged(bool value) { OnPropertyChanged(nameof(CanScale)); OnPropertyChanged(nameof(LockIcon)); }
    [RelayCommand] private void Select() => _owner.SelectSlice(Id);
    [RelayCommand] private void Rotate() => _owner.TryEditSlices([Model.RotateClockwise()]);
    [RelayCommand] private void Mirror() => _owner.TryEditSlices([Model.CycleMirror()]);
    [RelayCommand] private void Duplicate() { Select(); _owner.DuplicateSliceCommand.Execute(null); }
    [RelayCommand] private void Delete() { Select(); _owner.DeleteSliceCommand.Execute(null); }
    [RelayCommand] private void ToggleLock() => _owner.TryEditSlices([Model with { Locked = !Model.Locked }]);
}
