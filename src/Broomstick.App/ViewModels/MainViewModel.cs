namespace Broomstick.App.ViewModels;

public sealed class MainViewModel
{
    public CleanupViewModel Cleanup { get; } = new();
    public DuplicatesViewModel Duplicates { get; } = new();
    public DiskMapViewModel DiskMap { get; } = new();
    public StartupViewModel Startup { get; } = new();
    public MemoryViewModel Memory { get; } = new();
    public UpdatesViewModel Updates { get; } = new();

    /// <summary>Versão do app (definida em Directory.Build.props), ex.: "v1.0.0".</summary>
    public string VersionText { get; } =
        "v" + (typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "?");
}
