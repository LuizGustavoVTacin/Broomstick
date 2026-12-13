using Broomstick.Core.Memory;

namespace Broomstick.Core.Tests;

public sealed class MemoryTests
{
    [Fact]
    public void Group_SumsProcessesOfSameExecutable_IgnoringCase()
    {
        var groups = MemoryGrouping.Group(
        [
            new(1, "chrome", @"C:\Apps\chrome.exe", 100),
            new(2, "chrome", @"c:\apps\CHROME.EXE", 50),
            new(3, "code", @"C:\Apps\code.exe", 120),
        ]);

        Assert.Equal(2, groups.Count);
        Assert.Equal(150, groups[0].TotalBytes);
        Assert.Equal(2, groups[0].ProcessCount);
        Assert.Equal("chrome", groups[0].Name);
    }

    [Fact]
    public void Group_SameNameDifferentPaths_AreSeparateApps()
    {
        var groups = MemoryGrouping.Group(
        [
            new(1, "python", @"C:\Py311\python.exe", 10),
            new(2, "python", @"C:\Py312\python.exe", 10),
        ]);
        Assert.Equal(2, groups.Count);
    }

    [Fact]
    public void Group_WithoutPath_GroupsByName()
    {
        var groups = MemoryGrouping.Group(
        [
            new(4, "System", null, 5),
            new(9, "svchost", null, 10),
            new(10, "svchost", null, 20),
        ]);

        Assert.Equal(30, groups.Single(g => g.Name == "svchost").TotalBytes);
        Assert.Null(groups[0].Path);
    }

    [Fact]
    public void Group_UsesDescription_AndSortsDescending()
    {
        var groups = MemoryGrouping.Group(
            [
                new(1, "small", @"C:\small.exe", 1),
                new(2, "msedge", @"C:\msedge.exe", 99),
            ],
            path => path.EndsWith("msedge.exe") ? "Microsoft Edge" : null);

        Assert.Equal(["Microsoft Edge", "small"], groups.Select(g => g.Name));
    }

    [Fact]
    public void Reader_FindsCurrentProcess_WithMemoryAndPath()
    {
        var self = Environment.ProcessId;
        var info = new ProcessMemoryReader().ReadAll().Single(p => p.Id == self);

        Assert.True(info.Bytes > 0);
        Assert.Equal(Environment.ProcessPath, info.Path, ignoreCase: true);
    }

    [Fact]
    public void ReadSystem_ReportsPlausibleTotals()
    {
        var mem = ProcessMemoryReader.ReadSystem();
        Assert.True(mem.TotalBytes > 0);
        Assert.InRange(mem.AvailableBytes, 1, mem.TotalBytes);
        Assert.InRange(mem.UsedFraction, 0.0, 1.0);
    }
}
