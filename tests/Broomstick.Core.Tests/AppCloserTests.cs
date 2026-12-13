using System.Diagnostics;
using Broomstick.Core.Cleanup;

namespace Broomstick.Core.Tests;

/// <summary>
/// Usa uma cópia do ping.exe com nome único, em pasta temporária: o teste só encerra o processo que ele mesmo abriu.
/// </summary>
public sealed class AppCloserTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("broomstick-test-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* exe ainda sendo liberado */ }
    }

    [Fact]
    public void Close_EndsRunningProcesses_ByName()
    {
        var name = "broomstick-alvo-" + Guid.NewGuid().ToString("N")[..8];
        var exe = Path.Combine(_dir, name + ".exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), exe);

        using var process = Process.Start(new ProcessStartInfo(exe, "-n 120 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        try
        {
            Assert.NotEmpty(Process.GetProcessesByName(name));

            int left = AppCloser.Close([name], TimeSpan.FromMilliseconds(300));

            Assert.Equal(0, left);
            Assert.True(process.WaitForExit(5000));
        }
        finally
        {
            if (!process.HasExited) process.Kill();
        }
    }

    [Fact]
    public void Close_WithNothingRunning_ReturnsZeroWithoutWaiting()
    {
        var clock = Stopwatch.StartNew();

        Assert.Equal(0, AppCloser.Close(["broomstick-nao-existe"], TimeSpan.FromSeconds(30)));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5));
    }
}
