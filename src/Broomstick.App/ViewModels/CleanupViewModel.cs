using System.Collections.ObjectModel;
using System.IO;
using Broomstick.Core;
using Broomstick.Core.Cleanup;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Broomstick.App.ViewModels;

/// <summary>Fluxo Analisar → Revisar → Limpar.</summary>
public partial class CleanupViewModel : ObservableObject
{
    private readonly FolderScanner _scanner = new();
    private readonly Cleaner _cleaner = new();
    private List<CleanupReportEntry> _lastReport = [];
    private DateTimeOffset _lastReportTime;

    public ObservableCollection<CleanupItemViewModel> Items { get; } =
        new(KnownTargets.All().Select(t => new CleanupItemViewModel(t)));

    /// <summary>Pergunta de confirmação; a View injeta o diálogo.</summary>
    public Func<string, bool> Confirm { get; set; } = _ => false;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand), nameof(CleanCommand), nameof(ExportReportCommand), nameof(CloseOpenAppsCommand))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CleanCommand))]
    private bool _hasScan;

    /// <summary>Pede onde salvar o relatório (recebe o nome sugerido); null = cancelado. A View injeta o diálogo.</summary>
    public Func<string, string?> PickSaveFile { get; set; } = _ => null;

    /// <summary>Há uma limpeza feita nesta sessão cujo relatório pode ser exportado.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportReportCommand))]
    private bool _hasReport;

    [ObservableProperty] private string _summary = "Clique em Analisar para ver quanto espaço pode ser liberado.";

    private const string OpenStatus = "Programa aberto: feche para limpar";

    private bool CanAnalyze() => !IsBusy;
    private bool CanClean() => !IsBusy && HasScan;
    private bool CanExportReport() => !IsBusy && HasReport;

    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private async Task AnalyzeAsync()
    {
        IsBusy = true;
        Summary = "Analisando...";
        try
        {
            foreach (var item in Items)
            {
                item.Status = "Analisando...";
                item.Scan = await Task.Run(() => _scanner.Scan(item.Target));
                item.Status = _cleaner.IsBlocked(item.Target) ? OpenStatus : "";
            }
            HasScan = true;
            var total = Items.Sum(i => i.Scan?.TotalBytes ?? 0);
            Summary = $"Encontrado: {ByteSize.Format(total)} em {Items.Sum(i => i.Scan?.Files.Count ?? 0):N0} arquivos.";
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanClean))]
    private async Task CleanAsync()
    {
        var selected = Items.Where(i => i.IsSelected && i.Scan is { Files.Count: > 0 }).ToList();
        if (selected.Count == 0) { Summary = "Nada selecionado para limpar."; return; }

        // Cache de programa aberto não é limpo (ficaria inconsistente): sai da lista antes de confirmar.
        var open = selected.Where(i => _cleaner.IsBlocked(i.Target)).ToList();
        foreach (var item in open) item.Status = OpenStatus;
        selected = selected.Except(open).ToList();
        if (selected.Count == 0)
        {
            Summary = "Nada foi limpo: os programas estão abertos. Use \"Fechar programas abertos\" e clique em Limpar de novo.";
            return;
        }

        var bytes = selected.Sum(i => i.Scan!.TotalBytes);
        var list = string.Join("\n", selected.Select(i => $"• {i.Name} ({i.SizeText})"));
        if (!Confirm($"Remover {ByteSize.Format(bytes)}?\n\n{list}")) return;

        IsBusy = true;
        long freed = 0;
        int failed = 0;
        int folders = 0;
        int blocked = open.Count;
        var report = new List<CleanupReportEntry>();
        try
        {
            foreach (var item in selected)
            {
                item.Status = "Limpando...";
                var scan = item.Scan!;
                var result = await Task.Run(() => _cleaner.Clean(scan));
                report.Add(new CleanupReportEntry(scan, result));
                freed += result.FreedBytes;
                failed += result.Failed.Count;
                folders += result.RemovedFolders;
                if (result.Blocked) // foi aberto entre a confirmação e a limpeza
                {
                    blocked++;
                    item.Status = OpenStatus;
                    continue;
                }
                item.Status = result.Failed.Count > 0
                    ? $"{result.Failed.Count:N0} em uso, pulados"
                    : "Limpo";
                item.Scan = null;
            }
            HasScan = false;
            Summary = $"Liberado: {ByteSize.Format(freed)}." +
                      (folders > 0 ? $" {folders:N0} pastas vazias removidas." : "") +
                      (failed > 0 ? $" {failed:N0} arquivos em uso foram pulados." : "") +
                      (blocked > 0 ? $" {blocked:N0} itens não foram limpos porque o programa está aberto." : "");
        }
        finally
        {
            // Mesmo se a limpeza parar no meio, o que já foi feito fica disponível para o relatório.
            if (report.Count > 0)
            {
                _lastReport = report;
                _lastReportTime = DateTimeOffset.Now;
                HasReport = true;
            }
            IsBusy = false;
        }
    }

    /// <summary>Fecha à força os programas abertos dos itens marcados, para que o cache deles possa ser limpo.</summary>
    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private async Task CloseOpenAppsAsync()
    {
        var open = Items.Where(i => i.IsSelected && _cleaner.IsBlocked(i.Target)).ToList();
        if (open.Count == 0) { Summary = "Nenhum programa aberto entre os itens marcados."; return; }

        var list = string.Join("\n", open.Select(i => $"• {i.Name}"));
        if (!Confirm("Fechar à força os programas destes itens?\n\n" + list +
                     "\n\nTodas as janelas deles serão fechadas. O que não estiver salvo " +
                     "(formulários em preenchimento, downloads em andamento, arquivos sem salvar) pode ser perdido."))
            return;

        IsBusy = true;
        Summary = "Fechando programas...";
        try
        {
            var names = open.SelectMany(i => i.Target.ProcessNames ?? []).ToList();
            await Task.Run(() => AppCloser.Close(names, TimeSpan.FromSeconds(4)));

            int stillOpen = 0;
            foreach (var item in open)
            {
                bool blocked = _cleaner.IsBlocked(item.Target);
                if (blocked) stillOpen++;
                item.Status = blocked ? OpenStatus : "";
            }
            Summary = stillOpen == 0
                ? "Programas fechados. Agora você pode limpar."
                : $"{stillOpen:N0} programas não puderam ser fechados.";
        }
        finally { IsBusy = false; }
    }

    [RelayCommand(CanExecute = nameof(CanExportReport))]
    private void ExportReport()
    {
        var path = PickSaveFile($"Broomstick-limpeza-{_lastReportTime:yyyy-MM-dd-HHmm}.txt");
        if (path is null) return;

        try
        {
            File.WriteAllText(path, CleanupReport.Format(_lastReportTime, _lastReport), System.Text.Encoding.UTF8);
            Summary = $"Relatório salvo em {path}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Summary = $"Não foi possível salvar o relatório: {ex.Message}";
        }
    }
}
