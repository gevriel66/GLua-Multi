using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GLuaMulti.Core;

public sealed record HardwareInfo(
    int Threads,
    int PhysicalRamMb,
    int PagefileTotalMb,
    int PagefileAvailMb,
    double SystemDriveFreeGb,
    double SystemDriveTotalGb,
    int RecommendedSlots,
    string CpuName = "",
    int PhysicalCores = 0,
    int PerformanceCores = 0,
    int EfficiencyCores = 0,
    bool IsHybrid = false,
    string GpuName = "",
    long VramMb = 0,
    string DxgiSummary = "",
    string Bottleneck = "",
    Dictionary<string, int>? ProfileCapacity = null)
{
    public string Summary
    {
        get
        {
            var sb = new System.Text.StringBuilder();
            string cpu = string.IsNullOrWhiteSpace(CpuName) ? "CPU" : CpuName;
            string gpu = string.IsNullOrWhiteSpace(GpuName) ? "GPU (unknown)" : GpuName;
            sb.Append($"{cpu} · {PerformanceCores}P+{EfficiencyCores}E / {Threads} threads · {(IsHybrid ? "hybrid" : "standard")}");
            sb.Append($"\n{gpu}{(VramMb > 0 ? $" · {VramMb} MB VRAM" : "")}{(string.IsNullOrWhiteSpace(DxgiSummary) ? "" : " · " + DxgiSummary)}");
            sb.Append($"\nRAM {PhysicalRamMb / 1024.0:0.0} GB · Pagefile {PagefileTotalMb / 1024.0:0.0} GB " +
                      $"({PagefileAvailMb / 1024.0:0.0} GB free) · System drive {SystemDriveFreeGb:0.0}/{SystemDriveTotalGb:0.0} GB free");
            sb.Append($"\nBottleneck: {(string.IsNullOrWhiteSpace(Bottleneck) ? "balanced" : Bottleneck)} · suggested safe slots {RecommendedSlots}");
            if (ProfileCapacity is { Count: > 0 })
            {
                sb.Append("\nPer-profile capacity: " + string.Join(" · ",
                    ProfileCapacity.Select(kv => $"{kv.Key} {kv.Value}")));
            }
            return sb.ToString();
        }
    }
}

/// <summary>Enumerates CPU/GPU/RAM/DXGI information and per-profile safe-slot estimates.</summary>
public static class HardwareScan
{
    public static readonly string[] ProfileNames =
    {
        PerformanceProfiles.DefaultVisuals,
        PerformanceProfiles.Balanced30,
        PerformanceProfiles.SilentMultiRun,
        PerformanceProfiles.FeatherTexture,
        PerformanceProfiles.ZeroGpuStealth,
    };

    public static HardwareInfo Collect()
    {
        var topo = CpuTools.DetectTopology();
        var mem = MemoryTools.GetSnapshot();
        int ramMb = mem.TotalMb;
        int pageTotalMb = 0, pageAvailMb = 0;
        try
        {
            // Pagefile totals come from the same MEMORYSTATUSEX values; GetSnapshot exposes physical only.
            // Estimate commit limit via GlobalMemoryStatusEx in a tiny local struct.
            var ms = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            GlobalMemoryStatusEx(ref ms);
            pageTotalMb = (int)(ms.ullTotalPageFile / (1024 * 1024));
            pageAvailMb = (int)(ms.ullAvailPageFile / (1024 * 1024));
        }
        catch { /* ignore */ }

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

        var (cpuName, gpuName, vramMb, dxgiSummary) = ProbeCpuGpu();

        int threads = Math.Max(1, Environment.ProcessorCount);
        int physical = Math.Max(1, topo.PhysicalCores);
        int byThreads = Math.Max(1, threads / 2);
        int byDisk = (int)Math.Max(0, Math.Floor(freeGb / 1.5));
        int byRam = Math.Max(0, (ramMb - 2048) / 1200);
        int recommended = Math.Clamp(Math.Min(byRam, Math.Min(byThreads, Math.Max(1, byDisk))), 1, 32);

        int Estimate(int mbPerSession, double diskPerSession, int threadsDivisor)
        {
            int r = Math.Max(0, (ramMb - 2048) / mbPerSession);
            int t = Math.Max(1, threads / Math.Max(1, threadsDivisor));
            int d = (int)Math.Max(0, Math.Floor(freeGb / diskPerSession));
            return Math.Clamp(Math.Min(r, Math.Min(t, Math.Max(1, d))), 1, 32);
        }

        var capacity = new Dictionary<string, int>
        {
            [PerformanceProfiles.DefaultVisuals] = Estimate(1200, 1.5, 2),
            [PerformanceProfiles.Balanced30] = Estimate(1050, 1.0, 2),
            [PerformanceProfiles.SilentMultiRun] = Estimate(900, 1.0, 2),
            [PerformanceProfiles.FeatherTexture] = Estimate(750, 0.8, 3),
            [PerformanceProfiles.ZeroGpuStealth] = Estimate(650, 0.6, 3),
        };

        string bottleneck = DescribeBottleneck(threads, physical, ramMb, vramMb, freeGb, topo.IsHybrid);

        return new HardwareInfo(
            threads, ramMb, pageTotalMb, pageAvailMb, freeGb, totalGb, recommended,
            cpuName, physical, topo.PerformanceCores, topo.EfficiencyCores, topo.IsHybrid,
            gpuName, vramMb, dxgiSummary, bottleneck, capacity);
    }

