namespace Broomstick.Core.Cleanup;

/// <summary>Catálogo dos alvos de limpeza conhecidos e seguros.</summary>
public static class KnownTargets
{
    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string ProgramData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    private static readonly string WindowsDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    private static readonly string RoamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    private static readonly string UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public static IReadOnlyList<CleanupTarget> All() =>
    [
        new("user-temp", "Temporários do usuário",
            "Arquivos temporários deixados por programas e instaladores. Só os com mais de 1 dia.",
            "Sistema", [Path.GetTempPath()], MinAge: TimeSpan.FromDays(1)),

        new("windows-temp", "Temporários do Windows",
            "Pasta Temp do sistema. Só os com mais de 1 dia.",
            "Sistema", [Path.Combine(WindowsDir, "Temp")], MinAge: TimeSpan.FromDays(1)),

        new("wer", "Relatórios de erro do Windows",
            "Relatórios de falhas já enviados ou na fila (Windows Error Reporting).",
            "Sistema",
            [Path.Combine(ProgramData, @"Microsoft\Windows\WER\ReportArchive"),
             Path.Combine(ProgramData, @"Microsoft\Windows\WER\ReportQueue"),
             Path.Combine(LocalAppData, @"Microsoft\Windows\WER")]),

        new("thumbcache", "Cache de miniaturas",
            "Miniaturas do Explorer; são recriadas ao abrir as pastas. Arquivos em uso são pulados.",
            "Sistema", [Path.Combine(LocalAppData, @"Microsoft\Windows\Explorer")], SearchPattern: "thumbcache_*.db"),

        Chromium("chrome", "Google Chrome", @"Google\Chrome\User Data", "chrome"),
        Chromium("edge", "Microsoft Edge", @"Microsoft\Edge\User Data", "msedge"),
        Chromium("brave", "Brave", @"BraveSoftware\Brave-Browser\User Data", "brave"),

        new("firefox", "Cache do Firefox",
            "Cache de páginas do Firefox (não apaga histórico, senhas nem cookies). Só é limpo com o navegador fechado.",
            "Navegadores", FirefoxCacheDirs(), ProcessNames: ["firefox"]),

        // Caches de ferramentas de desenvolvimento: só o que a própria ferramenta baixa ou recalcula sozinha.
        // Ficam desmarcados por padrão porque o próximo build/instalação fica mais lento (baixa tudo de novo).
        // De fora, de propósito: pacotes globais do NuGet e caches do Gradle — apagar pela metade
        // (arquivos em uso são pulados) pode deixá-los inconsistentes; use os comandos das próprias ferramentas.
        Dev("nuget-http", "Cache HTTP do NuGet",
            "Respostas de download do NuGet; os pacotes já restaurados não são tocados.",
            Path.Combine(LocalAppData, @"NuGet\v3-cache"),
            Path.Combine(LocalAppData, @"NuGet\plugins-cache")),

        Dev("npm", "Cache do npm",
            "Pacotes baixados pelo npm; ele verifica e baixa de novo o que faltar.",
            Path.Combine(LocalAppData, @"npm-cache\_cacache")),

        Dev("yarn", "Cache do Yarn",
            "Pacotes baixados pelo Yarn clássico; são baixados de novo quando necessário.",
            Path.Combine(LocalAppData, @"Yarn\Cache")),

        Dev("pip", "Cache do pip",
            "Pacotes Python baixados e compilados pelo pip; os ambientes já instalados não são tocados.",
            Path.Combine(LocalAppData, @"pip\Cache")),

        Dev("go-build", "Cache de compilação do Go",
            "Resultados de compilação do Go; são recalculados no próximo build.",
            Path.Combine(LocalAppData, "go-build")),

        Dev("cargo", "Cache de crates do Cargo",
            "Arquivos .crate baixados pelo Cargo (Rust); são baixados de novo quando necessário.",
            Path.Combine(UserProfile, @".cargo\registry\cache")),

        Dev("vscode", "Cache do VS Code",
            "Cache de páginas, scripts e GPU do editor (não apaga configurações nem extensões). Só é limpo com o VS Code fechado.",
            Path.Combine(RoamingAppData, @"Code\Cache"),
            Path.Combine(RoamingAppData, @"Code\CachedData"),
            Path.Combine(RoamingAppData, @"Code\Code Cache"),
            Path.Combine(RoamingAppData, @"Code\GPUCache")) with { ProcessNames = ["Code"] },
    ];

    private static CleanupTarget Dev(string id, string name, string description, params string[] paths) =>
        new(id, name, description, "Desenvolvimento", paths, SelectedByDefault: false);

    private static CleanupTarget Chromium(string id, string name, string userDataRelative, string processName)
    {
        var userData = Path.Combine(LocalAppData, userDataRelative);
        var paths = new List<string>();
        if (Directory.Exists(userData))
        {
            var profiles = Directory.EnumerateDirectories(userData)
                .Where(d => Path.GetFileName(d) is "Default" || Path.GetFileName(d).StartsWith("Profile ", StringComparison.Ordinal));
            foreach (var profile in profiles)
            {
                paths.Add(Path.Combine(profile, @"Cache\Cache_Data"));
                paths.Add(Path.Combine(profile, "Code Cache"));
                paths.Add(Path.Combine(profile, "GPUCache"));
            }
        }

        return new CleanupTarget(id, $"Cache do {name}",
            "Cache de páginas, scripts e GPU (não apaga histórico, senhas nem cookies). Só é limpo com o navegador fechado.",
            "Navegadores", paths, ProcessNames: [processName]);
    }

    private static List<string> FirefoxCacheDirs()
    {
        var profilesDir = Path.Combine(LocalAppData, @"Mozilla\Firefox\Profiles");
        return Directory.Exists(profilesDir)
            ? Directory.EnumerateDirectories(profilesDir).Select(p => Path.Combine(p, "cache2")).ToList()
            : [];
    }
}
