namespace Broomstick.Core.Cleanup;

/// <summary>
/// Última linha de defesa: recusa varrer/limpar pastas críticas, mesmo que um alvo
/// seja configurado errado. Tudo que não for explicitamente seguro é bloqueado aqui.
/// </summary>
public static class SafetyGuard
{
    private static readonly string[] ProtectedRoots =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.System),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
    ];

    /// <summary>
    /// Uma pasta é permitida se não for raiz de unidade nem exatamente uma pasta protegida.
    /// Subpastas de pastas protegidas (ex.: C:\Windows\Temp) são permitidas.
    /// </summary>
    public static bool IsAllowedRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;

        string full;
        try { full = Normalize(path); }
        catch { return false; }

        // Raiz de unidade: após Normalize, "D:\" vira "D:" — comparar sem a barra final.
        // (Não reaplicar GetFullPath em "D:", que significa "pasta atual da unidade D".)
        var root = Path.GetPathRoot(full)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.IsNullOrEmpty(root) || string.Equals(root, full, StringComparison.OrdinalIgnoreCase)) return false;

        return !ProtectedRoots
            .Where(p => !string.IsNullOrEmpty(p))
            .Any(p => string.Equals(Normalize(p), full, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Pastas de sistema/programas/dados de apps: dentro delas nada é tocado por recursos que varrem arquivos pessoais.</summary>
    private static readonly string[] SystemLocations =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
    ];

    /// <summary>True se o caminho é (ou está dentro de) Windows, Program Files, ProgramData ou AppData.</summary>
    public static bool IsSystemLocation(string path)
    {
        string full;
        try { full = Normalize(path); }
        catch { return true; }

        return SystemLocations
            .Where(p => !string.IsNullOrEmpty(p))
            .Select(Normalize)
            .Any(p => full.Equals(p, StringComparison.OrdinalIgnoreCase) ||
                      full.StartsWith(p + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(string path) =>
        Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
