using System.Diagnostics;
using System.Text.RegularExpressions;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>Resolves per-account overrides against global settings and formats window titles.</summary>
public static class LaunchPolicy
{
    public static readonly string[] Priorities = { "Normal", "BelowNormal", "Idle" };
    public static readonly string[] AccountPriorityOptions = { "", "Normal", "BelowNormal", "Idle" };
    public static readonly string[] AccountPresetOptions = { "", "Default", "Low", "Minimal", "Custom" };

    public static string NormalizePriority(string? value)
    {
        foreach (var p in Priorities)
            if (p.Equals((value ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return p;
        return "Normal";
    }

    public static string NormalizePreset(string? value)
    {
        foreach (var p in GraphicsPreset.Presets)
            if (p.Equals((value ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return p;
        return GraphicsPreset.Default;
    }

    public static ProcessPriorityClass ToPriorityClass(string? name) => name switch
    {
        "Idle" => ProcessPriorityClass.Idle,
        "BelowNormal" => ProcessPriorityClass.BelowNormal,
        _ => ProcessPriorityClass.Normal,
    };

    /// <summary>Account override wins when set; otherwise global settings apply.</summary>
    public static string ResolvePriority(string? global, string? accountOverride)
    {
        var o = (accountOverride ?? "").Trim();
        return o.Length > 0 ? NormalizePriority(o) : NormalizePriority(global);
    }

    /// <summary>Account override wins when set; otherwise global settings apply.</summary>
    public static string ResolveGraphicsPreset(string? global, string? accountOverride)
    {
        var o = (accountOverride ?? "").Trim();
        return o.Length > 0 ? NormalizePreset(o) : NormalizePreset(global);
    }

    private static readonly Regex TitleTokenRx = new(@"\{(label|slot|pid)\}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string FormatTitle(string? template, string label, int slot, int pid)
    {
        var t = string.IsNullOrWhiteSpace(template) ? AppInfo.DefaultWindowTitleTemplate : template;
        var result = TitleTokenRx.Replace(t, m => m.Groups[1].Value.ToLowerInvariant() switch
        {
            "label" => label,
            "slot" => slot.ToString(),
            "pid" => pid.ToString(),
            _ => m.Value,
        });
        return string.IsNullOrWhiteSpace(result) ? $"{label} · Slot {slot} · PID {pid}" : result;
    }
}
