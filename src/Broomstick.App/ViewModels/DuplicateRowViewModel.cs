using System.Diagnostics;
using Broomstick.Core;
using Broomstick.Core.Duplicates;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Broomstick.App.ViewModels;

/// <summary>Cabeçalho de um grupo de duplicados (usado no agrupamento do DataGrid).</summary>
public sealed class DuplicateGroupViewModel(DuplicateGroup group)
{
    public DuplicateGroup Group { get; } = group;
    public string Header { get; } =
        $"{group.Files.Count} cópias · {ByteSize.Format(group.Size)} cada · {ByteSize.Format(group.WastedBytes)} recuperáveis";
}

/// <summary>Uma cópia dentro de um grupo.</summary>
public partial class DuplicateRowViewModel(DuplicateGroupViewModel group, DuplicateFile file) : ObservableObject
{
    public DuplicateGroupViewModel Group { get; } = group;
    public DuplicateFile File { get; } = file;
    public string FileName => System.IO.Path.GetFileName(File.Path);
    public string Folder => System.IO.Path.GetDirectoryName(File.Path) ?? "";
    public string Modified => File.LastWriteUtc.ToLocalTime().ToString("g");

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private string _status = "";

    [RelayCommand]
    private void OpenLocation() =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{File.Path}\"") { UseShellExecute = true });
}
