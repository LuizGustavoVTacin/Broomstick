using System.Globalization;
using System.Text;

namespace Broomstick.Core.Cleanup;

/// <summary>O que aconteceu com um alvo em uma limpeza: o que foi analisado e o resultado.</summary>
public sealed record CleanupReportEntry(ScanResult Scan, CleanResult Result);

/// <summary>Monta o relatório em texto de uma limpeza já feita. Só formata: não lê nem altera o disco.</summary>
public static class CleanupReport
{
    public static string Format(DateTimeOffset when, IReadOnlyList<CleanupReportEntry> entries)
    {
        var text = new StringBuilder();
        text.AppendLine("Broomstick — Relatório de limpeza");
        text.AppendLine($"Data: {when.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}");
        text.AppendLine("Total: " + Totals(
            entries.Sum(e => e.Result.FreedBytes),
            entries.Sum(e => e.Result.DeletedCount),
            entries.Sum(e => e.Result.RemovedFolders),
            entries.Sum(e => e.Result.Failed.Count)));

        foreach (var entry in entries)
        {
            var result = entry.Result;
            text.AppendLine();
            text.AppendLine($"== {entry.Scan.Target.Name} ==");
            if (result.Blocked)
            {
                text.AppendLine("Não foi limpo: o programa estava aberto.");
                continue;
            }

            text.AppendLine(Totals(result.FreedBytes, result.DeletedCount, result.RemovedFolders, result.Failed.Count));
            if (entry.Scan.Target.Mode == DeleteMode.RecycleBin)
                text.AppendLine("Os arquivos foram enviados para a Lixeira.");

            if (result.Deleted.Count > 0)
            {
                text.AppendLine("Removidos:");
                foreach (var file in result.Deleted)
                    text.AppendLine($"  {file.Path} ({ByteSize.Format(file.Size)})");
            }

            if (result.Failed.Count > 0)
            {
                text.AppendLine("Pulados (em uso ou sem permissão):");
                foreach (var path in result.Failed)
                    text.AppendLine($"  {path}");
            }
        }

        return text.ToString();
    }

    private static string Totals(long freed, int files, int folders, int skipped) =>
        $"{ByteSize.Format(freed)} liberados em {files:N0} arquivos; " +
        $"{folders:N0} pastas vazias removidas; {skipped:N0} arquivos pulados.";
}
