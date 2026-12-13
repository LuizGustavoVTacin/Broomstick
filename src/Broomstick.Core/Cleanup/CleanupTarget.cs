namespace Broomstick.Core.Cleanup;

/// <summary>Como os arquivos de um alvo são removidos.</summary>
public enum DeleteMode
{
    /// <summary>Exclusão definitiva. Só para conteúdo que o sistema/app recria sozinho (caches, temporários).</summary>
    Permanent,

    /// <summary>Envia para a Lixeira, permitindo desfazer.</summary>
    RecycleBin,
}

/// <summary>Um grupo de arquivos que pode ser limpo (ex.: "Temporários do usuário").</summary>
/// <param name="Id">Identificador estável.</param>
/// <param name="Name">Nome exibido.</param>
/// <param name="Description">O que é e por que é seguro remover.</param>
/// <param name="Category">Agrupamento na interface (Sistema, Navegadores...).</param>
/// <param name="Paths">Pastas raiz a varrer (recursivamente).</param>
/// <param name="SearchPattern">Filtro de nome de arquivo (padrão: todos).</param>
/// <param name="MinAge">Só arquivos sem modificação há pelo menos esse tempo (protege arquivos em uso).</param>
/// <param name="Mode">Como remover.</param>
/// <param name="ProcessNames">Programas (nome do processo, sem .exe) que usam estes arquivos. Enquanto algum estiver
/// aberto o alvo não é limpo: apagar o cache de um navegador aberto o deixa inconsistente (páginas sem estilo).</param>
/// <param name="SelectedByDefault">False para o que custa caro refazer (ex.: caches que serão baixados de novo): o usuário precisa marcar.</param>
public sealed record CleanupTarget(
    string Id,
    string Name,
    string Description,
    string Category,
    IReadOnlyList<string> Paths,
    string SearchPattern = "*",
    TimeSpan? MinAge = null,
    DeleteMode Mode = DeleteMode.Permanent,
    bool SelectedByDefault = true,
    IReadOnlyList<string>? ProcessNames = null);

public sealed record ScannedFile(string Path, long Size);

public sealed record ScanResult(CleanupTarget Target, IReadOnlyList<ScannedFile> Files)
{
    public long TotalBytes { get; } = Files.Sum(f => f.Size);
}

/// <param name="RemovedFolders">Subpastas apagadas por terem ficado vazias após a limpeza.</param>
/// <param name="DeletedFiles">Os arquivos efetivamente removidos (para o relatório).</param>
/// <param name="Blocked">True se nada foi tocado porque o programa dono dos arquivos estava aberto.</param>
public sealed record CleanResult(
    int DeletedCount,
    long FreedBytes,
    IReadOnlyList<string> Failed,
    int RemovedFolders = 0,
    IReadOnlyList<ScannedFile>? DeletedFiles = null,
    bool Blocked = false)
{
    public IReadOnlyList<ScannedFile> Deleted { get; } = DeletedFiles ?? [];
}
