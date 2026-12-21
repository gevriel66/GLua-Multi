using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GLuaMulti.Core;

public sealed record MemorySnapshot(int TotalMb, int AvailableMb, int LoadPercent);

/// <summary>Working-set trimming, EcoQoS, memory priority, standby purge, cache flush and log cleanup.</summary>
public static class MemoryTools
{
    private const uint PROCESS_SET_QUOTA = 0x0100;
    private const uint PROCESS_QUERY_INFORMATION = 0x0400;
    private const uint PROCESS_SET_INFORMATION = 0x0200;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int ProcessMemoryPriority = 0;
    private const int ProcessPowerThrottling = 4;
    private const int SystemMemoryListInformation = 80;
    private const int MemoryEmptyWorkingSets = 2;
    private const int MemoryPurgeStandbyList = 4;
    private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
    private const uint TOKEN_QUERY = 0x0008;
    private const uint SE_PRIVILEGE_ENABLED = 0x00000002;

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

    [StructLayout(LayoutKind.Sequential)]
    private struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_PRIVILEGES
    {
        public uint PrivilegeCount;
        public LUID Luid;
        public uint Attributes;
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

    [DllImport("kernel32.dll", EntryPoint = "SetProcessInformation", SetLastError = true)]
    private static extern bool SetProcessInformationPriority(IntPtr hProcess, int infoClass,
        ref uint info, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);

    [DllImport("ntdll.dll")]
    private static extern int NtSetSystemInformation(int systemInformationClass, ref int systemInformation, int length);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LookupPrivilegeValueW(string? systemName, string name, out LUID luid);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TOKEN_PRIVILEGES newState,
        int bufferLength, IntPtr previousState, IntPtr returnLength);

    /// <summary>Asks Windows to trim the process working set (best effort; composition can re-fault pages).</summary>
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
    public static bool ApplyEcoQoS(int pid, bool enabled = true)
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
                StateMask = enabled ? 0x1u : 0x0u,
            };
            return SetProcessInformation(h, ProcessPowerThrottling, ref state, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
        }
        finally
        {
            CloseHandle(h);
        }
    }

    /// <summary>Clears EcoQoS execution-speed throttling while leaving other throttling policies alone.</summary>
    public static bool ClearEcoQoS(int pid) => ApplyEcoQoS(pid, enabled: false);

    /// <summary>Sets Windows memory priority (Normal / Low / VeryLow; default Medium).</summary>
    public static bool SetMemoryPriority(int pid, string? priority)
    {
        if (pid <= 0) return false;
        uint level = (priority ?? "").Trim().ToLowerInvariant() switch
        {
            "verylow" or "very low" or "minimal" => 1, // MEMORY_PRIORITY_VERY_LOW
            "low" => 2,                                 // MEMORY_PRIORITY_LOW
            "belownormal" => 4,
            _ => 5,                                     // MEMORY_PRIORITY_NORMAL
        };
        var h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            return SetProcessInformationPriority(h, ProcessMemoryPriority, ref level, sizeof(uint));
        }
        finally
        {
            CloseHandle(h);
        }
    }

    public static MemorySnapshot GetSnapshot()
    {
        var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        GlobalMemoryStatusEx(ref ms);
        return new MemorySnapshot(
            (int)(ms.ullTotalPhys / (1024 * 1024)),
            (int)(ms.ullAvailPhys / (1024 * 1024)),
            (int)ms.dwMemoryLoad);
    }

    /// <summary>Checks the Memory Safety Brake threshold (pure helper for tests/UI).</summary>
    public static bool IsMemoryPressure(int availableMb, int freeThresholdMb) =>
        availableMb < Math.Max(64, freeThresholdMb);

    /// <summary>Purges the Windows standby/modified page list. Requires administrator (SeProfileSingleProcessPrivilege).</summary>
    public static (bool Ok, string Detail) PurgeStandbyList(bool alsoEmptyWorkingSets = false)
    {
        try
        {
            EnablePrivilege("SeProfileSingleProcessPrivilege");
            EnablePrivilege("SeIncreaseQuotaPrivilege");
            if (alsoEmptyWorkingSets)
            {
                int empty = MemoryEmptyWorkingSets;
                int rc1 = NtSetSystemInformation(SystemMemoryListInformation, ref empty, sizeof(int));
                if (rc1 != 0) return (false, $"Kernel working-set sweep failed (NTSTATUS 0x{unchecked((uint)rc1):X8}). Run as administrator.");
            }
            int purge = MemoryPurgeStandbyList;
            int rc = NtSetSystemInformation(SystemMemoryListInformation, ref purge, sizeof(int));
            if (rc == 0)
                return (true, alsoEmptyWorkingSets
                    ? "Kernel standby + working-set sweep succeeded."
                    : "Kernel standby RAM sweep succeeded (standby & modified lists purged).");
            return (false, $"Kernel standby sweep failed (NTSTATUS 0x{unchecked((uint)rc):X8}). Run as administrator.");
        }
        catch (Exception ex)
        {
            return (false, "Kernel standby sweep unavailable: " + ex.Message);
        }
    }

    private static void EnablePrivilege(string name)
    {
        try
        {
            if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out var token)) return;
            try
            {
                if (!LookupPrivilegeValueW(null, name, out var luid)) return;
                var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Luid = luid, Attributes = SE_PRIVILEGE_ENABLED };
                AdjustTokenPrivileges(token, false, ref tp, Marshal.SizeOf<TOKEN_PRIVILEGES>(), IntPtr.Zero, IntPtr.Zero);
            }
            finally { CloseHandle(token); }
        }
        catch { /* best effort */ }
    }

    /// <summary>Deletes stale files from Roblox's temp cache folders (skips locked/recent files).</summary>
    public static (int Files, long Bytes) FlushRobloxCache(int olderThanMinutes = 60)
    {
        int files = 0;
        long bytes = 0;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roots = new[]
        {
            Path.Combine(local, "Temp", "Roblox", "cache"),
            Path.Combine(local, "Roblox", "tmp"),
        };
        var cutoff = DateTime.UtcNow.AddMinutes(-Math.Max(1, olderThanMinutes));
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            try
            {
                foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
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
        }
        return (files, bytes);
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

    public static HardwareInfo Scan() => HardwareScan.Collect();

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
