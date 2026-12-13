using System.Collections.Concurrent;

namespace Broomstick.Core.DiskMap;

/// <summary>
/// Mede quanto cada pasta ocupa (tamanho lógico dos arquivos). Somente leitura.
/// Por pasta, guarda individualmente só os <see cref="MaxFilesPerFolder"/> maiores arquivos com pelo menos
/// <see cref="MinFileSize"/>; o resto vira um item "N arquivos menores". Sem isso, um C:\ com milhões de
/// arquivos gastaria centenas de MB só com arquivos pequenos demais para aparecer no mapa.
/// </summary>
public sealed class DiskMapScanner(int maxFilesPerFolder = 50, long minFileSize = 64 * 1024)
{
    /// <summary>Até essa profundidade as subpastas são varridas em paralelo.</summary>
    private const int ParallelDepth = 2;

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint, // não segue junctions/symlinks: evita contar duas vezes e laços
    };

    public int MaxFilesPerFolder { get; } = maxFilesPerFolder;
    public long MinFileSize { get; } = minFileSize;

    /// <param name="progress">Recebe o total de arquivos contados até o momento.</param>
    public DiskNode Scan(string root, IProgress<long>? progress = null, CancellationToken ct = default)
    {
        var dir = new DirectoryInfo(Path.GetFullPath(root));
        if (!dir.Exists) throw new DirectoryNotFoundException(root);
        var counter = new Counter(progress);
        var node = ScanDirectory(dir, dir.FullName, depth: 0, counter, ct, rootPath: dir.FullName);
        progress?.Report(counter.Value);
        return node;
    }

    private DiskNode ScanDirectory(DirectoryInfo dir, string name, int depth, Counter counter, CancellationToken ct, string? rootPath = null)
    {
        ct.ThrowIfCancellationRequested();
        var node = new DiskNode(name, DiskNodeKind.Directory, rootPath: rootPath);
        var children = new List<DiskNode>();

        var files = new List<(string Name, long Size)>();
        var subdirs = new List<DirectoryInfo>();
        try
        {
            foreach (var file in dir.EnumerateFiles("*", Options))
            {
                try { files.Add((file.Name, file.Length)); }
                catch (IOException) { /* sumiu durante a varredura */ }
            }
            subdirs.AddRange(dir.EnumerateDirectories("*", Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* pasta inacessível: conta como vazia */ }

        counter.Add(files.Count);

        files.Sort((a, b) => b.Size.CompareTo(a.Size));
        var shown = files.Take(MaxFilesPerFolder).TakeWhile(f => f.Size >= MinFileSize).Count();
        children.AddRange(files.Take(shown).Select(f => new DiskNode(f.Name, DiskNodeKind.File, f.Size, 1)));
        if (files.Count > shown)
        {
            int restCount = files.Count - shown;
            children.Add(new DiskNode(restCount == 1 ? "1 arquivo menor" : $"{restCount:N0} arquivos menores",
                DiskNodeKind.SmallFiles, files.Skip(shown).Sum(f => f.Size), restCount));
        }

        if (depth < ParallelDepth && subdirs.Count > 1)
        {
            var results = new ConcurrentBag<DiskNode>();
            Parallel.ForEach(subdirs, new ParallelOptions { CancellationToken = ct },
                sub => results.Add(ScanDirectory(sub, sub.Name, depth + 1, counter, ct)));
            children.AddRange(results);
        }
        else
        {
            foreach (var sub in subdirs) children.Add(ScanDirectory(sub, sub.Name, depth + 1, counter, ct));
        }

        children.Sort((a, b) => b.Size != a.Size ? b.Size.CompareTo(a.Size) : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        foreach (var child in children) child.Parent = node;
        node.Children = children;
        node.Size = children.Sum(c => c.Size);
        node.FileCount = children.Sum(c => c.FileCount);
        return node;
    }

    private sealed class Counter(IProgress<long>? progress)
    {
        private long _value;
        private long _lastReported;
        public long Value => Interlocked.Read(ref _value);

        public void Add(int n)
        {
            var now = Interlocked.Add(ref _value, n);
            var last = Interlocked.Read(ref _lastReported);
            if (progress is not null && now - last >= 2000 && Interlocked.CompareExchange(ref _lastReported, now, last) == last)
                progress.Report(now);
        }
    }
}
