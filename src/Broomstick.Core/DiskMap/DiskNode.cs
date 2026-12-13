namespace Broomstick.Core.DiskMap;

public enum DiskNodeKind
{
    Directory,
    File,
    /// <summary>Arquivos pequenos de uma pasta agrupados num item só (economiza memória em discos com milhões de arquivos).</summary>
    SmallFiles,
}

/// <summary>Nó da árvore de ocupação do disco. Filhos em ordem decrescente de tamanho.</summary>
public sealed class DiskNode
{
    private readonly string? _rootPath;

    /// <param name="rootPath">Só para a raiz; os demais calculam o caminho pelo pai (economiza memória com milhões de nós).</param>
    public DiskNode(string name, DiskNodeKind kind, long size = 0, int fileCount = 0, string? rootPath = null)
    {
        Name = name;
        _rootPath = rootPath;
        Kind = kind;
        Size = size;
        FileCount = fileCount;
    }

    public string Name { get; }
    /// <summary>Caminho completo. Para <see cref="DiskNodeKind.SmallFiles"/>, a pasta que contém os arquivos.</summary>
    public string Path => _rootPath ?? (Parent is null ? Name
        : Kind == DiskNodeKind.SmallFiles ? Parent.Path : System.IO.Path.Combine(Parent.Path, Name));
    public DiskNodeKind Kind { get; }
    public long Size { get; internal set; }
    public int FileCount { get; internal set; }
    public DiskNode? Parent { get; internal set; }
    public IReadOnlyList<DiskNode> Children { get; internal set; } = [];
    public bool IsDirectory => Kind == DiskNodeKind.Directory;
}
