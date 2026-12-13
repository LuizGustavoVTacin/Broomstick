using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Broomstick.Core.Memory;

/// <summary>Lê o uso de memória dos processos e do sistema. Somente leitura: não altera nenhum processo.</summary>
public sealed class ProcessMemoryReader
{
    private readonly Dictionary<string, string?> _descriptions = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ProcessInfo> ReadAll()
    {
        var result = new List<ProcessInfo>();
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id == 0) continue; // "Idle" não é um processo de verdade
                try
                {
                    var (path, privateWs) = Query(process.Id);
                    result.Add(new ProcessInfo(process.Id, process.ProcessName, path, privateWs ?? process.WorkingSet64));
                }
                catch (InvalidOperationException) { /* processo terminou durante a leitura */ }
            }
        }
        return result;
    }

    public IReadOnlyList<AppMemory> ReadGrouped() => MemoryGrouping.Group(ReadAll(), Describe);

    /// <summary>Descrição do executável (ex.: "Google Chrome"), com cache por caminho.</summary>
    public string? Describe(string path)
    {
        if (_descriptions.TryGetValue(path, out var cached)) return cached;
        string? description = null;
        try { description = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim(); }
        catch (Exception ex) when (ex is FileNotFoundException or IOException or UnauthorizedAccessException) { }
        return _descriptions[path] = string.IsNullOrEmpty(description) ? null : description;
    }

    public static SystemMemory ReadSystem()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref status)
            ? new SystemMemory((long)status.ullTotalPhys, (long)status.ullAvailPhys)
            : new SystemMemory(0, 0);
    }

    /// <summary>Caminho e conjunto de trabalho privado; null no que não puder ser lido (processos protegidos).</summary>
    private static (string? Path, long? PrivateWorkingSet) Query(int pid)
    {
        var handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == IntPtr.Zero) return (null, null);
        try
        {
            string? path = null;
            var buffer = new StringBuilder(1024);
            int size = buffer.Capacity;
            if (QueryFullProcessImageName(handle, 0, buffer, ref size)) path = buffer.ToString(0, size);

            long? privateWs = null;
            var counters = new PROCESS_MEMORY_COUNTERS_EX2 { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX2>() };
            if (GetProcessMemoryInfo(handle, ref counters, counters.cb)) privateWs = (long)counters.PrivateWorkingSetSize;

            return (path, privateWs);
        }
        finally { CloseHandle(handle); }
    }

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_MEMORY_COUNTERS_EX2
    {
        public uint cb;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
        public nuint PrivateWorkingSetSize; // Windows 10 1809+
        public ulong SharedCommitUsage;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int size);

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool GetProcessMemoryInfo(IntPtr process, ref PROCESS_MEMORY_COUNTERS_EX2 counters, uint cb);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);
}
