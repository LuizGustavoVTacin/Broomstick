using Broomstick.Core;
using Broomstick.Core.Cleanup;

namespace Broomstick.Core.Tests;

/// <summary>Todos os testes usam uma pasta temporária própria; nunca tocam pastas reais.</summary>
public sealed class CleanupTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("broomstick-test-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string CreateFile(string relative, int size, DateTime lastWriteUtc)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[size]);
        File.SetLastWriteTimeUtc(path, lastWriteUtc);
        return path;
    }

    private CleanupTarget Target(TimeSpan? minAge = null, string pattern = "*") =>
        new("test", "Teste", "", "Teste", [_root], pattern, minAge);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Scan_FindsFilesRecursively_AndSumsSizes()
    {
        var now = DateTime.UtcNow;
        CreateFile("a.tmp", 100, now);
        CreateFile(@"sub\deep\b.tmp", 250, now);

        var result = new FolderScanner().Scan(Target());

        Assert.Equal(2, result.Files.Count);
        Assert.Equal(350, result.TotalBytes);
    }

    [Fact]
    public void Scan_RespectsMinAge()
    {
        var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        var old = CreateFile("old.tmp", 10, now.AddDays(-3));
        CreateFile("new.tmp", 10, now.AddHours(-2));

        var result = new FolderScanner(new FixedClock(now)).Scan(Target(TimeSpan.FromDays(1)));

        Assert.Equal([old], result.Files.Select(f => f.Path));
    }

    [Fact]
    public void Scan_RespectsSearchPattern()
    {
        var now = DateTime.UtcNow;
        CreateFile("thumbcache_256.db", 10, now);
        CreateFile("iconcache_256.db", 10, now);

        var result = new FolderScanner().Scan(Target(pattern: "thumbcache_*.db"));

        Assert.Single(result.Files);
    }

    [Fact]
    public void Scan_IgnoresMissingFolders()
    {
        var target = new CleanupTarget("x", "x", "", "x", [Path.Combine(_root, "nao-existe")]);
        Assert.Empty(new FolderScanner().Scan(target).Files);
    }

    [Fact]
    public void Clean_DeletesFiles_AndSkipsLockedOnes()
    {
        var now = DateTime.UtcNow;
        var free = CreateFile("free.tmp", 100, now);
        var locked = CreateFile("locked.tmp", 50, now);
        var scan = new FolderScanner().Scan(Target());

        CleanResult result;
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            result = new Cleaner().Clean(scan);

        Assert.False(File.Exists(free));
        Assert.True(File.Exists(locked));
        Assert.Equal(1, result.DeletedCount);
        Assert.Equal(100, result.FreedBytes);
        Assert.Equal([locked], result.Failed);
    }

    [Fact]
    public void Clean_TouchesNothing_WhileTheOwningProgramIsOpen()
    {
        var file = CreateFile(@"cache\data_1", 100, DateTime.UtcNow);
        var target = Target() with { ProcessNames = ["navegador"] };
        var scan = new FolderScanner().Scan(target);

        var open = new Cleaner(name => name == "navegador");
        var result = open.Clean(scan);

        Assert.True(open.IsBlocked(target));
        Assert.True(result.Blocked);
        Assert.Equal(0, result.DeletedCount);
        Assert.True(File.Exists(file));
        Assert.Contains("Não foi limpo: o programa estava aberto.",
            CleanupReport.Format(DateTimeOffset.Now, [new CleanupReportEntry(scan, result)]));

        var closed = new Cleaner(_ => false);
        Assert.False(closed.IsBlocked(target));
        Assert.Equal(1, closed.Clean(scan).DeletedCount);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void Report_ListsRemovedAndSkippedFiles_WithTotals()
    {
        var now = DateTime.UtcNow;
        var free = CreateFile("free.tmp", 100, now);
        var locked = CreateFile("locked.tmp", 50, now);
        CreateFile(@"sub\inner.tmp", 20, now);
        var scan = new FolderScanner().Scan(Target());

        CleanResult result;
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            result = new Cleaner().Clean(scan);

        var when = new DateTimeOffset(2026, 12, 12, 21, 5, 0, TimeSpan.Zero);
        var report = CleanupReport.Format(when, [new CleanupReportEntry(scan, result)]);

        Assert.Equal(2, result.Deleted.Count);
        Assert.Contains("Data: 12/12/2026 21:05", report);
        Assert.Contains("Total: 120 B liberados em 2 arquivos; 1 pastas vazias removidas; 1 arquivos pulados.", report);
        Assert.Contains("== Teste ==", report);
        Assert.Contains($"  {free} (100 B)", report);
        Assert.Contains($"  {locked}{Environment.NewLine}", report);
        Assert.DoesNotContain($"{locked} (", report);
        Assert.DoesNotContain("Lixeira", report);
    }

    [Fact]
    public void Report_WithNothingRemoved_HasNoFileSections()
    {
        var scan = new FolderScanner().Scan(Target());
        var report = CleanupReport.Format(DateTimeOffset.Now, [new CleanupReportEntry(scan, new Cleaner().Clean(scan))]);

        Assert.Contains("0 B liberados em 0 arquivos", report);
        Assert.DoesNotContain("Removidos:", report);
        Assert.DoesNotContain("Pulados", report);
    }

    [Fact]
    public void Clean_RemovesFoldersLeftEmpty_ButNeverTheRoot()
    {
        var now = DateTime.UtcNow;
        CreateFile("top.tmp", 10, now);
        CreateFile(@"a\b\c\deep.tmp", 10, now);
        CreateFile(@"a\sibling\x.tmp", 10, now);
        var scan = new FolderScanner().Scan(Target());

        var result = new Cleaner().Clean(scan);

        Assert.Equal(3, result.DeletedCount);
        Assert.Equal(4, result.RemovedFolders); // a\b\c, a\b, a\sibling, a
        Assert.True(Directory.Exists(_root));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public void Clean_KeepsFoldersThatStillHaveContent()
    {
        var now = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
        CreateFile(@"mixed\old.tmp", 10, now.AddDays(-3));
        var recent = CreateFile(@"mixed\new.tmp", 10, now.AddHours(-1));
        CreateFile(@"locked\inner\busy.tmp", 10, now.AddDays(-3));
        var busy = Path.Combine(_root, @"locked\inner\busy.tmp");
        var scan = new FolderScanner(new FixedClock(now)).Scan(Target(TimeSpan.FromDays(1)));

        CleanResult result;
        using (File.Open(busy, FileMode.Open, FileAccess.Read, FileShare.None))
            result = new Cleaner().Clean(scan);

        Assert.Equal(0, result.RemovedFolders);
        Assert.True(File.Exists(recent));
        Assert.True(File.Exists(busy));
    }

    [Fact]
    public void Clean_LeavesFoldersThatWereAlreadyEmpty()
    {
        CreateFile(@"used\x.tmp", 10, DateTime.UtcNow);
        var untouched = Directory.CreateDirectory(Path.Combine(_root, "ja-vazia")).FullName;
        var scan = new FolderScanner().Scan(Target());

        var result = new Cleaner().Clean(scan);

        Assert.Equal(1, result.RemovedFolders);
        Assert.True(Directory.Exists(untouched));
    }

    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"D:\")]
    [InlineData("")]
    public void SafetyGuard_BlocksDriveRootsAndEmpty(string path) =>
        Assert.False(SafetyGuard.IsAllowedRoot(path));

    [Fact]
    public void SafetyGuard_BlocksProtectedFolders_ButAllowsTheirSubfolders()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        Assert.False(SafetyGuard.IsAllowedRoot(windows));
        Assert.False(SafetyGuard.IsAllowedRoot(windows + @"\"));
        Assert.False(SafetyGuard.IsAllowedRoot(profile));
        Assert.True(SafetyGuard.IsAllowedRoot(Path.Combine(windows, "Temp")));
    }

    [Fact]
    public void Scan_RefusesProtectedRoot_EvenIfConfigured()
    {
        var target = new CleanupTarget("bad", "bad", "", "x",
            [Environment.GetFolderPath(Environment.SpecialFolder.Windows)]);
        Assert.Empty(new FolderScanner().Scan(target).Files);
    }

    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(5L * 1024 * 1024 * 1024, "5.0 GB")]
    public void ByteSize_Formats(long bytes, string expected) =>
        Assert.Equal(expected, ByteSize.Format(bytes).Replace(',', '.'));
}

public sealed class KnownTargetsTests
{
    [Fact]
    public void All_HaveUniqueIds()
    {
        var ids = KnownTargets.All().Select(t => t.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void All_PathsAreAbsoluteAndPassSafetyGuard()
    {
        foreach (var target in KnownTargets.All())
            foreach (var path in target.Paths)
            {
                Assert.True(Path.IsPathFullyQualified(path), $"{target.Id}: {path}");
                Assert.True(SafetyGuard.IsAllowedRoot(path), $"{target.Id}: {path}");
            }
    }

    [Fact]
    public void BrowserAndEditorCaches_AreOnlyCleanedWhileClosed()
    {
        var guarded = KnownTargets.All().Where(t => t.Category == "Navegadores" || t.Id == "vscode").ToList();

        Assert.Equal(5, guarded.Count);
        Assert.All(guarded, t => Assert.NotEmpty(t.ProcessNames ?? []));
    }

    [Fact]
    public void DevCaches_AreNeverSelectedByDefault()
    {
        var dev = KnownTargets.All().Where(t => t.Category == "Desenvolvimento").ToList();

        Assert.NotEmpty(dev);
        Assert.All(dev, t => Assert.False(t.SelectedByDefault, t.Id));
    }

    [Fact]
    public void SystemAndBrowserTargets_StaySelectedByDefault()
    {
        Assert.All(KnownTargets.All().Where(t => t.Category != "Desenvolvimento"),
            t => Assert.True(t.SelectedByDefault, t.Id));
    }
}
