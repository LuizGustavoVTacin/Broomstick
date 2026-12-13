using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Broomstick.Core.Cleanup;

/// <summary>
/// Remove os arquivos de um <see cref="ScanResult"/>. Arquivos em uso são pulados, não forçados.
/// Depois, apaga as subpastas que ficaram vazias por causa da limpeza (nunca a pasta raiz do alvo).
/// Se o programa dono dos arquivos estiver aberto (<see cref="CleanupTarget.ProcessNames"/>), nada é tocado.
/// </summary>
/// <param name="isProcessRunning">Diz se há um processo com esse nome; os testes passam um falso.</param>
public sealed class Cleaner(Func<string, bool>? isProcessRunning = null)
{
    private readonly Func<string, bool> _isProcessRunning = isProcessRunning ?? IsRunning;

    /// <summary>True se algum programa que usa os arquivos do alvo está aberto agora.</summary>
    public bool IsBlocked(CleanupTarget target) => target.ProcessNames?.Any(_isProcessRunning) == true;

    private static bool IsRunning(string name)
    {
        var processes = Process.GetProcessesByName(name);
        foreach (var process in processes) process.Dispose();
        return processes.Length > 0;
    }

    public CleanResult Clean(ScanResult scan, CancellationToken ct = default)
    {
        if (IsBlocked(scan.Target)) return new CleanResult(0, 0, [], Blocked: true);

        var deleted = new List<ScannedFile>();
        long freed = 0;
        var failed = new List<string>();
        var touchedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in scan.Files)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (!File.Exists(file.Path)) continue;

                if (scan.Target.Mode == DeleteMode.RecycleBin)
                    RecycleBin.Send(file.Path);
                else
                    File.Delete(file.Path);

                deleted.Add(file);
                freed += file.Size;
                if (Path.GetDirectoryName(file.Path) is { } folder) touchedFolders.Add(folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed.Add(file.Path);
            }
        }

        int removedFolders = RemoveEmptyFolders(touchedFolders, scan.Target.Paths, ct);
        return new CleanResult(deleted.Count, freed, failed, removedFolders, deleted);
    }

    /// <summary>
    /// Apaga as pastas que ficaram vazias: as de onde saiu algum arquivo e as que ficam acima delas, até a raiz do alvo
    /// (que nunca é apagada). Pastas com conteúdo, em uso ou junctions ficam.
    /// Pastas que já estavam vazias antes da limpeza não são tocadas.
    /// </summary>
    private static int RemoveEmptyFolders(IEnumerable<string> folders, IReadOnlyList<string> roots, CancellationToken ct)
    {
        var prefixes = roots
            .Where(SafetyGuard.IsAllowedRoot)
            .Select(r => Path.GetFullPath(r).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                         + Path.DirectorySeparatorChar)
            .ToList();

        // Candidatas: cada pasta tocada e suas ancestrais estritamente dentro de uma raiz.
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var start in folders)
        {
            for (var dir = start; dir is not null; dir = Path.GetDirectoryName(dir))
            {
                if (!prefixes.Any(p => dir.StartsWith(p, StringComparison.OrdinalIgnoreCase))) break; // raiz ou fora dela
                if (!candidates.Add(dir)) break; // daqui para cima já foi incluído
            }
        }

        // Caminho mais longo primeiro: toda filha é tentada antes da mãe, e cada pasta só uma vez.
        int removed = 0;
        foreach (var dir in candidates.OrderByDescending(d => d.Length))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var info = new DirectoryInfo(dir);
                if (!info.Exists || info.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;

                Directory.Delete(dir); // não recursivo: falha se ainda houver qualquer conteúdo
                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ainda tem conteúdo ou está em uso: fica (e, por consequência, as mães também).
            }
        }

        return removed;
    }
}

/// <summary>Envio para a Lixeira via Shell, sem diálogos.</summary>
internal static class RecycleBin
{
    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOERRORUI = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

    public static void Send(string path)
    {
        var op = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = path + '\0', // lista terminada em null duplo
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI,
        };
        int rc = SHFileOperation(ref op);
        if (rc != 0 || op.fAnyOperationsAborted)
            throw new IOException($"Falha ao enviar para a Lixeira (código {rc}): {path}");
    }
}
