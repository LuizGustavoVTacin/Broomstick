using Broomstick.Core;
using Broomstick.Core.Memory;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Broomstick.App.ViewModels;

public partial class AppMemoryViewModel(AppMemory app, long physicalTotal) : ObservableObject
{
    public string Key { get; } = app.Key;
    public string Name { get; } = app.Name;
    public string Details { get; } = app.Path ?? "Processo do sistema";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText), nameof(Percent), nameof(PercentText))]
    private long _totalBytes = app.TotalBytes;

    [ObservableProperty] private int _processCount = app.ProcessCount;

    private long _physicalTotal = physicalTotal;

    public string SizeText => ByteSize.Format(TotalBytes);
    public double Percent => _physicalTotal > 0 ? 100.0 * TotalBytes / _physicalTotal : 0;
    public string PercentText => $"{Percent:0.0}%";

    public void Update(AppMemory app, long physicalTotal)
    {
        _physicalTotal = physicalTotal;
        ProcessCount = app.ProcessCount;
        TotalBytes = app.TotalBytes;
    }
}
