using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GLuaMulti.Core;

public sealed record HardwareInfo(int Threads, int PhysicalRamMb, int PagefileTotalMb, int PagefileAvailMb,
    double SystemDriveFreeGb, double SystemDriveTotalGb, int RecommendedSlots)
{
    public string Summary =>
        $"CPU threads {Threads} · RAM {PhysicalRamMb / 1024.0:0.0} GB · " +
        $"Pagefile {PagefileTotalMb / 1024.0:0.0} GB ({PagefileAvailMb / 1024.0:0.0} GB free) · " +
        $"System drive {SystemDriveFreeGb:0.0}/{SystemDriveTotalGb:0.0} GB free · " +
        $"suggested safe slots {RecommendedSlots}";
}

/// <summary>Working-set trimming, EcoQoS, log cleanup and a hardware capacity scan.</summary>
public static class MemoryTools
{
    private const uint PROCESS_SET_QUOTA = 0x0100;
    private const uint PROCESS_QUERY_INFORMATION = 0x0400;
    private const uint PROCESS_SET_INFORMATION = 0x0200;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int ProcessPowerThrottling = 4;

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_POWER_THROTTLING_STATE
    {
        public uint Version;
        public uint ControlMask;
        public uint StateMask;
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

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr h);

    [DllImport("psapi.dll", SetLastError = true)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr min, IntPtr max);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr hProcess, int infoClass,
        ref PROCESS_POWER_THROTTLING_STATE info, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);

    /// <summary>Asks Windows to trim the process working set (best effort; returns bytes saved estimate not guaranteed).</summary>
    public static bool TrimWorkingSet(int pid)
    {
        if (pid <= 0) return false;
        var h = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            bool ok = EmptyWorkingSet(h);
            if (!ok) ok = SetProcessWorkingSetSize(h, new IntPtr(-1), new IntPtr(-1));
            return ok;
        }
        finally
        {
            CloseHandle(h);
        }
    }

    /// <summary>Enables Windows EcoQoS (execution speed throttling) on a process; older Windows versions may reject it.</summary>
    public static bool ApplyEcoQoS(int pid)
    {
        if (pid <= 0) return false;
        var h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            var state = new PROCESS_POWER_THROTTLING_STATE
            {
                Version = 1,
                ControlMask = 0x1, // PROCESS_POWER_THROTTLING_EXECUTION_SPEED
                StateMask = 0x1,
            };
            return SetProcessInformation(h, ProcessPowerThrottling, ref state, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
        }
        finally
        {
            CloseHandle(h);
        }
    }

    /// <summary>Deletes Roblox player logs older than the given age. Safe: only files inside the logs folder.</summary>
    public static (int Files, long Bytes) CleanOldLogs(int olderThanDays = 7)
    {
        int files = 0;
        long bytes = 0;
        try
        {
            var dir = RobloxLogs.LogsDir;
            if (!Directory.Exists(dir)) return (0, 0);
            var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, olderThanDays));
            foreach (var f in Directory.EnumerateFiles(dir, "*.log"))
            {
                try
                {
                    var fi = new FileInfo(f);
                    if (fi.LastWriteTimeUtc >= cutoff) continue;
                    long len = fi.Length;
                    fi.Delete();
                    files++;
                    bytes += len;
                }
                catch { /* locked by Roblox -> skip */ }
            }
        }
        catch { /* best effort */ }
        return (files, bytes);
    }

    public static HardwareInfo Scan()
    {
        int threads = Math.Max(1, Environment.ProcessorCount);
        var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref ms);

        int ramMb = (int)(ms.ullTotalPhys / (1024 * 1024));
        int pageTotalMb = (int)(ms.ullTotalPageFile / (1024 * 1024));
        int pageAvailMb = (int)(ms.ullAvailPageFile / (1024 * 1024));

        double freeGb = 0, totalGb = 0;
        try
        {
            var root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            if (drive.IsReady)
            {
                freeGb = drive.AvailableFreeSpace / (1024.0 * 1024 * 1024);
                totalGb = drive.TotalSize / (1024.0 * 1024 * 1024);
            }
        }
        catch { /* ignore */ }

        // Conservative estimate: ~1.2 GB RAM per Roblox session + one logical thread per two sessions,
        // and keep at least 2 GB RAM free for Windows.
        int byRam = Math.Max(0, (ramMb - 2048) / 1200);
        int byThreads = Math.Max(1, threads / 2);
        int byDisk = (int)Math.Max(0, Math.Floor(freeGb / 1.5));
        int recommended = Math.Clamp(Math.Min(byRam, Math.Min(byThreads, Math.Max(1, byDisk))), 1, 32);

        return new HardwareInfo(threads, ramMb, pageTotalMb, pageAvailMb, freeGb, totalGb, recommended);
    }

    public static long WorkingSetMb(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.WorkingSet64 / (1024 * 1024);
        }
        catch
        {
            return 0;
        }
    }
}
