using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;

namespace GLuaMulti.Core;

/// <summary>
/// Optional, clearly-app-side OS tweaks. Only per-user HKCU settings are written; system-wide
/// changes (pagefile, power plan) are left to Windows UI with admin rights and documented in the guide.
/// </summary>
public static class OsTweaks
{
    private const string GpuPrefKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

    public static bool IsAdministrator()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static string GpuPreferenceStatus(string exePath)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(GpuPrefKey);
            var value = key?.GetValue(exePath) as string;
            if (string.IsNullOrEmpty(value)) return "Not set (Windows decides).";
            return value.Contains("GpuPreference=2", StringComparison.OrdinalIgnoreCase)
                ? "High performance GPU preferred."
                : value;
        }
        catch
        {
            return "Unknown";
        }
    }

    public static readonly string[] GpuPreferenceOptions = { "Auto", "HighPerformance", "PowerSaving" };
    public const string GpuPrefAutoLabel = "Auto";
    public const string GpuPrefDgpuLabel = "dGPU (High performance)";
    public const string GpuPrefIgpuLabel = "iGPU (Power saving)";

    public static string NormalizeGpuPreference(string? value)
    {
        var v = (value ?? "").Trim();
        if (v.Equals("HighPerformance", StringComparison.OrdinalIgnoreCase) ||
            v.Equals("dGPU", StringComparison.OrdinalIgnoreCase) ||
            v.Contains("High", StringComparison.OrdinalIgnoreCase)) return "HighPerformance";
        if (v.Equals("PowerSaving", StringComparison.OrdinalIgnoreCase) ||
            v.Equals("iGPU", StringComparison.OrdinalIgnoreCase) ||
            v.Contains("Power", StringComparison.OrdinalIgnoreCase)) return "PowerSaving";
        return "Auto";
    }

    public static string GetGpuPreference(string exePath)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(GpuPrefKey);
            var value = key?.GetValue(exePath) as string;
            if (string.IsNullOrEmpty(value)) return "Auto";
            if (value.Contains("GpuPreference=2", StringComparison.OrdinalIgnoreCase)) return "HighPerformance";
            if (value.Contains("GpuPreference=1", StringComparison.OrdinalIgnoreCase)) return "PowerSaving";
            return "Auto";
        }
        catch
        {
            return "Auto";
        }
    }

    /// <summary>Writes the per-user Windows Graphics preference (HKCU) for the given exe path.</summary>
    public static (bool Ok, string Detail) SetGpuPreference(string exePath, string preference)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                return (false, "RobloxPlayerBeta.exe was not found.");
            var pref = NormalizeGpuPreference(preference);
            using var key = Registry.CurrentUser.CreateSubKey(GpuPrefKey, writable: true);
            if (key == null) return (false, "Could not open the per-user GPU preferences key.");
            if (pref == "HighPerformance")
            {
                key.SetValue(exePath, "GpuPreference=2;", RegistryValueKind.String);
                return (true, "Set Windows Graphics preference to High performance (dGPU) for this exe (HKCU).");
            }
            if (pref == "PowerSaving")
            {
                key.SetValue(exePath, "GpuPreference=1;", RegistryValueKind.String);
                return (true, "Set Windows Graphics preference to Power saving (iGPU) for this exe (HKCU).");
            }
            key.DeleteValue(exePath, throwOnMissingValue: false);
            return (true, "Removed the per-user GPU preference (Windows Auto / default).");
        }
        catch (Exception ex)
        {
            return (false, "Could not update GPU preference: " + ex.Message);
        }
    }

    /// <summary>Writes the per-user Windows Graphics preference (HKCU) for the given exe path.</summary>
    public static (bool Ok, string Detail) PreferHighPerformanceGpu(string exePath, bool enabled) =>
        SetGpuPreference(exePath, enabled ? "HighPerformance" : "Auto");

    /// <summary>Launches this app elevated (runas) to run an admin-only helper argument and reads the result.</summary>
    public static (bool Ok, string Detail) RunElevatedHelper(string arg)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
                return (false, "Could not determine the GLua Multi executable path.");
            try { if (File.Exists(PagefileTools.ElevatedResultPath)) File.Delete(PagefileTools.ElevatedResultPath); }
            catch { /* ignore */ }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = true,
                Verb = "runas",
                Arguments = arg,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            using var proc = Process.Start(psi);
            if (proc == null) return (false, "Elevation was cancelled or could not start.");
            proc.WaitForExit(120000);
            string detail = "";
            try
            {
                if (File.Exists(PagefileTools.ElevatedResultPath))
                {
                    var lines = File.ReadAllLines(PagefileTools.ElevatedResultPath);
                    bool ok = lines.Length > 0 && lines[0].Trim().Equals("OK", StringComparison.OrdinalIgnoreCase);
                    detail = lines.Length > 1 ? string.Join(" ", lines.Skip(1)).Trim() : "";
                    return (ok, detail.Length > 0 ? detail : (ok ? "Completed." : "Elevated helper failed."));
                }
            }
            catch { /* fall through */ }
            return proc.HasExited && proc.ExitCode == 0
                ? (true, "Elevated helper completed.")
                : (false, "Elevated helper did not report a result.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (false, "Administrator elevation was cancelled.");
        }
        catch (Exception ex)
        {
            return (false, "Elevation failed: " + ex.Message);
        }
    }

    /// <summary>Opens the classic Windows Performance Options / Advanced system settings (pagefile etc.).</summary>
    public static bool OpenPerformanceOptions()
    {
        try
        {
            Process.Start(new ProcessStartInfo("SystemPropertiesPerformance.exe") { UseShellExecute = true });
            return true;
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo("rundll32.exe", "sysdm.cpl,Edit") { UseShellExecute = true });
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool OpenAdvancedSystemProperties()
    {
        try
        {
            Process.Start(new ProcessStartInfo("SystemPropertiesAdvanced.exe") { UseShellExecute = true });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
