using System.Diagnostics;
using System.Text.Json;
using Microsoft.Win32;

namespace GLuaMulti.Core;

/// <summary>
/// One-click pagefile expand/restore and elevated OS helpers. Changes are written to the
/// documented HKLM memory-management registry value with a JSON backup in app data and take
/// effect after a Windows restart. All writes require administrator rights and are reversible.
/// </summary>
public static class PagefileTools
{
    private const string MemoryMgmtKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
    public const string PagefileBackupName = "pagefile_backup.json";
    public const string ElevatedResultName = "elevated_result.txt";
    public const string ApplyPagefileArg = "--apply-pagefile";
    public const string RestorePagefileArg = "--restore-pagefile";
    public const string StandbySweepArg = "--standby-sweep";
    public const string PageCombiningOnArg = "--pagecombining-on";
    public const string PageCombiningOffArg = "--pagecombining-off";
    public static readonly string[] HelperArgs =
    {
        ApplyPagefileArg, RestorePagefileArg, StandbySweepArg, PageCombiningOnArg, PageCombiningOffArg,
    };

    public static bool IsHelperArg(string? arg) =>
        !string.IsNullOrEmpty(arg) && HelperArgs.Contains(arg, StringComparer.OrdinalIgnoreCase);

    public sealed class PagefileBackup
    {
        public DateTime CapturedUtc { get; set; } = DateTime.UtcNow;
        public List<string> PagingFiles { get; set; } = new();
    }

    public static string BackupPath => Path.Combine(Storage.Dir, PagefileBackupName);
    public static string ElevatedResultPath => Path.Combine(Storage.Dir, ElevatedResultName);

    public static (int InitialMb, int MaxMb) RecommendSizes(int totalRamMb)
    {
        int ram = Math.Max(1024, totalRamMb);
        int initial = Math.Clamp(ram / 2, 4096, 32768);
        int max = Math.Clamp((int)Math.Round(ram * 1.5), 8192, 65536);
        if (max < initial) max = initial;
        return (initial, max);
    }

    public static (bool Ok, string Detail, List<string> Entries) ReadPagingFiles()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(MemoryMgmtKey);
            var raw = key?.GetValue("PagingFiles") as string[] ?? Array.Empty<string>();
            var entries = raw.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
            if (entries.Count == 0) entries.Add(@"?:\pagefile.sys");
            return (true, string.Join("; ", entries), entries);
        }
        catch (Exception ex)
        {
            return (false, "Could not read PagingFiles: " + ex.Message, new List<string>());
        }
    }

    public static bool HasBackup => File.Exists(BackupPath);

    public static (bool Ok, string Detail) ApplyExpandedCore()
    {
        if (!OsTweaks.IsAdministrator())
            return (false, "Administrator rights are required to change the pagefile.");
        try
        {
            var (ok, detail, current) = ReadPagingFiles();
            if (!ok) return (false, detail);

            if (!File.Exists(BackupPath))
            {
                Directory.CreateDirectory(Storage.Dir);
                File.WriteAllText(BackupPath,
                    JsonSerializer.Serialize(new PagefileBackup { PagingFiles = current }, new JsonSerializerOptions { WriteIndented = true }));
            }

            var mem = MemoryTools.GetSnapshot();
            var (initial, max) = RecommendSizes(mem.TotalMb);
            string drive = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            string entry = $"{drive.TrimEnd('\\')}\\pagefile.sys {initial} {max}";

            using var key = Registry.LocalMachine.OpenSubKey(MemoryMgmtKey, writable: true);
            if (key == null)
                return (false, "Could not open the memory-management registry key.");
            key.SetValue("PagingFiles", new[] { entry }, RegistryValueKind.MultiString);
            return (true, $"Pagefile set to {entry} (backup saved; restart Windows to apply).");
        }
        catch (Exception ex)
        {
            return (false, "Pagefile expand failed: " + ex.Message);
        }
    }

    public static (bool Ok, string Detail) RestoreCore()
    {
        if (!OsTweaks.IsAdministrator())
            return (false, "Administrator rights are required to restore the pagefile.");
        try
        {
            List<string> entries = new() { @"?:\pagefile.sys" };
            bool hadBackup = File.Exists(BackupPath);
            if (hadBackup)
            {
                var backup = JsonSerializer.Deserialize<PagefileBackup>(File.ReadAllText(BackupPath));
                if (backup?.PagingFiles is { Count: > 0 }) entries = backup.PagingFiles;
            }
            using var key = Registry.LocalMachine.OpenSubKey(MemoryMgmtKey, writable: true);
            if (key == null) return (false, "Could not open the memory-management registry key.");
            key.SetValue("PagingFiles", entries.ToArray(), RegistryValueKind.MultiString);
            if (hadBackup) File.Delete(BackupPath);
            return (true, $"Pagefile restored to {string.Join("; ", entries)}" +
                          (hadBackup ? " (backup removed)." : " (Windows system-managed). Restart Windows to apply."));
        }
        catch (Exception ex)
        {
            return (false, "Pagefile restore failed: " + ex.Message);
        }
    }

    public static (bool Ok, string Detail) ApplyExpanded() => RunElevatedIfNeeded(ApplyPagefileArg, ApplyExpandedCore);
    public static (bool Ok, string Detail) Restore() => RunElevatedIfNeeded(RestorePagefileArg, RestoreCore);

    public static (bool Ok, string Detail) EnablePageCombining(bool enabled) =>
        RunElevatedIfNeeded(enabled ? PageCombiningOnArg : PageCombiningOffArg, () => SetPageCombiningCore(enabled));

    public static (bool Ok, string Detail) SetPageCombiningCore(bool enabled)
    {
        if (!OsTweaks.IsAdministrator())
            return (false, "Administrator rights are required to change page combining.");
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(MemoryMgmtKey, writable: true);
            if (key == null) return (false, "Could not open the memory-management registry key.");
            key.SetValue("EnablePageCombining", enabled ? 1 : 0, RegistryValueKind.DWord);
            return (true, $"Kernel page combining {(enabled ? "enabled" : "disabled")} (restart Windows to apply).");
        }
        catch (Exception ex)
        {
            return (false, "Page combining change failed: " + ex.Message);
        }
    }

    public static bool? GetPageCombining()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(MemoryMgmtKey);
            var v = key?.GetValue("EnablePageCombining");
            if (v is int i) return i != 0;
            return null;
        }
        catch
        {
            return null;
        }
    }

    private static (bool Ok, string Detail) RunElevatedIfNeeded(string arg, Func<(bool Ok, string Detail)> local)
    {
        if (OsTweaks.IsAdministrator()) return local();
        return OsTweaks.RunElevatedHelper(arg);
    }

    /// <summary>Executed by the elevated helper process (see Program.Main).</summary>
    public static (bool Ok, string Detail) RunHelperArg(string arg)
    {
        (bool Ok, string Detail) result = arg switch
        {
            ApplyPagefileArg => ApplyExpandedCore(),
            RestorePagefileArg => RestoreCore(),
            StandbySweepArg => MemoryTools.PurgeStandbyList(alsoEmptyWorkingSets: true),
            PageCombiningOnArg => SetPageCombiningCore(true),
            PageCombiningOffArg => SetPageCombiningCore(false),
            _ => (false, "Unknown helper argument: " + arg),
        };
        try
        {
            Directory.CreateDirectory(Storage.Dir);
            File.WriteAllText(ElevatedResultPath, (result.Ok ? "OK\n" : "FAIL\n") + result.Detail);
        }
        catch { /* caller still gets the exit code */ }
        return result;
    }
}
