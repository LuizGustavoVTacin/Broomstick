using Broomstick.Core.Startup;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Broomstick.App.ViewModels;

public partial class StartupItemViewModel : ObservableObject
{
    private readonly StartupManager _manager;
    private bool _reverting;

    public StartupItemViewModel(StartupManager manager, StartupEntry entry)
    {
        _manager = manager;
        Entry = entry;
        _isEnabled = entry.IsEnabled; // campo direto: não dispara gravação no carregamento
        _status = entry.TargetExists ? "" : "Arquivo não encontrado";
    }

    public StartupEntry Entry { get; private set; }
    public string Name => Entry.Name;
    public string Command => Entry.Command;
    public string Location => Entry.Source.Label;

    [ObservableProperty] private bool _isEnabled;
    [ObservableProperty] private string _status;

    partial void OnIsEnabledChanged(bool value)
    {
        if (_reverting) return;
        try
        {
            Entry = _manager.SetEnabled(Entry, value);
            Status = Entry.TargetExists ? "" : "Arquivo não encontrado";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or System.IO.IOException)
        {
            _reverting = true;
            IsEnabled = !value;
            _reverting = false;
            Status = "Sem permissão para alterar";
        }
    }
}
