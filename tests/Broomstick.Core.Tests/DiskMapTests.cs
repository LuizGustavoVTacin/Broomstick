using Broomstick.Core.DiskMap;

namespace Broomstick.Core.Tests;

public sealed class DiskMapTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("broomstick-map-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string relative, int size)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[size]);
    }

    [Fact]
    public void Scan_SumsSizesRecursively_SortedDescending()
    {
        Write(@"big\a.bin", 3000);
        Write(@"big\deep\b.bin", 2000);
        Write(@"small\c.bin", 100);
        Write("root.bin", 500);

        var root = new DiskMapScanner(minFileSize: 0).Scan(_root);

        Assert.Equal(5600, root.Size);
        Assert.Equal(4, root.FileCount);
        Assert.Equal(["big", "root.bin", "small"], root.Children.Select(c => c.Name));
        var big = root.Children[0];
        Assert.Equal(5000, big.Size);
        Assert.Same(root, big.Parent);
        Assert.True(big.IsDirectory);
        Assert.Equal(Path.Combine(_root, "big"), big.Path);
        Assert.Equal(Path.Combine(_root, @"big\deep\b.bin"), big.Children.Single(c => c.Name == "deep").Children[0].Path);
    }

    [Fact]
    public void Scan_GroupsSmallFilesBeyondLimit()
    {
        for (int i = 1; i <= 5; i++) Write($"f{i}.bin", i * 100);

        var root = new DiskMapScanner(maxFilesPerFolder: 2, minFileSize: 0).Scan(_root);

        Assert.Equal(["3 arquivos menores", "f5.bin", "f4.bin"], root.Children.Select(c => c.Name)); // 600 > 500 > 400
        var rest = root.Children[0];
        Assert.Equal(DiskNodeKind.SmallFiles, rest.Kind);
        Assert.Equal(600, rest.Size);
        Assert.Equal(3, rest.FileCount);
        Assert.Equal(1500, root.Size);
    }

    [Fact]
    public void Scan_GroupsFilesBelowMinSize_AndSmallFilesPathIsTheFolder()
    {
        Write("big.bin", 5000);
        Write("tiny1.bin", 10);
        Write("tiny2.bin", 20);

        var root = new DiskMapScanner(minFileSize: 1000).Scan(_root);

        Assert.Equal(["big.bin", "2 arquivos menores"], root.Children.Select(c => c.Name));
        Assert.Equal(30, root.Children[1].Size);
        Assert.Equal(_root, root.Children[1].Path);
    }

    [Fact]
    public void Scan_EmptyFolder_HasZeroSize()
    {
        Directory.CreateDirectory(Path.Combine(_root, "vazia"));
        var root = new DiskMapScanner().Scan(_root);
        Assert.Equal(0, Assert.Single(root.Children).Size);
    }

    [Fact]
    public void Scan_SupportsCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => new DiskMapScanner().Scan(_root, ct: cts.Token));
    }

    private static readonly TreemapRect Bounds = new(10, 20, 600, 400);

    [Theory]
    [InlineData(new long[] { 6, 6, 4, 3, 2, 2, 1 })]
    [InlineData(new long[] { 1000, 1 })]
    [InlineData(new long[] { 5 })]
    [InlineData(new long[] { 50, 40, 30, 20, 10, 5, 4, 3, 2, 1, 1, 1 })]
    public void Squarify_AreasProportional_InsideBounds_NoOverlap(long[] sizes)
    {
        var rects = TreemapLayout.Squarify(sizes, Bounds);
        double total = sizes.Sum();

        for (int i = 0; i < sizes.Length; i++)
        {
            var r = rects[i];
            Assert.Equal(Bounds.Area * sizes[i] / total, r.Area, 6);
            Assert.True(r.X >= Bounds.X - 1e-9 && r.Y >= Bounds.Y - 1e-9);
            Assert.True(r.X + r.Width <= Bounds.X + Bounds.Width + 1e-9);
            Assert.True(r.Y + r.Height <= Bounds.Y + Bounds.Height + 1e-9);
            for (int j = i + 1; j < sizes.Length; j++)
                Assert.False(Overlap(r, rects[j]), $"{i} e {j} se sobrepõem");
        }
        Assert.Equal(Bounds.Area, rects.Sum(r => r.Area), 6);
    }

    [Fact]
    public void Squarify_EqualSizes_AreNearlySquare()
    {
        var rects = TreemapLayout.Squarify(Enumerable.Repeat(1L, 16).ToList(), new TreemapRect(0, 0, 400, 400));
        Assert.All(rects, r => Assert.InRange(Math.Max(r.Width / r.Height, r.Height / r.Width), 1, 2.0));
    }

    [Fact]
    public void Squarify_ZeroSizesGetEmptyRects()
    {
        var rects = TreemapLayout.Squarify([10, 0, 5], Bounds);
        Assert.Equal(0, rects[1].Area);
        Assert.Equal(Bounds.Area, rects[0].Area + rects[2].Area, 6);
    }

    [Fact]
    public void Squarify_AllZeroOrEmptyBounds_ReturnsEmpty()
    {
        Assert.All(TreemapLayout.Squarify([0, 0], Bounds), r => Assert.Equal(0, r.Area));
        Assert.All(TreemapLayout.Squarify([1, 2], new TreemapRect(0, 0, 0, 100)), r => Assert.Equal(0, r.Area));
    }

    private static bool Overlap(TreemapRect a, TreemapRect b) =>
        a.X < b.X + b.Width - 1e-9 && b.X < a.X + a.Width - 1e-9 &&
        a.Y < b.Y + b.Height - 1e-9 && b.Y < a.Y + a.Height - 1e-9;
}
