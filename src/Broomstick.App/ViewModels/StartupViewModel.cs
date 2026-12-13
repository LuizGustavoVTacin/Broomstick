using System.Collections.ObjectModel;
using Broomstick.Core.Startup;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Broomstick.App.ViewModels;

/// <summary>Programas que iniciam com o Windows. Desativar é reversível: a entrada original não é apagada.</summary>
public partial class StartupViewModel : ObservableObject
{
    private readonly StartupManager _manager = new();

    public ObservableCollection<StartupItemViewModel> Items { get; } = [];

    [ObservableProperty] private string _summary = "";

    [RelayCommand]
    private void Refresh()
    {
        foreach (var item in Items) item.PropertyChanged -= OnItemChanged;
        Items.Clear();
        foreach (var entry in _manager.List().OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var item = new StartupItemViewModel(_manager, entry);
            item.PropertyChanged += OnItemChanged;
            Items.Add(item);
        }
        UpdateSummary();
    }

    private void OnItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StartupItemViewModel.IsEnabled)) UpdateSummary();
    }

    private void UpdateSummary()
    {
        var enabled = Items.Count(i => i.IsEnabled);
        var missing = Items.Count(i => !i.Entry.TargetExists);
        Summary = $"{enabled} de {Items.Count} programas iniciam com o Windows." +
                  (missing > 0 ? $" {missing} apontam para arquivos que não existem mais." : "") +
                  " As mudanças valem no próximo login.";
    }
}
