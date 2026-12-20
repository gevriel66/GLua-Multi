using System.Text.Encodings.Web;
using System.Text.Json;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>Versioned JSON files in %APPDATA%\GLuaMulti (settings.json + accounts.json).</summary>
public static class Storage
{
    public static string Dir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GLuaMulti");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed class AccountsFile
    {
        public int Version { get; set; } = AppInfo.AccountsVersion;
        public List<Account> Accounts { get; set; } = new();
    }

    public static AppSettings LoadSettings()
    {
        try
        {
            var p = Path.Combine(Dir, "settings.json");
            if (File.Exists(p))
            {
                var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(p), JsonOpts) ?? new AppSettings();
                if (SettingsMigration.Migrate(s))
                {
                    try { SaveSettings(s); } catch { /* migration will retry next start */ }
                }
                return s;
            }
        }
        catch
        {
            // corrupt file -> defaults
        }
        return new AppSettings();
    }

    public static void SaveSettings(AppSettings s) => Save("settings.json", s);

    public static List<Account> LoadAccounts()
    {
        try
        {
            var p = Path.Combine(Dir, "accounts.json");
            if (!File.Exists(p)) return new List<Account>();
            var raw = File.ReadAllText(p).Trim();
            if (raw.Length == 0) return new List<Account>();

            List<Account>? list;
            bool legacy = raw.StartsWith('[');
            if (legacy)
            {
                list = JsonSerializer.Deserialize<List<Account>>(raw, JsonOpts);
            }
            else
            {
                list = JsonSerializer.Deserialize<AccountsFile>(raw, JsonOpts)?.Accounts;
            }

            var result = (list ?? new List<Account>()).Where(a => a != null).ToList();
            bool changed = legacy;
            foreach (var a in result) changed |= NormalizeAccount(a);

            // Rewrite old array format / fixed fields as the current versioned wrapper.
            if (changed)
            {
                try { SaveAccounts(result); } catch { /* best effort */ }
            }
            return result;
        }
        catch
        {
            // corrupt file -> empty list
            return new List<Account>();
        }
    }

    public static void SaveAccounts(List<Account> accounts)
    {
        foreach (var a in accounts) NormalizeAccount(a);
        Save("accounts.json", new AccountsFile { Version = AppInfo.AccountsVersion, Accounts = accounts });
        TryRestrictAcl(Path.Combine(Dir, "accounts.json"));
    }

    // ------------------------------------------------------------------ macros (no secrets, plain JSON)

    public static List<MacroDefinition> LoadMacros()
    {
        try
        {
            var p = Path.Combine(Dir, "macros.json");
            if (!File.Exists(p)) return new List<MacroDefinition>();
            return JsonSerializer.Deserialize<List<MacroDefinition>>(File.ReadAllText(p), JsonOpts) ?? new List<MacroDefinition>();
        }
        catch
        {
            return new List<MacroDefinition>();
        }
    }

    public static void SaveMacros(List<MacroDefinition> macros) => Save("macros.json", macros);

    private static bool NormalizeAccount(Account a)
    {
        bool changed = false;

        if (a.Username is null) { a.Username = ""; changed = true; }
        if (a.DisplayName is null) { a.DisplayName = ""; changed = true; }
        if (a.CookieProtected is null) { a.CookieProtected = ""; changed = true; }
        if (a.DefaultPlaceId is null) { a.DefaultPlaceId = ""; changed = true; }
        if (a.PrivateServerLink is null) { a.PrivateServerLink = ""; changed = true; }
        if (a.Squad is null) { a.Squad = ""; changed = true; }
        if (a.Tag is null) { a.Tag = ""; changed = true; }
        if (a.Note is null) { a.Note = ""; changed = true; }
        if (a.ProxyProtected is null) { a.ProxyProtected = ""; changed = true; }
        a.Squad = a.Squad.Trim();
        a.Tag = a.Tag.Trim();
        if (a.PriorityOverride is null) { a.PriorityOverride = ""; changed = true; }
        if (a.GraphicsPresetOverride is null) { a.GraphicsPresetOverride = ""; changed = true; }

        if (!string.IsNullOrWhiteSpace(a.PriorityOverride))
        {
            bool valid = LaunchPolicy.Priorities.Any(p => p.Equals(a.PriorityOverride.Trim(), StringComparison.OrdinalIgnoreCase));
            var next = valid ? LaunchPolicy.NormalizePriority(a.PriorityOverride) : "";
            if (!string.Equals(next, a.PriorityOverride, StringComparison.Ordinal)) { a.PriorityOverride = next; changed = true; }
        }

        if (!string.IsNullOrWhiteSpace(a.GraphicsPresetOverride))
        {
            bool valid = GraphicsPreset.Presets.Any(p => p.Equals(a.GraphicsPresetOverride.Trim(), StringComparison.OrdinalIgnoreCase));
            var next = valid ? LaunchPolicy.NormalizePreset(a.GraphicsPresetOverride) : "";
            if (!string.Equals(next, a.GraphicsPresetOverride, StringComparison.Ordinal)) { a.GraphicsPresetOverride = next; changed = true; }
        }

        int slot = Math.Clamp(a.PreferredSlot, 0, 32);
        if (slot != a.PreferredSlot) { a.PreferredSlot = slot; changed = true; }
        return changed;
    }

    private static void Save<T>(string fileName, T value)
    {
        Directory.CreateDirectory(Dir);
        var p = Path.Combine(Dir, fileName);
        var tmp = p + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, JsonOpts));
        File.Move(tmp, p, overwrite: true);
    }

    /// <summary>Limits accounts.json to the current user (contents are DPAPI-encrypted anyway).</summary>
    private static void TryRestrictAcl(string path)
    {
        try
        {
            var fi = new FileInfo(path);
            var rule = new System.Security.AccessControl.FileSecurity();
            rule.SetAccessRuleProtection(true, false);
            var user = System.Security.Principal.WindowsIdentity.GetCurrent().User;
            if (user != null)
                rule.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(user,
                    System.Security.AccessControl.FileSystemRights.FullControl,
                    System.Security.AccessControl.AccessControlType.Allow));
            fi.SetAccessControl(rule);
        }
        catch
        {
            // ACL hardening is best effort.
        }
    }
}
