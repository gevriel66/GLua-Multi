using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GLuaMulti.Core;

/// <summary>Detected logical/physical CPU layout, including Intel-style hybrid P/E core masks.</summary>
public sealed record CpuTopology(
    int LogicalProcessors,
    int PhysicalCores,
    int PerformanceCores,
    int EfficiencyCores,
    bool IsHybrid,
    ulong PerformanceMask,
    ulong EfficiencyMask,
    ulong AllMask)
{
    public string Summary => IsHybrid
        ? $"{PhysicalCores} cores ({PerformanceCores}P + {EfficiencyCores}E), {LogicalProcessors} threads — hybrid CPU detected"
        : $"{PhysicalCores} cores, {LogicalProcessors} threads — no hybrid P/E split detected";
}

/// <summary>Hybrid CPU detection, process affinity pinning and safe Job Object CPU ceilings.</summary>
public static class CpuTools
{
    private const uint PROCESS_SET_INFORMATION = 0x0200;
    private const uint PROCESS_QUERY_INFORMATION = 0x0400;
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const int RelationProcessorCore = 0;
    private const int JobObjectCpuRateControlInformation = 15;
    private const uint JOB_OBJECT_CPU_RATE_CONTROL_ENABLE = 0x1;
    private const uint JOB_OBJECT_CPU_RATE_CONTROL_HARD_CAP = 0x4;

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_CPU_RATE_CONTROL_INFORMATION
    {
        public uint ControlFlags;
        public uint CpuRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint Low;
        public uint High;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetLogicalProcessorInformationEx(int relationshipType, IntPtr buffer, ref uint returnedLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessAffinityMask(IntPtr process, out UIntPtr processMask, out UIntPtr systemMask);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessAffinityMask(IntPtr process, UIntPtr processMask);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObjectW(IntPtr jobAttributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass,
        ref JOBOBJECT_CPU_RATE_CONTROL_INFORMATION info, int length);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);

    public static CpuTopology DetectTopology()
    {
        int logical = Math.Max(1, Environment.ProcessorCount);
        try
        {
            uint length = 0;
            GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref length);
            if (length == 0) return new CpuTopology(logical, logical, logical, 0, false, AllMask(logical), 0, AllMask(logical));
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var buffer = Marshal.AllocHGlobal((int)length);
                try
                {
                    if (GetLogicalProcessorInformationEx(RelationProcessorCore, buffer, ref length))
                    {
                        var cores = new List<(byte EfficiencyClass, ulong Mask)>();
                        int offset = 0;
                        while (offset + 8 <= length)
                        {
                            int relationship = Marshal.ReadInt32(buffer, offset);
                            int size = Marshal.ReadInt32(buffer, offset + 4);
                            if (size <= 0 || offset + size > length) break;
                            if (relationship == RelationProcessorCore)
                            {
                                byte efficiencyClass = Marshal.ReadByte(buffer, offset + 9);
                                int groupCount = Math.Max(1, (int)Marshal.ReadInt16(buffer, offset + 30));
                                ulong mask = 0;
                                for (int g = 0; g < groupCount; g++)
                                {
                                    int affinityOffset = offset + 32 + g * (IntPtr.Size + 8);
                                    if (affinityOffset + IntPtr.Size > offset + size) break;
                                    ulong part = unchecked((ulong)Marshal.ReadIntPtr(buffer, affinityOffset).ToInt64());
                                    if (IntPtr.Size == 4) part &= 0xFFFFFFFFUL;
                                    mask |= part;
                                }
                                cores.Add((efficiencyClass, mask == 0 ? 1UL : mask));
                            }
                            offset += size;
                        }
                        if (cores.Count > 0)
                        {
                            byte minClass = cores.Min(c => c.EfficiencyClass);
                            byte maxClass = cores.Max(c => c.EfficiencyClass);
                            bool hybrid = maxClass > minClass;
                            ulong perfMask = 0, effMask = 0;
                            int perfCores = 0, effCores = 0;
                            foreach (var core in cores)
                            {
                                if (!hybrid || core.EfficiencyClass == maxClass)
                                {
                                    perfMask |= core.Mask;
                                    perfCores++;
                                }
                                else
                                {
                                    effMask |= core.Mask;
                                    effCores++;
                                }
                            }
                            ulong all = perfMask | effMask;
                            return new CpuTopology(logical, cores.Count, perfCores, effCores, hybrid,
                                perfMask == 0 ? all : perfMask, effMask, all);
                        }
                        break;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
                if (Marshal.GetLastWin32Error() != 122) break; // ERROR_INSUFFICIENT_BUFFER
                length = Math.Max(length, 4096);
            }
        }
        catch
        {
            // Best effort; Windows versions without GetLogicalProcessorInformationEx fall back to logical count.
        }
        ulong fallback = AllMask(logical);
        return new CpuTopology(logical, logical, logical, 0, false, fallback, 0, fallback);
    }

    private static ulong AllMask(int logical)
    {
        if (logical >= 64) return ulong.MaxValue;
        return (1UL << Math.Max(1, logical)) - 1UL;
    }

    /// <summary>Returns the process affinity mask (best effort).</summary>
    public static bool TryGetAffinity(int pid, out ulong mask)
    {
        mask = 0;
        var h = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            if (!GetProcessAffinityMask(h, out var processMask, out _)) return false;
            mask = unchecked((ulong)processMask.ToUInt64());
            return true;
        }
        finally
        {
            CloseHandle(h);
        }
    }

