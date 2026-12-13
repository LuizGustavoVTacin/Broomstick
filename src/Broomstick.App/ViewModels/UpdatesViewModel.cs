using System.Collections.ObjectModel;
using Broomstick.Core.Updates;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Broomstick.App.ViewModels;

/// <summary>
/// Atualizações de programas pelo winget. Fluxo Verificar → Revisar → Atualizar: nada vem marcado
/// e nada é instalado sem confirmação.
/// </summary>
public partial class UpdatesViewModel : ObservableObject
{
    private readonly WingetClient _winget = new();

    public ObservableCollection<UpdateItemViewModel> Items { get; } = [];

    /// <summary>Pergunta de confirmação; a View injeta o diálogo.</summary>
    public Func<string, bool> Confirm { get; set; } = _ => false;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand), nameof(UpgradeSelectedCommand), nameof(ToggleAllCommand), nameof(StopCommand))]
    private bool _isBusy;

    /// <summary>True enquanto instala: o botão "Parar" só interrompe a fila, nunca um instalador em andamento.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    private bool _isUpgrading;

    [ObservableProperty] private string _progress = "";
    [ObservableProperty] private string _summary = "Clique em Verificar para ver quais programas têm versão nova (usa o winget, só consulta).";

    private bool _stopRequested;

    private bool CanCheck() => !IsBusy;
    private bool CanEdit() => !IsBusy && Items.Any(i => !i.IsDone);
    private bool CanStop() => IsUpgrading && !_stopRequested;

    [RelayCommand(CanExecute = nameof(CanCheck), IncludeCancelCommand = true)]
    private async Task CheckAsync(CancellationToken ct)
    {
        IsBusy = true;
        Items.Clear();
        Summary = "";
        Progress = "Consultando o winget...";
        try
        {
            var packages = await _winget.ListUpgradesAsync(ct);
            foreach (var package in packages.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase))
                Items.Add(new UpdateItemViewModel(package));

            Summary = Items.Count == 0
                ? "Tudo em dia: o winget não encontrou atualizações."
                : $"{Items.Count:N0} programas com versão nova. Marque os que quer atualizar. " +
                  "Apps da Microsoft Store não aparecem aqui (a Store já os atualiza).";
        }
        catch (OperationCanceledException) { Summary = "Verificação cancelada."; }
        catch (WingetUnavailableException ex) { Summary = ex.Message; }
        catch (WingetException ex)
        {
            Summary = $"O winget falhou (código 0x{ex.ExitCode:X8}). Verifique a conexão com a internet." +
                      (ex.Message.Length > 0 ? $" Mensagem: {ex.Message}" : "");
        }
        finally
        {
            Progress = "";
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void ToggleAll()
    {
        var pending = Items.Where(i => !i.IsDone).ToList();
        bool select = pending.Any(i => !i.IsSelected);
        foreach (var item in pending) item.IsSelected = select;
    }

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop()
    {
        _stopRequested = true;
        StopCommand.NotifyCanExecuteChanged();
        Progress += " Parando depois deste...";
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task UpgradeSelectedAsync()
    {
        var selected = Items.Where(i => i.IsSelected && !i.IsDone).ToList();
        if (selected.Count == 0) { Summary = "Nada marcado para atualizar."; return; }

        var list = string.Join("\n", selected.Take(15).Select(i => $"• {i.Name}  {i.CurrentVersion} → {i.AvailableVersion}"));
        if (selected.Count > 15) list += $"\n… e mais {selected.Count - 15:N0}";
        if (!Confirm($"Atualizar {selected.Count:N0} programas pelo winget?\n\n{list}\n\n" +
                     "Os instaladores rodam em modo silencioso e os termos de licença de cada programa são aceitos. " +
                     "Feche os programas da lista antes de continuar.")) return;

        IsBusy = true;
        IsUpgrading = true;
        _stopRequested = false;
        int ok = 0, failed = 0, done = 0;
        try
        {
            foreach (var item in selected)
            {
                if (_stopRequested) break;
                done++;
                Progress = $"Atualizando {done:N0} de {selected.Count:N0}: {item.Name}...";
                item.Status = "Atualizando...";
                item.Details = null;
                try
                {
                    var result = await _winget.UpgradeAsync(item.Package);
                    if (result.Success)
                    {
                        ok++;
                        item.Status = "Atualizado";
                        item.IsDone = true;
                        item.IsSelected = false;
                    }
                    else
                    {
                        failed++;
                        item.Status = $"Falhou (código 0x{result.ExitCode:X8})";
                        item.Details = result.Message;
                    }
                }
                catch (WingetUnavailableException ex)
                {
                    failed++;
                    item.Status = "Falhou";
                    item.Details = ex.Message;
                    break;
                }
            }

            int skipped = selected.Count - ok - failed;
            Summary = $"{ok:N0} atualizados." +
                      (failed > 0 ? $" {failed:N0} falharam (passe o mouse sobre o status para ver o motivo)." : "") +
                      (skipped > 0 ? $" {skipped:N0} não foram iniciados." : "") +
                      " Alguns programas só concluem a atualização depois de reiniciados.";
        }
        finally
        {
            Progress = "";
            IsUpgrading = false;
            IsBusy = false;
        }
    }
}
