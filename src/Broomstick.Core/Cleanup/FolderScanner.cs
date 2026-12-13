namespace Broomstick.Core.Cleanup;

/// <summary>Varre as pastas de um alvo e lista os arquivos candidatos. Nunca apaga nada.</summary>
public sealed class FolderScanner(TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        // Não segue junctions/symlinks: evita escapar da pasta e apagar coisas fora dela.
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    public ScanResult Scan(CleanupTarget target, CancellationToken ct = default)
    {
        var cutoff = target.MinAge is { } age ? _clock.GetUtcNow().UtcDateTime - age : DateTime.MaxValue;
        var files = new List<ScannedFile>();

        foreach (var root in target.Paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!SafetyGuard.IsAllowedRoot(root) || !Directory.Exists(root)) continue;

            var dir = new DirectoryInfo(root);
            IEnumerable<FileInfo> entries;
            try { entries = dir.EnumerateFiles(target.SearchPattern, Options); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            foreach (var file in entries)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    if (file.LastWriteTimeUtc <= cutoff)
                        files.Add(new ScannedFile(file.FullName, file.Length));
                }
                catch (IOException) { /* arquivo sumiu durante a varredura */ }
            }
        }

        return new ScanResult(target, files);
    }
}
