namespace Broomstick.Core.Memory;

/// <param name="Id">PID.</param>
/// <param name="Name">Nome do processo (sem .exe).</param>
/// <param name="Path">Caminho do executável, quando acessível.</param>
/// <param name="Bytes">Conjunto de trabalho privado (a coluna "Memória" do Gerenciador de Tarefas).</param>
public sealed record ProcessInfo(int Id, string Name, string? Path, long Bytes);

/// <summary>Um aplicativo = todos os processos do mesmo executável (ex.: as dezenas de processos do Chrome).</summary>
public sealed record AppMemory(string Key, string Name, string? Path, int ProcessCount, long TotalBytes);

public sealed record SystemMemory(long TotalBytes, long AvailableBytes)
{
    public long UsedBytes => TotalBytes - AvailableBytes;
    public double UsedFraction => TotalBytes > 0 ? (double)UsedBytes / TotalBytes : 0;
}

public static class MemoryGrouping
{
    /// <summary>
    /// Agrupa por caminho do executável (sem diferenciar maiúsculas); sem caminho, agrupa pelo nome.
    /// O nome exibido vem de <paramref name="describe"/> (ex.: descrição do arquivo) ou do nome do processo.
    /// Resultado em ordem decrescente de memória.
    /// </summary>
    public static IReadOnlyList<AppMemory> Group(IEnumerable<ProcessInfo> processes, Func<string, string?>? describe = null) =>
        processes
            .GroupBy(p => (p.Path ?? p.Name).ToUpperInvariant())
            .Select(g =>
            {
                var first = g.First();
                var name = first.Path is { } path ? describe?.Invoke(path) ?? first.Name : first.Name;
                return new AppMemory(g.Key, name, first.Path, g.Count(), g.Sum(p => p.Bytes));
            })
            .OrderByDescending(a => a.TotalBytes)
            .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
}
