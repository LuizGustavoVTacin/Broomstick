using System.Diagnostics;
using System.IO;
using Broomstick.Core;
using Broomstick.Core.DiskMap;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Broomstick.App.ViewModels;

public sealed class DiskNodeItem(DiskNode node, long parentSize)
{
    public DiskNode Node { get; } = node;
    public string Name => Node.Name;
    public string SizeText => ByteSize.Format(Node.Size);
    public double Percent => parentSize > 0 ? 100.0 * Node.Size / parentSize : 0;
    public string PercentText => $"{Percent:0.0}%";
    public bool IsDirectory => Node.IsDirectory;
    public string KindText => Node.Kind switch
    {
        DiskNodeKind.Directory => "Pasta",
        DiskNodeKind.File => "Arquivo",
        _ => "Agrupado",
    };
}

/// <summary>Mapa de ocupação do disco. Só leitura: para apagar algo, abre no Explorer.</summary>
public partial class DiskMapViewModel : ObservableObject
{
    private readonly DiskMapScanner _scanner = new();

    public DiskMapViewModel()
    {
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable))
            Roots.Add(drive.RootDirectory.FullName);
        _selectedRoot = Roots.FirstOrDefault() ?? "";
    }

    public System.Collections.ObjectModel.ObservableCollection<string> Roots { get; } = [];

    /// <summary>A View injeta o seletor de pasta.</summary>
    public Func<string?> PickFolder { get; set; } = () => null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand))]
    private string _selectedRoot;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand), nameof(UpCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Items), nameof(Breadcrumb))]
    [NotifyCanExecuteChangedFor(nameof(UpCommand))]
    private DiskNode? _current;

    [ObservableProperty] private string _progress = "";
    [ObservableProperty] private string _summary = "Escolha uma unidade ou pasta e clique em Analisar. Nada é apagado aqui.";

    public IReadOnlyList<DiskNodeItem> Items =>
        Current?.Children.Select(c => new DiskNodeItem(c, Current.Size)).ToList() ?? [];

    public string Breadcrumb => Current is null ? "" : $"{Current.Path} · {ByteSize.Format(Current.Size)} · {Current.FileCount:N0} arquivos";

    private bool CanAnalyze() => !IsBusy && !string.IsNullOrEmpty(SelectedRoot);
    private bool CanGoUp() => !IsBusy && Current?.Parent is not null;

    [RelayCommand]
    private void ChooseFolder()
    {
        if (PickFolder() is not { } dir) return;
        if (!Roots.Contains(dir, StringComparer.OrdinalIgnoreCase)) Roots.Add(dir);
        SelectedRoot = dir;
    }

    [RelayCommand(CanExecute = nameof(CanAnalyze), IncludeCancelCommand = true)]
    private async Task AnalyzeAsync(CancellationToken ct)
    {
        IsBusy = true;
        Current = null;
        Progress = "Lendo pastas...";
        var progress = new Progress<long>(n => Progress = $"{n:N0} arquivos contados...");
        var sw = Stopwatch.StartNew();
        try
        {
            var root = SelectedRoot;
            Current = await Task.Run(() => _scanner.Scan(root, progress, ct), ct);
            Summary = $"Análise concluída em {sw.Elapsed.TotalSeconds:0} s. Clique numa pasta (azul) para entrar; " +
                      "pastas sem permissão de leitura contam como vazias.";
        }
        catch (OperationCanceledException) { Summary = "Análise cancelada."; }
        catch (IOException ex) { Summary = $"Não foi possível ler: {ex.Message}"; }
        finally
        {
            Progress = "";
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void Open(DiskNode? node)
    {
        if (node is { IsDirectory: true } && !IsBusy) Current = node;
    }

    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private void Up() => Current = Current?.Parent ?? Current;

    [RelayCommand]
    private void ShowInExplorer(DiskNode? node)
    {
        if (node is null) return;
        var args = node.Kind == DiskNodeKind.File ? $"/select,\"{node.Path}\"" : $"\"{node.Path}\"";
        Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true });
    }
}
