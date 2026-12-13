using Broomstick.Core;
using Broomstick.Core.Cleanup;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Broomstick.App.ViewModels;

public partial class CleanupItemViewModel(CleanupTarget target) : ObservableObject
{
    public CleanupTarget Target { get; } = target;
    public string Name => Target.Name;
    public string Description => Target.Description;
    public string Category => Target.Category;

    [ObservableProperty] private bool _isSelected = target.SelectedByDefault;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText), nameof(FileCountText))]
    private ScanResult? _scan;

    [ObservableProperty] private string _status = "";

    public string SizeText => Scan is null ? "—" : ByteSize.Format(Scan.TotalBytes);
    public string FileCountText => Scan is null ? "—" : $"{Scan.Files.Count:N0}";
}
