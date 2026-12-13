using Microsoft.Win32;

namespace Broomstick.Core.Startup;

/// <summary>
/// Lista e ativa/desativa programas de inicialização. Nunca apaga a entrada original:
/// desativar só grava a marca em StartupApproved, então tudo é reversível (inclusive pelo Gerenciador de Tarefas).
/// </summary>
public sealed class StartupManager(IReadOnlyList<StartupSource> sources)
{
    // Formato StartupApproved: 12 bytes; byte 0 par = ativado (02/06), ímpar = desativado (03/07);
    // bytes 4..11 = FILETIME de quando foi desativado.
    private const byte EnabledFlag = 0x02;
    private const byte DisabledFlag = 0x03;

    public StartupManager() : this(StartupSources.Default()) { }

    public IReadOnlyList<StartupSource> Sources { get; } = sources;

    public IReadOnlyList<StartupEntry> List()
    {
        var entries = new List<StartupEntry>();
        foreach (var source in Sources)
        {
            try
            {
                if (source.RunKeyPath is not null) entries.AddRange(ListRegistry(source));
                if (source.FolderPath is not null) entries.AddRange(ListFolder(source));
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                // Fonte inacessível: segue com as demais.
            }
        }
        return entries;
    }

    public StartupEntry SetEnabled(StartupEntry entry, bool enabled, DateTime? nowUtc = null)
    {
        var data = new byte[12];
        data[0] = enabled ? EnabledFlag : DisabledFlag;
        if (!enabled)
            BitConverter.GetBytes((nowUtc ?? DateTime.UtcNow).ToFileTimeUtc()).CopyTo(data, 4);

        using var key = entry.Source.Hive.CreateSubKey(entry.Source.ApprovedKeyPath, writable: true);
        key.SetValue(entry.Key, data, RegistryValueKind.Binary);
        return entry with { IsEnabled = enabled };
    }

    private static IEnumerable<StartupEntry> ListRegistry(StartupSource source)
    {
        using var run = source.Hive.OpenSubKey(source.RunKeyPath!);
        if (run is null) yield break;
        using var approved = source.Hive.OpenSubKey(source.ApprovedKeyPath);

        foreach (var name in run.GetValueNames())
        {
            if (name.Length == 0) continue; // valor "(Padrão)"
            if (run.GetValue(name) is not string command) continue;
            var exe = CommandLine.ExtractExecutable(command);
            yield return new StartupEntry(source, name, name, command,
                IsEnabled(approved, name),
                exe is null || !Path.IsPathRooted(exe) || File.Exists(exe));
        }
    }

    private static IEnumerable<StartupEntry> ListFolder(StartupSource source)
    {
        if (!Directory.Exists(source.FolderPath)) yield break;
        using var approved = source.Hive.OpenSubKey(source.ApprovedKeyPath);

        foreach (var file in Directory.EnumerateFiles(source.FolderPath!))
        {
            var fileName = Path.GetFileName(file);
            if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
            yield return new StartupEntry(source, fileName, Path.GetFileNameWithoutExtension(file), file,
                IsEnabled(approved, fileName), TargetExists: true);
        }
    }

    private static bool IsEnabled(RegistryKey? approved, string name) =>
        approved?.GetValue(name) is not byte[] { Length: > 0 } data || (data[0] & 1) == 0;
}

/// <summary>As fontes reais de inicialização do Windows.</summary>
public static class StartupSources
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Run32 = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public static IReadOnlyList<StartupSource> Default()
    {
        var hkcu = Registry.CurrentUser;
        // Visão de 64 bits explícita: WOW6432Node é lido pelo caminho, sem redirecionamento automático.
        var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

        return
        [
            new("hkcu-run", "Registro (usuário)", hkcu, Approved + "Run", RunKeyPath: Run),
            new("hklm-run", "Registro (todos)", hklm, Approved + "Run", RunKeyPath: Run),
            new("hklm-run32", "Registro (todos, 32 bits)", hklm, Approved + "Run32", RunKeyPath: Run32),
            new("user-folder", "Pasta Inicializar (usuário)", hkcu, Approved + "StartupFolder",
                FolderPath: Environment.GetFolderPath(Environment.SpecialFolder.Startup)),
            new("common-folder", "Pasta Inicializar (todos)", hklm, Approved + "StartupFolder",
                FolderPath: Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup)),
        ];
    }
}
