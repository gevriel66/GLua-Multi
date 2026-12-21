using System.Globalization;
using System.Text.RegularExpressions;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>
/// Applies lowered FPS caps, game quality and mute to Roblox's GlobalBasicSettings_13.xml.
/// The user's original file is always backed up once as *.gluamulti.bak and restored when
/// all overrides are turned off. Never unlocks FPS or touches arbitrary settings.
/// </summary>
public static class RobloxGlobalSettings
{
    public const string BackupSuffix = ".gluamulti.bak";
    public static readonly int[] QualityLevels = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };

    public static string ResolvePath(string? localAppDataOverride = null)
    {
        var local = string.IsNullOrWhiteSpace(localAppDataOverride)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataOverride!;
        return Path.Combine(local, "Roblox", "GlobalBasicSettings_13.xml");
    }

    public static bool HasActiveOverrides(AppSettings s) =>
        GraphicsPreset.NormalizeFpsCap(s.FpsCap) > 0 ||
        Math.Clamp(s.GlobalQualityLevel, 0, 10) > 0 ||
        s.AudioMute || s.FullMute;

    public static string Signature(AppSettings s) => string.Join("|",
        GraphicsPreset.NormalizeFpsCap(s.FpsCap), Math.Clamp(s.GlobalQualityLevel, 0, 10),
        s.AudioMute, s.FullMute);

    public static (bool Ok, string Detail) Apply(AppSettings s, string? localAppDataOverride = null)
    {
        var path = ResolvePath(localAppDataOverride);
        var backup = path + BackupSuffix;
        bool active = HasActiveOverrides(s);
        try
        {
            if (!File.Exists(path))
            {
                if (!active && File.Exists(backup))
                {
                    File.Copy(backup, path, overwrite: true);
                    File.Delete(backup);
                    return (true, "GlobalBasicSettings restored from backup.");
                }
                return (false, "GlobalBasicSettings_13.xml was not found.");
            }

            if (!active)
            {
                if (File.Exists(backup))
                {
                    File.Copy(backup, path, overwrite: true);
                    File.Delete(backup);
                    return (true, "GlobalBasicSettings restored to the user's original file.");
                }
                return (true, "GlobalBasicSettings unchanged (default).");
            }

            if (!File.Exists(backup)) File.Copy(path, backup);
            // Always start from the original backup so toggling an override off restores the user's value.
            string text = File.ReadAllText(backup);
            var parts = new List<string>();

            int cap = GraphicsPreset.NormalizeFpsCap(s.FpsCap);
            if (cap > 0)
            {
                text = SetElement(text, "int", "FramerateCap", cap.ToString(CultureInfo.InvariantCulture));
                parts.Add($"FramerateCap={cap}");
            }
            int quality = Math.Clamp(s.GlobalQualityLevel, 0, 10);
            if (quality > 0)
            {
                text = SetElement(text, "int", "GraphicsQualityLevel", quality.ToString(CultureInfo.InvariantCulture));
                parts.Add($"GraphicsQualityLevel={quality}");
            }
            if (s.AudioMute || s.FullMute)
            {
                text = SetElement(text, "float", "MasterVolume", "0");
                parts.Add("MasterVolume=0");
                if (s.FullMute)
                {
                    text = SetElement(text, "float", "MasterVolumeStudio", "0");
                    parts.Add("MasterVolumeStudio=0");
                }
            }

            File.WriteAllText(path, text);
            return (true, "GlobalBasicSettings: " + string.Join(", ", parts) + " (backup saved; restart clients to apply)");
        }
        catch (Exception ex)
        {
            return (false, "GlobalBasicSettings failed: " + ex.Message);
        }
    }

    private static string SetElement(string xml, string kind, string name, string value)
    {
        var pattern = $@"(<{kind}\s+name=""{Regex.Escape(name)}"">)[^<]*(</{kind}>)";
        var rx = new Regex(pattern, RegexOptions.CultureInvariant);
        if (rx.IsMatch(xml)) return rx.Replace(xml, m => m.Groups[1].Value + value + m.Groups[2].Value, 1);

        // Missing element -> insert inside <Properties>.</Properties>
        int idx = xml.IndexOf("</Properties>", StringComparison.Ordinal);
        if (idx < 0) return xml;
        string line = $"\t\t\t<{kind} name=\"{name}\">{value}</{kind}>\r\n\t\t";
        return xml.Insert(idx, line);
    }
}
