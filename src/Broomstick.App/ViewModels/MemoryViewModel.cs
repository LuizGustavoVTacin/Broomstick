using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Threading;
using Broomstick.Core;
using Broomstick.Core.Memory;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Broomstick.App.ViewModels;

/// <summary>
/// Uso de RAM por aplicativo. Só leitura: sem "liberar RAM" (placebo). Atualiza sozinho enquanto a aba está aberta,
/// atualizando as linhas no lugar para não perder rolagem nem seleção.
/// </summary>
public partial class MemoryViewModel : ObservableObject
{
    private readonly ProcessMemoryReader _reader = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private bool _refreshing;

    public ObservableCollection<AppMemoryViewModel> Items { get; } = [];
    public ICollectionView ItemsView { get; }

    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private double _usedPercent;

    /// <summary>Ligado à aba selecionada: só consome CPU enquanto o usuário está olhando.</summary>
    [ObservableProperty] private bool _isActive;

    public MemoryViewModel()
    {
        var view = (ListCollectionView)CollectionViewSource.GetDefaultView(Items);
        view.SortDescriptions.Add(new SortDescription(nameof(AppMemoryViewModel.TotalBytes), ListSortDirection.Descending));
        view.IsLiveSorting = true;
        view.LiveSortingProperties.Add(nameof(AppMemoryViewModel.TotalBytes));
        ItemsView = view;
        _timer.Tick += async (_, _) => await RefreshAsync();
    }

    partial void OnIsActiveChanged(bool value)
    {
        if (value) { _ = RefreshAsync(); _timer.Start(); }
        else _timer.Stop();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (_refreshing) return;
        _refreshing = true;
        try
        {
            var (apps, system) = await Task.Run(() => (_reader.ReadGrouped(), ProcessMemoryReader.ReadSystem()));

            var current = Items.ToDictionary(i => i.Key);
            var seen = new HashSet<string>();
            foreach (var app in apps)
            {
                seen.Add(app.Key);
                if (current.TryGetValue(app.Key, out var item)) item.Update(app, system.TotalBytes);
                else Items.Add(new AppMemoryViewModel(app, system.TotalBytes));
            }
            foreach (var gone in Items.Where(i => !seen.Contains(i.Key)).ToList()) Items.Remove(gone);

            UsedPercent = system.UsedFraction * 100;
            Summary = $"Em uso: {ByteSize.Format(system.UsedBytes)} de {ByteSize.Format(system.TotalBytes)} " +
                      $"({UsedPercent:0}%) · {apps.Count} aplicativos, {apps.Sum(a => a.ProcessCount)} processos. " +
                      "O restante do uso é do Windows (kernel, cache de arquivos).";
        }
        finally { _refreshing = false; }
    }
}
