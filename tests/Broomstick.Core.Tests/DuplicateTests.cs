using Broomstick.Core.Cleanup;
using Broomstick.Core.Duplicates;

namespace Broomstick.Core.Tests;

/// <summary>Pasta temporária própria; a exclusão de pastas do sistema é desligada porque %TEMP% fica em AppData.</summary>
public sealed class DuplicateTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("broomstick-dup-").FullName;
    private readonly DuplicateFinder _finder = new(isExcluded: _ => false);
    private readonly DuplicateRemover _remover = new(delete: File.Delete, isProtected: _ => false);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Write(string relative, byte[] content, DateTime? lastWriteUtc = null)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
        if (lastWriteUtc is { } t) File.SetLastWriteTimeUtc(path, t);
        return path;
    }

    private static byte[] Bytes(int size, byte seed)
    {
        var data = new byte[size];
        for (int i = 0; i < size; i++) data[i] = (byte)(i * 31 + seed);
        return data;
    }

    private IReadOnlyList<DuplicateGroup> Find(long minSize = 1) => _finder.Find(new([_root], minSize));

    [Fact]
    public void Find_GroupsIdenticalFiles_AcrossFolders_OldestFirst()
    {
        var content = Bytes(200_000, 1);
        var old = Write(@"a\foto.jpg", content, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var copy = Write(@"b\c\foto (1).jpg", content, new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        Write("unico.bin", Bytes(123_456, 2));

        var group = Assert.Single(Find());

        Assert.Equal([old, copy], group.Files.Select(f => f.Path));
        Assert.Equal(200_000, group.WastedBytes);
        Assert.Equal([copy], group.SuggestedRemovals.Select(f => f.Path));
    }

    [Fact]
    public void Find_SameSizeDifferentContent_IsNotDuplicate()
    {
        Write("x.bin", Bytes(1000, 1));
        Write("y.bin", Bytes(1000, 2));
        Assert.Empty(Find());
    }

    [Fact]
    public void Find_SamePrefixDifferentEnd_IsNotDuplicate()
    {
        var a = Bytes(DuplicateFinder.PartialBytes * 3, 7);
        var b = (byte[])a.Clone();
        b[^1] ^= 0xFF; // só o último byte difere: passa no hash parcial, cai no completo
        Write("a.bin", a);
        Write("b.bin", b);
        Assert.Empty(Find());
    }

    [Fact]
    public void Find_SmallIdenticalFiles_AreFound()
    {
        Write("1.txt", Bytes(100, 9));
        Write("2.txt", Bytes(100, 9));
        Assert.Single(Find());
    }

    [Fact]
    public void Find_RespectsMinSize_AndSkipsEmptyFiles()
    {
        Write("1.txt", Bytes(100, 9));
        Write("2.txt", Bytes(100, 9));
        Write("e1", []);
        Write("e2", []);
        Assert.Empty(Find(minSize: 1000));
        Assert.Single(Find(minSize: 0)); // vazios nunca entram
    }

    [Fact]
    public void Find_SkipsNodeModulesAndGit()
    {
        var content = Bytes(5000, 3);
        Write(@"proj\node_modules\lib\x.js", content);
        Write(@"proj\.git\objects\y", content);
        Write(@"proj\src\x.js", content);
        Assert.Empty(Find());
    }

    [Fact]
    public void Find_OverlappingRoots_DoNotCountSameFileTwice()
    {
        Write(@"sub\a.bin", Bytes(5000, 4));
        Assert.Empty(_finder.Find(new([_root, Path.Combine(_root, "sub")], 1)));
    }

    [Fact]
    public void Find_HonorsExclusion()
    {
        var content = Bytes(5000, 5);
        Write(@"keep\a.bin", content);
        Write(@"skip\a.bin", content);
        var finder = new DuplicateFinder(isExcluded: p => p.EndsWith("skip"));
        Assert.Empty(finder.Find(new([_root], 1)));
    }

    [Fact]
    public void Find_SupportsCancellation()
    {
        Write("a", Bytes(10, 1));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => _finder.Find(new([_root], 1), ct: cts.Token));
    }

    [Fact]
    public void Remove_DeletesSelectedCopies_KeepsTheRest()
    {
        var content = Bytes(5000, 6);
        var a = Write("a.bin", content);
        var b = Write("b.bin", content);
        var c = Write("c.bin", content);
        var group = Assert.Single(Find());

        var result = _remover.Remove(group, [b, c]);

        Assert.Equal(2, result.DeletedCount);
        Assert.Equal(10_000, result.FreedBytes);
        Assert.True(File.Exists(a));
        Assert.False(File.Exists(b) || File.Exists(c));
    }

    [Fact]
    public void Remove_RefusesToDeleteEveryCopy()
    {
        var content = Bytes(5000, 7);
        var a = Write("a.bin", content);
        var b = Write("b.bin", content);
        var group = Assert.Single(Find());

        var result = _remover.Remove(group, [a, b]);

        Assert.Equal(0, result.DeletedCount);
        Assert.True(File.Exists(a) && File.Exists(b));
    }

    [Fact]
    public void Remove_RefusesWhenKeptCopyChangedOrVanished()
    {
        var content = Bytes(5000, 8);
        var a = Write("a.bin", content);
        var b = Write("b.bin", content);
        var group = Assert.Single(Find());
        File.Delete(a); // a cópia que ficaria sumiu depois da análise

        var result = _remover.Remove(group, [b]);

        Assert.Equal(0, result.DeletedCount);
        Assert.True(File.Exists(b));
    }

    [Fact]
    public void Remove_SkipsFileModifiedAfterScan()
    {
        var content = Bytes(5000, 9);
        Write("a.bin", content);
        var b = Write("b.bin", content);
        var group = Assert.Single(Find());
        File.WriteAllBytes(b, Bytes(5000, 10)); // mesmo tamanho, conteúdo novo

        var result = _remover.Remove(group, [b]);

        Assert.Equal(0, result.DeletedCount);
        Assert.Equal([b], result.Failed);
        Assert.True(File.Exists(b));
    }

    [Fact]
    public void Remove_NeverDeletesProtectedPaths()
    {
        var content = Bytes(5000, 11);
        Write("a.bin", content);
        var b = Write("b.bin", content);
        var group = Assert.Single(Find());

        var result = new DuplicateRemover(File.Delete, isProtected: p => p == b).Remove(group, [b]);

        Assert.Equal(0, result.DeletedCount);
        Assert.True(File.Exists(b));
    }

    [Fact]
    public void SafetyGuard_IsSystemLocation()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        Assert.True(SafetyGuard.IsSystemLocation(Path.Combine(windows, @"System32\x.dll")));
        Assert.True(SafetyGuard.IsSystemLocation(Path.GetTempPath()));
        Assert.False(SafetyGuard.IsSystemLocation(Path.Combine(docs, "foto.jpg")));
        Assert.False(SafetyGuard.IsSystemLocation(windows + "Old")); // prefixo do nome não conta
    }
}
