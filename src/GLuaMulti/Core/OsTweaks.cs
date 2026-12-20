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

    /// <summary>Writes the per-user Windows Graphics preference (HKCU) for the given exe path.</summary>
    public static (bool Ok, string Detail) PreferHighPerformanceGpu(string exePath, bool enabled)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                return (false, "RobloxPlayerBeta.exe was not found.");
            using var key = Registry.CurrentUser.CreateSubKey(GpuPrefKey, writable: true);
            if (key == null) return (false, "Could not open the per-user GPU preferences key.");
            if (enabled)
                key.SetValue(exePath, "GpuPreference=2;", RegistryValueKind.String);
            else
                key.DeleteValue(exePath, throwOnMissingValue: false);
            return (true, enabled
                ? "Set Windows Graphics preference to High performance for this exe (HKCU)."
                : "Removed the per-user GPU preference (Windows default).");
        }
        catch (Exception ex)
        {
            return (false, "Could not update GPU preference: " + ex.Message);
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
