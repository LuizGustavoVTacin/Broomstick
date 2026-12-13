using Broomstick.Core.Cleanup;

namespace Broomstick.Core.Duplicates;

/// <summary>
/// Remove cópias escolhidas de um grupo (para a Lixeira, por padrão). Antes de apagar, confere de novo:
/// pelo menos uma cópia do grupo continua existindo e idêntica, e cada arquivo a remover não mudou desde a análise.
/// </summary>
/// <param name="delete">Como apagar; padrão: enviar para a Lixeira.</param>
/// <param name="isProtected">Caminhos que nunca são apagados; padrão: <see cref="SafetyGuard.IsSystemLocation"/>.</param>
public sealed class DuplicateRemover(Action<string>? delete = null, Func<string, bool>? isProtected = null)
{
    private readonly Action<string> _delete = delete ?? RecycleBin.Send;
    private readonly Func<string, bool> _isProtected = isProtected ?? SafetyGuard.IsSystemLocation;

    public CleanResult Remove(DuplicateGroup group, IReadOnlyCollection<string> toRemove)
    {
        var paths = new HashSet<string>(toRemove, StringComparer.OrdinalIgnoreCase);
        if (!paths.IsSubsetOf(group.Files.Select(f => f.Path)))
            throw new ArgumentException("Arquivos fora do grupo.", nameof(toRemove));

        // Pelo menos uma cópia mantida precisa continuar intacta, senão nada é apagado.
        var keeperOk = group.Files.Where(f => !paths.Contains(f.Path)).Any(f => Matches(f.Path, group));
        if (!keeperOk)
            return new CleanResult(0, 0, [.. paths]);

        int deleted = 0;
        long freed = 0;
        var failed = new List<string>();
        foreach (var path in paths)
        {
            try
            {
                if (!_isProtected(path) && Matches(path, group))
                {
                    _delete(path);
                    deleted++;
                    freed += group.Size;
                    continue;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            failed.Add(path);
        }
        return new CleanResult(deleted, freed, failed);
    }

    private static bool Matches(string path, DuplicateGroup group)
    {
        var info = new FileInfo(path);
        return info.Exists && info.Length == group.Size && DuplicateFinder.Hash(path, null) == group.Hash;
    }
}
