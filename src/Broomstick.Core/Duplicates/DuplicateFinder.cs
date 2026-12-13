using System.Security.Cryptography;
using Broomstick.Core.Cleanup;

namespace Broomstick.Core.Duplicates;

/// <summary>
/// Encontra arquivos duplicados: agrupa por tamanho, depois por hash dos primeiros 64 KB,
/// e só então calcula o SHA-256 completo. Nunca apaga nada.
/// </summary>
/// <param name="isExcluded">Pastas a pular; padrão: <see cref="SafetyGuard.IsSystemLocation"/>.</param>
public sealed class DuplicateFinder(Func<string, bool>? isExcluded = null)
{
    private readonly Func<string, bool> _isExcluded = isExcluded ?? SafetyGuard.IsSystemLocation;

    /// <summary>Quantos bytes iniciais entram no hash parcial (primeiro filtro).</summary>
    public const int PartialBytes = 64 * 1024;

    /// <summary>Pastas de nome conhecido que nunca são varridas: duplicatas ali são normais e apagá-las quebra coisas.</summary>
    private static readonly HashSet<string> SkippedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", ".svn", ".hg", "$RECYCLE.BIN", "System Volume Information",
    };

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint, // não segue junctions/symlinks
    };

    public IReadOnlyList<DuplicateGroup> Find(
        DuplicateScanOptions options,
        IProgress<DuplicateScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        var files = ListFiles(options, progress, ct);

        var candidates = files.GroupBy(f => f.Size).Where(g => g.Count() > 1).ToList();
        int total = candidates.Sum(g => g.Count()), done = 0;
        var groups = new List<DuplicateGroup>();

        foreach (var sameSize in candidates)
        {
            var size = sameSize.Key;
            // Arquivo pequeno: o hash parcial já é o hash completo.
            var byPartial = HashGroups(sameSize, f => Hash(f.Path, size <= PartialBytes ? null : PartialBytes), ct);

            foreach (var samePartial in byPartial)
            {
                var byFull = size <= PartialBytes
                    ? [samePartial]
                    : HashGroups(samePartial.Files, f => Hash(f.Path, null), ct);

                groups.AddRange(byFull.Select(g =>
                    new DuplicateGroup(g.Hash, size, g.Files.OrderBy(f => f.LastWriteUtc).ThenBy(f => f.Path).ToList())));
            }

            done += sameSize.Count();
            progress?.Report(new DuplicateScanProgress(DuplicateScanPhase.Comparing, done, total));
        }

        return groups.OrderByDescending(g => g.WastedBytes).ToList();
    }

    private static List<(string Hash, List<DuplicateFile> Files)> HashGroups(
        IEnumerable<DuplicateFile> files, Func<DuplicateFile, string?> hash, CancellationToken ct)
    {
        var map = new Dictionary<string, List<DuplicateFile>>();
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            if (hash(file) is not { } h) continue; // ilegível: fica de fora
            if (!map.TryGetValue(h, out var list)) map[h] = list = [];
            list.Add(file);
        }
        return map.Where(kv => kv.Value.Count > 1).Select(kv => (kv.Key, kv.Value)).ToList();
    }

    /// <summary>SHA-256 do arquivo inteiro, ou só dos primeiros <paramref name="limit"/> bytes. Null se não der para ler.</summary>
    internal static string? Hash(string path, int? limit)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, bufferSize: 1 << 20, FileOptions.SequentialScan);
            byte[] digest;
            if (limit is { } n)
            {
                var buffer = new byte[n];
                var read = stream.ReadAtLeast(buffer, n, throwOnEndOfStream: false);
                digest = SHA256.HashData(buffer.AsSpan(0, read));
            }
            else digest = SHA256.HashData(stream);
            return Convert.ToHexString(digest);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private List<DuplicateFile> ListFiles(DuplicateScanOptions options, IProgress<DuplicateScanProgress>? progress, CancellationToken ct)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<DuplicateFile>();
        var pending = new Stack<string>(options.Roots.Where(Directory.Exists).Select(Path.GetFullPath));

        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = new DirectoryInfo(pending.Pop());
            if (_isExcluded(dir.FullName)) continue;

            try
            {
                foreach (var sub in dir.EnumerateDirectories("*", Options))
                    if (!SkippedDirectoryNames.Contains(sub.Name)) pending.Push(sub.FullName);

                foreach (var file in dir.EnumerateFiles("*", Options))
                {
                    if (file.Length < options.MinSize || file.Length == 0 || !seen.Add(file.FullName)) continue;
                    files.Add(new DuplicateFile(file.FullName, file.Length, file.LastWriteTimeUtc));
                    if (files.Count % 500 == 0)
                        progress?.Report(new DuplicateScanProgress(DuplicateScanPhase.Listing, files.Count, 0));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* pasta inacessível */ }
        }
        return files;
    }
}