    /// <summary>Pins a process to a logical-processor mask. Best effort; returns false on failure.</summary>
    public static bool SetAffinity(int pid, ulong mask)
    {
        if (pid <= 0 || mask == 0) return false;
        var h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, false, pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            var value = IntPtr.Size == 4 ? new UIntPtr(unchecked((uint)mask)) : new UIntPtr(mask);
            return SetProcessAffinityMask(h, value);
        }
        finally
        {
            CloseHandle(h);
        }
    }

    // ------------------------------------------------------------------ Job Object CPU cap

    /// <summary>CpuRate is expressed in 1/100 of a percent (3500 = 35%).</summary>
    public static uint JobRateUnits(int percent) => (uint)Math.Clamp(percent, 1, 100) * 100u;

    /// <summary>Creates a Job Object with a hard CPU rate cap. Returns IntPtr.Zero if unsupported.</summary>
    public static IntPtr CreateCpuLimitJob(int percent)
    {
        var job = CreateJobObjectW(IntPtr.Zero, null);
        if (job == IntPtr.Zero) return IntPtr.Zero;
        var info = new JOBOBJECT_CPU_RATE_CONTROL_INFORMATION
        {
            ControlFlags = JOB_OBJECT_CPU_RATE_CONTROL_ENABLE | JOB_OBJECT_CPU_RATE_CONTROL_HARD_CAP,
            CpuRate = JobRateUnits(percent),
        };
        if (!SetInformationJobObject(job, JobObjectCpuRateControlInformation, ref info, Marshal.SizeOf<JOBOBJECT_CPU_RATE_CONTROL_INFORMATION>()))
        {
            CloseHandle(job);
            return IntPtr.Zero;
        }
        return job;
    }

    public static bool SetJobCpuRate(IntPtr job, int percent)
    {
        if (job == IntPtr.Zero) return false;
        var info = new JOBOBJECT_CPU_RATE_CONTROL_INFORMATION
        {
            ControlFlags = JOB_OBJECT_CPU_RATE_CONTROL_ENABLE | JOB_OBJECT_CPU_RATE_CONTROL_HARD_CAP,
            CpuRate = JobRateUnits(percent),
        };
        return SetInformationJobObject(job, JobObjectCpuRateControlInformation, ref info,
            Marshal.SizeOf<JOBOBJECT_CPU_RATE_CONTROL_INFORMATION>());
    }

    public static bool AssignProcessToJob(IntPtr job, Process process)
    {
        if (job == IntPtr.Zero) return false;
        try
        {
            if (process.HasExited) return false;
            return AssignProcessToJobObject(job, process.Handle);
        }
        catch
        {
            return false;
        }
    }

    public static void CloseJob(IntPtr job)
    {
        if (job != IntPtr.Zero) CloseHandle(job);
    }
}

