using Broomstick.Core.Startup;
using Microsoft.Win32;

namespace Broomstick.Core.Tests;

/// <summary>Usa uma chave de Registro descartável em HKCU\Software\BroomstickTests e uma pasta temporária.</summary>
public sealed class StartupTests : IDisposable
{
    private const string TestRoot = @"Software\BroomstickTests";
    private readonly string _keyPath = $@"{TestRoot}\{Guid.NewGuid():N}";
    private readonly RegistryKey _hive;
    private readonly string _folder = Directory.CreateTempSubdirectory("broomstick-startup-").FullName;
    private readonly StartupManager _manager;

    public StartupTests()
    {
        _hive = Registry.CurrentUser.CreateSubKey(_keyPath, writable: true);
        _manager = new StartupManager(
        [
            new("reg", "Registro", _hive, @"Approved\Run", RunKeyPath: "Run"),
            new("folder", "Pasta", _hive, @"Approved\StartupFolder", FolderPath: _folder),
        ]);
    }

    public void Dispose()
    {
        _hive.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
        using (var root = Registry.CurrentUser.OpenSubKey(TestRoot))
            if (root is { SubKeyCount: 0, ValueCount: 0 })
                Registry.CurrentUser.DeleteSubKey(TestRoot, throwOnMissingSubKey: false);
        Directory.Delete(_folder, recursive: true);
    }

    private void AddRun(string name, string command)
    {
        using var run = _hive.CreateSubKey("Run");
        run.SetValue(name, command);
    }

    private void SetApproved(string name, byte flag)
    {
        using var key = _hive.CreateSubKey(@"Approved\Run");
        key.SetValue(name, new byte[] { flag, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
    }

    [Fact]
    public void List_ReadsRunValues_EnabledByDefault()
    {
        AddRun("App", @"C:\x\app.exe /min");

        var entry = Assert.Single(_manager.List());

        Assert.Equal("App", entry.Name);
        Assert.Equal(@"C:\x\app.exe /min", entry.Command);
        Assert.True(entry.IsEnabled);
    }

    [Theory]
    [InlineData(0x02, true)]
    [InlineData(0x06, true)]
    [InlineData(0x03, false)]
    [InlineData(0x07, false)]
    public void List_ReadsApprovedFlag(byte flag, bool expected)
    {
        AddRun("App", "app.exe");
        SetApproved("App", flag);

        Assert.Equal(expected, Assert.Single(_manager.List()).IsEnabled);
    }

    [Fact]
    public void SetEnabled_TogglesWithoutTouchingRunValue()
    {
        AddRun("App", "app.exe");
        var entry = Assert.Single(_manager.List());

        _manager.SetEnabled(entry, false);
        Assert.False(Assert.Single(_manager.List()).IsEnabled);

        using (var run = _hive.OpenSubKey("Run")!)
            Assert.Equal("app.exe", run.GetValue("App"));

        _manager.SetEnabled(entry, true);
        Assert.True(Assert.Single(_manager.List()).IsEnabled);
    }

    [Fact]
    public void SetEnabled_False_RecordsTimestamp()
    {
        AddRun("App", "app.exe");
        var when = new DateTime(2026, 12, 11, 10, 0, 0, DateTimeKind.Utc);

        _manager.SetEnabled(Assert.Single(_manager.List()), false, when);

        using var key = _hive.OpenSubKey(@"Approved\Run")!;
        var data = (byte[])key.GetValue("App")!;
        Assert.Equal(12, data.Length);
        Assert.Equal(when, DateTime.FromFileTimeUtc(BitConverter.ToInt64(data, 4)));
    }

    [Fact]
    public void List_FlagsMissingExecutable()
    {
        AddRun("Gone", $"\"{Path.Combine(_folder, "nao-existe.exe")}\" --x");
        AddRun("Relative", "ctfmon.exe");

        var entries = _manager.List().ToDictionary(e => e.Name);

        Assert.False(entries["Gone"].TargetExists);
        Assert.True(entries["Relative"].TargetExists); // relativo: não dá para afirmar que sumiu
    }

    [Fact]
    public void List_ReadsStartupFolder_IgnoringDesktopIni_AndUsesFileNameAsKey()
    {
        File.WriteAllText(Path.Combine(_folder, "Tool.lnk"), "");
        File.WriteAllText(Path.Combine(_folder, "desktop.ini"), "");

        var entry = Assert.Single(_manager.List());
        Assert.Equal("Tool", entry.Name);
        Assert.Equal("Tool.lnk", entry.Key);

        _manager.SetEnabled(entry, false);
        Assert.False(Assert.Single(_manager.List()).IsEnabled);
        Assert.True(File.Exists(Path.Combine(_folder, "Tool.lnk")));
    }

    [Fact]
    public void List_MissingSources_ReturnsEmpty() => Assert.Empty(_manager.List());

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" -silent", @"C:\Program Files\App\app.exe")]
    [InlineData(@"C:\Program Files\App\app.exe -silent", @"C:\Program Files\App\app.exe")]
    [InlineData(@"C:\tools\run.bat arg", @"C:\tools\run.bat")]
    [InlineData("rundll32.exe shell32.dll,Foo", "rundll32.exe")]
    [InlineData("\"\"", null)]
    [InlineData("   ", null)]
    public void ExtractExecutable_ParsesCommonForms(string command, string? expected) =>
        Assert.Equal(expected, CommandLine.ExtractExecutable(command));
}