    public static string DescribeBottleneck(int threads, int physicalCores, int ramMb, long vramMb, double freeGb, bool hybrid)
    {
        if (freeGb > 0 && freeGb < 20) return "low system-drive free space";
        double cpuScore = threads / 16.0;
        double ramScore = ramMb / (32.0 * 1024.0);
        double gpuScore = vramMb > 0 ? vramMb / 8192.0 : 1.0;
        double lowest = Math.Min(cpuScore, Math.Min(ramScore, gpuScore));
        if (gpuScore <= lowest + 0.001) return $"GPU / VRAM ({(vramMb > 0 ? vramMb + " MB" : "shared memory")})";
        if (ramScore <= lowest + 0.001) return $"system RAM ({ramMb / 1024.0:0.0} GB)";
        if (cpuScore <= lowest + 0.001) return $"CPU threads ({threads} threads / {physicalCores} cores{(hybrid ? ", hybrid" : "")})";
        return "balanced (no single obvious bottleneck)";
    }

    private static (string CpuName, string GpuName, long VramMb, string DxgiSummary) ProbeCpuGpu()
    {
        string cpuName = "";
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            cpuName = (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? "";
        }
        catch { /* ignore */ }

        var dxgi = EnumerateDxgiAdapters();
        string dxgiSummary = dxgi.Count > 0
            ? $"DXGI {dxgi.Count} adapter(s)"
            : "DXGI unavailable (registry fallback)";
        if (dxgi.Count > 0)
        {
            var best = dxgi.OrderByDescending(a => a.VramMb).First();
            return (cpuName, best.Name, best.VramMb, dxgiSummary);
        }

        var reg = EnumerateRegistryGpus();
        if (reg.Count > 0)
        {
            var best = reg.OrderByDescending(a => a.VramMb).First();
            return (cpuName, best.Name, best.VramMb, dxgiSummary);
        }
        return (cpuName, "", 0, dxgiSummary);
    }

    private static List<(string Name, long VramMb)> EnumerateRegistryGpus()
    {
        var result = new List<(string, long)>();
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (root == null) return result;
            foreach (var subName in root.GetSubKeyNames())
            {
                if (!int.TryParse(subName, out _)) continue;
                try
                {
                    using var sub = root.OpenSubKey(subName);
                    var desc = (sub?.GetValue("DriverDesc") as string)?.Trim();
                    if (string.IsNullOrWhiteSpace(desc)) continue;
                    long vram = 0;
                    var qw = sub?.GetValue("HardwareInformation.qwMemorySize");
                    if (qw is long l) vram = l;
                    else if (qw is int i) vram = (uint)i;
                    if (vram <= 0)
                    {
                        var msVal = sub?.GetValue("HardwareInformation.MemorySize");
                        if (msVal is byte[] bytes && bytes.Length >= 4)
                            vram = BitConverter.ToUInt32(bytes, 0);
                        else if (msVal is int mi) vram = (uint)mi;
                    }
                    result.Add((desc, vram / (1024 * 1024)));
                }
                catch { /* skip adapter */ }
            }
        }
        catch { /* ignore */ }
        return result;
    }

    // ------------------------------------------------------------------ DXGI (minimal COM vtable)

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DXGI_ADAPTER_DESC1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public UIntPtr DedicatedVideoMemory;
        public UIntPtr DedicatedSystemMemory;
        public UIntPtr SharedSystemMemory;
        public uint LuidLow;
        public int LuidHigh;
        public uint Flags;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EnumAdapters1Delegate(IntPtr factory, uint adapter, out IntPtr adapterOut);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetDesc1Delegate(IntPtr adapter, out DXGI_ADAPTER_DESC1 desc);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseDelegate(IntPtr unknown);

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

    private static List<(string Name, long VramMb)> EnumerateDxgiAdapters()
    {
        var result = new List<(string, long)>();
        IntPtr factory = IntPtr.Zero;
        try
        {
            var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); // IDXGIFactory1
            if (CreateDXGIFactory1(ref iid, out factory) != 0 || factory == IntPtr.Zero) return result;
            var vtable = Marshal.ReadIntPtr(factory);
            var enumAdapters = Marshal.GetDelegateForFunctionPointer<EnumAdapters1Delegate>(
                Marshal.ReadIntPtr(vtable, 12 * IntPtr.Size)); // IDXGIFactory1::EnumAdapters1
            for (uint i = 0; i < 16; i++)
            {
                IntPtr adapter = IntPtr.Zero;
                if (enumAdapters(factory, i, out adapter) != 0 || adapter == IntPtr.Zero) break;
                try
                {
                    var adapterVtable = Marshal.ReadIntPtr(adapter);
                    var getDesc = Marshal.GetDelegateForFunctionPointer<GetDesc1Delegate>(
                        Marshal.ReadIntPtr(adapterVtable, 10 * IntPtr.Size)); // IDXGIAdapter1::GetDesc1
                    if (getDesc(adapter, out var desc) == 0)
                    {
                        if ((desc.Flags & 2) == 0) // skip software adapter
                        {
                            ulong vram = desc.DedicatedVideoMemory.ToUInt64();
                            if (vram == 0) vram = desc.SharedSystemMemory.ToUInt64();
                            string name = (desc.Description ?? "").Trim();
                            if (name.Length > 0)
                                result.Add((name, (long)(vram / (1024 * 1024))));
                        }
                    }
                }
                finally
                {
                    ReleaseCom(adapter);
                }
            }
        }
        catch
        {
            // Fall back to the registry list.
        }
        finally
        {
            ReleaseCom(factory);
        }
        return result;
    }

    private static void ReleaseCom(IntPtr obj)
    {
        if (obj == IntPtr.Zero) return;
        try
        {
            var vtable = Marshal.ReadIntPtr(obj);
            var release = Marshal.GetDelegateForFunctionPointer<ReleaseDelegate>(Marshal.ReadIntPtr(vtable, 2 * IntPtr.Size));
            release(obj);
        }
        catch { /* ignore */ }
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
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);
}