/// <summary>CPU load and best-effort motherboard/ACPI temperature samples for Thermal Guard.</summary>
public sealed record ThermalSample(double CpuLoadPercent, double? TemperatureC, DateTime CapturedUtc)
{
    public string Summary => TemperatureC.HasValue
        ? $"CPU {CpuLoadPercent:0}% · temp {TemperatureC:0.0}°C"
        : $"CPU {CpuLoadPercent:0}% · temp n/a";
}

public sealed class ThermalGuard
{
    private ulong _prevIdle, _prevKernel, _prevUser;
    private bool _hasPrev;

    private static DateTime _nextTempAttemptUtc = DateTime.MinValue;
    private static double? _cachedTemp;

    public static (int CpuPercent, int TempC) EffectiveThresholds(int cpuThresholdPercent, int tempThresholdC, bool coolMode)
    {
        int cpu = Math.Clamp(cpuThresholdPercent, 1, 100);
        int temp = Math.Clamp(tempThresholdC, 1, 150);
        if (!coolMode) return (cpu, temp);
        // Cool Mode reacts earlier and throttles harder while it is hot.
        return (Math.Min(cpu, 70), Math.Min(temp, 75));
    }

    public static int HotCpuCapPercent(bool coolMode) => coolMode ? 20 : 30;

    public bool IsHot(ThermalSample sample, int cpuThresholdPercent, int tempThresholdC, bool coolMode = false)
    {
        var (cpu, temp) = EffectiveThresholds(cpuThresholdPercent, tempThresholdC, coolMode);
        return sample.CpuLoadPercent >= cpu ||
               (sample.TemperatureC.HasValue && sample.TemperatureC.Value >= temp);
    }

    public ThermalSample Sample()
    {
        double load = 0;
        try
        {
            if (GetSystemTimes(out var idle, out var kernel, out var user))
            {
                ulong i = ToU64(idle), k = ToU64(kernel), u = ToU64(user);
                if (_hasPrev)
                {
                    ulong di = i - _prevIdle, dk = k - _prevKernel, du = u - _prevUser;
                    ulong total = dk + du;
                    if (total > 0)
                    {
                        ulong busy = total > di ? total - di : 0;
                        load = Math.Clamp(busy * 100.0 / total, 0, 100);
                    }
                }
                _prevIdle = i;
                _prevKernel = k;
                _prevUser = u;
                _hasPrev = true;
            }
        }
        catch { /* best effort */ }
        return new ThermalSample(load, TryReadTemperatureC(), DateTime.UtcNow);
    }

    private static ulong ToU64(FILETIME ft) => ((ulong)ft.High << 32) | ft.Low;

    /// <summary>Reads ACPI thermal zone temperature via WMI COM when available (best effort).</summary>
    public static double? TryReadTemperatureC()
    {
        var now = DateTime.UtcNow;
        if (now < _nextTempAttemptUtc) return _cachedTemp;
        _nextTempAttemptUtc = now.AddSeconds(5);
        try
        {
            var locatorType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
            if (locatorType == null)
            {
                _cachedTemp = null;
                _nextTempAttemptUtc = now.AddMinutes(5);
                return null;
            }
            dynamic locator = Activator.CreateInstance(locatorType)!;
            dynamic service = locator.ConnectServer(".", "root\\WMI");
            dynamic results = service.ExecQuery("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature");
            double hottest = double.MinValue;
            foreach (dynamic item in results)
            {
                double raw = Convert.ToDouble(item.CurrentTemperature);
                double celsius = raw > 400 ? raw / 10.0 - 273.15 : raw;
                if (celsius > -30 && celsius < 150 && celsius > hottest) hottest = celsius;
            }
            _cachedTemp = hottest > double.MinValue ? hottest : null;
        }
        catch
        {
            _cachedTemp = null;
            _nextTempAttemptUtc = now.AddMinutes(2);
        }
        return _cachedTemp;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint Low;
        public uint High;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
}
