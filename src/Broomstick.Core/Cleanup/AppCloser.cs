using System.ComponentModel;
using System.Diagnostics;

namespace Broomstick.Core.Cleanup;

/// <summary>
/// Fecha programas pelo nome do processo: primeiro pede para fecharem as janelas (o que deixa o programa
/// salvar a sessão) e, passado o prazo, encerra à força o que ainda estiver rodando.
/// </summary>
public static class AppCloser
{
    /// <returns>Quantos processos continuam abertos (0 = tudo fechado).</returns>
    public static int Close(IEnumerable<string> processNames, TimeSpan grace, CancellationToken ct = default)
    {
        var names = processNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var process in Find(names))
        {
            using (process)
            {
                try { process.CloseMainWindow(); } // sem janela: não faz nada
                catch (Exception ex) when (IsGone(ex)) { }
            }
        }

        var deadline = DateTime.UtcNow + grace;
        while (DateTime.UtcNow < deadline && Count(names) > 0)
        {
            ct.ThrowIfCancellationRequested();
            Thread.Sleep(200);
        }

        foreach (var process in Find(names))
        {
            using (process)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(3000);
                }
                catch (Exception ex) when (IsGone(ex) || ex is AggregateException) { }
            }
        }

        return Count(names);
    }

    private static IEnumerable<Process> Find(List<string> names) => names.SelectMany(Process.GetProcessesByName);

    private static int Count(List<string> names)
    {
        int count = 0;
        foreach (var process in Find(names))
        {
            count++;
            process.Dispose();
        }
        return count;
    }

    /// <summary>O processo já terminou ou não pode ser acessado: segue para o próximo.</summary>
    private static bool IsGone(Exception ex) => ex is InvalidOperationException or Win32Exception or NotSupportedException;
}
