using Broomstick.Core.Updates;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Broomstick.App.ViewModels;

public partial class UpdateItemViewModel(UpgradablePackage package) : ObservableObject
{
    public UpgradablePackage Package { get; } = package;
    public string Name => Package.Name;
    public string Id => Package.Id;
    public string CurrentVersion => Package.CurrentVersion;
    public string AvailableVersion => Package.AvailableVersion;

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private string _status = "";

    /// <summary>Mensagem do winget na falha, mostrada como dica sobre o status.</summary>
    [ObservableProperty] private string? _details;

    /// <summary>Já atualizado nesta sessão: não entra de novo em "Atualizar selecionados".</summary>
    [ObservableProperty] private bool _isDone;
}
