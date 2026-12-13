namespace Broomstick.Core.Duplicates;

public sealed record DuplicateFile(string Path, long Size, DateTime LastWriteUtc);

/// <summary>Arquivos com conteúdo idêntico. <see cref="Files"/> vem do mais antigo para o mais novo.</summary>
public sealed record DuplicateGroup(string Hash, long Size, IReadOnlyList<DuplicateFile> Files)
{
    /// <summary>Espaço recuperável se ficar só uma cópia.</summary>
    public long WastedBytes => Size * (Files.Count - 1);

    /// <summary>Sugestão: manter a cópia mais antiga (provável original) e remover as demais.</summary>
    public IEnumerable<DuplicateFile> SuggestedRemovals => Files.Skip(1);
}

/// <param name="Roots">Pastas a varrer.</param>
/// <param name="MinSize">Ignora arquivos menores que isso (muitos arquivos pequenos, pouco ganho).</param>
public sealed record DuplicateScanOptions(IReadOnlyList<string> Roots, long MinSize = 1024 * 1024);

public enum DuplicateScanPhase { Listing, Comparing }

public sealed record DuplicateScanProgress(DuplicateScanPhase Phase, int FilesDone, int FilesTotal);
