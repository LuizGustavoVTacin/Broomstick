using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using Broomstick.Core;
using Broomstick.Core.Duplicates;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Broomstick.App.ViewModels;

public sealed record SizeOption(string Label, long Bytes)
{
    public override string ToString() => Label;
}

/// <summary>Fluxo Analisar → Revisar → Remover para arquivos duplicados. Nada vem marcado; a remoção vai para a Lixeira.</summary>
public partial class DuplicatesViewModel : ObservableObject
{
    private readonly DuplicateFinder _finder = new();
    private readonly DuplicateRemover _remover = new();

    public DuplicatesViewModel()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] defaults =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(profile, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        ];
        foreach (var dir in defaults.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase))
            Folders.Add(dir);

        var view = (ListCollectionView)CollectionViewSource.GetDefaultView(Rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DuplicateRowViewModel.Group)));
        RowsView = view;
        _selectedMinSize = MinSizes[1];
    }

    public ObservableCollection<string> Folders { get; } = [];
    public ObservableCollection<DuplicateRowViewModel> Rows { get; } = [];
    public ICollectionView RowsView { get; }

    public IReadOnlyList<SizeOption> MinSizes { get; } =
    [
        new("100 KB", 100 * 1024),
        new("1 MB", 1024 * 1024),
        new("10 MB", 10 * 1024 * 1024),
        new("100 MB", 100 * 1024 * 1024),
    ];

    [ObservableProperty] private SizeOption _selectedMinSize;

    /// <summary>A View injeta o seletor de pasta e o diálogo de confirmação.</summary>
    public Func<string?> PickFolder { get; set; } = () => null;
    public Func<string, bool> Confirm { get; set; } = _ => false;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand), nameof(RemoveSelectedCommand), nameof(SelectSuggestedCommand))]
    private bool _isBusy;

    [ObservableProperty] private string _progress = "";
    [ObservableProperty] private string _summary = "Escolha as pastas e clique em Analisar. Pastas do sistema, AppData, node_modules e .git são ignoradas.";

    private bool CanAnalyze() => !IsBusy && Folders.Count > 0;
    private bool CanEditResults() => !IsBusy && Rows.Count > 0;

    [RelayCommand]
    private void AddFolder()
    {
        if (PickFolder() is { } dir && !Folders.Contains(dir, StringComparer.OrdinalIgnoreCase))
        {
            Folders.Add(dir);
            AnalyzeCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand]
    private void RemoveFolder(string dir)
    {
        Folders.Remove(dir);
        AnalyzeCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanAnalyze), IncludeCancelCommand = true)]
    private async Task AnalyzeAsync(CancellationToken ct)
    {
        IsBusy = true;
        Rows.Clear();
        Summary = "";
        var progress = new Progress<DuplicateScanProgress>(p => Progress = p.Phase == DuplicateScanPhase.Listing
            ? $"Listando arquivos... {p.FilesDone:N0}"
            : $"Comparando conteúdo... {p.FilesDone:N0} de {p.FilesTotal:N0}");
        try
        {
            var options = new DuplicateScanOptions([.. Folders], SelectedMinSize.Bytes);
            var groups = await Task.Run(() => _finder.Find(options, progress, ct), ct);

            foreach (var group in groups)
            {
                var header = new DuplicateGroupViewModel(group);
                foreach (var file in group.Files) Rows.Add(new DuplicateRowViewModel(header, file));
            }
            Summary = groups.Count == 0
                ? "Nenhum arquivo duplicado encontrado."
                : $"{groups.Count:N0} grupos de duplicados; até {ByteSize.Format(groups.Sum(g => g.WastedBytes))} recuperáveis. " +
                  "Marque as cópias a remover.";
        }
        catch (OperationCanceledException) { Summary = "Análise cancelada."; }
        finally
        {
            Progress = "";
            IsBusy = false;
            RemoveSelectedCommand.NotifyCanExecuteChanged();
            SelectSuggestedCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(CanExecute = nameof(CanEditResults))]
    private void SelectSuggested()
    {
        foreach (var row in Rows)
            row.IsSelected = !ReferenceEquals(row.File, row.Group.Group.Files[0]); // mantém a mais antiga
    }

    [RelayCommand(CanExecute = nameof(CanEditResults))]
    private async Task RemoveSelectedAsync()
    {
        var byGroup = Rows.Where(r => r.IsSelected).GroupBy(r => r.Group).ToList();
        if (byGroup.Count == 0) { Summary = "Nada marcado para remover."; return; }

        var allMarked = byGroup.Where(g => g.Count() >= g.Key.Group.Files.Count).ToList();
        foreach (var g in allMarked)
            foreach (var row in g) row.Status = "Todas as cópias marcadas: desmarque uma";
        var toProcess = byGroup.Except(allMarked).ToList();
        if (toProcess.Count == 0) { Summary = "Em cada grupo, deixe pelo menos uma cópia desmarcada."; return; }

        var count = toProcess.Sum(g => g.Count());
        var bytes = toProcess.Sum(g => g.Count() * g.Key.Group.Size);
        if (!Confirm($"Enviar {count:N0} arquivos ({ByteSize.Format(bytes)}) para a Lixeira?\n\n" +
                     "Em cada grupo fica pelo menos uma cópia. Antes de remover, o conteúdo é conferido de novo.")) return;

        IsBusy = true;
        int deleted = 0, failed = 0;
        long freed = 0;
        try
        {
            foreach (var group in toProcess)
            {
                var paths = group.Select(r => r.File.Path).ToList();
                var result = await Task.Run(() => _remover.Remove(group.Key.Group, paths));
                deleted += result.DeletedCount;
                freed += result.FreedBytes;
                failed += result.Failed.Count;

                var failedSet = result.Failed.ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var row in group)
                {
                    if (failedSet.Contains(row.File.Path)) row.Status = "Mudou ou está em uso: mantido";
                    else Rows.Remove(row);
                }
                // Grupo com uma cópia só já não é duplicado.
                var remaining = Rows.Where(r => r.Group == group.Key).ToList();
                if (remaining.Count < 2) remaining.ForEach(r => Rows.Remove(r));
            }
            Summary = $"{deleted:N0} arquivos enviados para a Lixeira ({ByteSize.Format(freed)})." +
                      (failed > 0 ? $" {failed:N0} foram mantidos porque mudaram desde a análise ou estão em uso." : "") +
                      (allMarked.Count > 0 ? $" {allMarked.Count:N0} grupos ignorados por estarem com todas as cópias marcadas." : "");
        }
        finally
        {
            IsBusy = false;
            RemoveSelectedCommand.NotifyCanExecuteChanged();
            SelectSuggestedCommand.NotifyCanExecuteChanged();
        }
    }
}
