using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>Normalizes settings loaded from older files and stamps the current schema version.</summary>
public static class SettingsMigration
{
    private static readonly string[] Themes = { "Dark", "Light" };
    private static readonly string[] LayoutModes = { "Auto", "Grid", "Cascade", "Custom" };
    private static readonly string[] Renderers = { "Auto", "D3D11", "Vulkan", "OpenGL" };
    private static readonly string[] Languages = { "en", "id", "tl" };
    private static readonly string[] AntiAfkActions = { "Space", "MicroClick" };
    private static readonly string[] MouseButtons = { "Left", "Right" };

    public static bool Migrate(AppSettings s)
    {
        bool changed = s.SettingsVersion != AppInfo.SettingsVersion;

        if (s.SavedLayout is null)
        {
            s.SavedLayout = new List<SlotRect>();
            changed = true;
        }

        changed |= ApplyCanonical(s.PerformanceProfile, PerformanceProfiles.Names, PerformanceProfiles.DefaultVisuals, v => s.PerformanceProfile = v);
        changed |= ApplyCanonical(s.CpuLimitMode, new[] { "Off", "PerAccount", "Total" }, "Off", v => s.CpuLimitMode = v);
        changed |= ApplyCanonical(s.MemoryPriority, new[] { "Normal", "Low", "VeryLow" }, "Normal", v => s.MemoryPriority = v);
        var normGpu = OsTweaks.NormalizeGpuPreference(s.GpuPreference);
        if (!string.Equals(normGpu, s.GpuPreference, StringComparison.Ordinal))
        {
            s.GpuPreference = normGpu;
            changed = true;
        }
        int normFps = GraphicsPreset.NormalizeFpsCap(s.FpsCap);
        if (normFps != s.FpsCap) { s.FpsCap = normFps; changed = true; }
        if (s.GlobalQualityLevel is < 0 or > 10) { s.GlobalQualityLevel = Math.Clamp(s.GlobalQualityLevel, 0, 10); changed = true; }
        s.CpuLimitPercent = Clamp(s.CpuLimitPercent, 1, 100, ref changed);
        s.ThermalCpuThresholdPercent = Clamp(s.ThermalCpuThresholdPercent, 10, 100, ref changed);
        s.ThermalTempThresholdC = Clamp(s.ThermalTempThresholdC, 30, 110, ref changed);
        s.MemorySweepIntervalSeconds = Clamp(s.MemorySweepIntervalSeconds, 5, 3600, ref changed);
        s.MemoryBrakeFreeMb = Clamp(s.MemoryBrakeFreeMb, 128, 65536, ref changed);
        s.MemoryBrakeProcessMb = Clamp(s.MemoryBrakeProcessMb, 256, 65536, ref changed);
        s.StaggerDelayMs = Clamp(s.StaggerDelayMs, 0, 60000, ref changed);

        changed |= ApplyCanonical(s.Theme, Themes, "Dark", v => s.Theme = v);
        changed |= ApplyCanonical(s.LayoutMode, LayoutModes, "Auto", v => s.LayoutMode = v);
        changed |= ApplyCanonical(s.GraphicsPreset, GraphicsPreset.Presets, GraphicsPreset.Default, v => s.GraphicsPreset = v);
        changed |= ApplyCanonical(s.GraphicsRenderer, Renderers, "Auto", v => s.GraphicsRenderer = v);
        changed |= ApplyCanonical(s.ProcessPriority, LaunchPolicy.Priorities, "Normal", v => s.ProcessPriority = v);
        changed |= ApplyCanonical(s.Language, Languages, "en", v => s.Language = v);
        changed |= ApplyCanonical(s.AntiAfkAction, AntiAfkActions, "Space", v => s.AntiAfkAction = v);
        changed |= ApplyCanonical(s.AutoTapButton, MouseButtons, "Left", v => s.AutoTapButton = v);

        if (s.FavoritePlaces is null) { s.FavoritePlaces = new List<FavoritePlace>(); changed = true; }
        s.FavoritePlaces = s.FavoritePlaces.Where(f => f != null && f.PlaceId > 0).ToList();
        if (s.ClientExecutable is null) { s.ClientExecutable = ""; changed = true; }
        if (s.DefaultProxyProtected is null) { s.DefaultProxyProtected = ""; changed = true; }
        if (s.DiscordWebhookProtected is null) { s.DiscordWebhookProtected = ""; changed = true; }
        if (s.TelegramTokenProtected is null) { s.TelegramTokenProtected = ""; changed = true; }
        if (s.TelegramChatId is null) { s.TelegramChatId = ""; changed = true; }

        if (string.IsNullOrWhiteSpace(s.WindowTitleTemplate))
        {
            s.WindowTitleTemplate = AppInfo.DefaultWindowTitleTemplate;
            changed = true;
        }

        s.MaxSlots = Clamp(s.MaxSlots, 1, 32, ref changed);
        s.RejoinDelaySeconds = Clamp(s.RejoinDelaySeconds, 1, 120, ref changed);
        s.MaxRejoinAttempts = Clamp(s.MaxRejoinAttempts, 0, 50, ref changed);
        s.LayoutColumns = Clamp(s.LayoutColumns, 0, 8, ref changed);
        s.LayoutRows = Clamp(s.LayoutRows, 0,8, ref changed);
        s.WindowWidth = Clamp(s.WindowWidth, 0, 7680, ref changed);
        s.WindowHeight = Clamp(s.WindowHeight, 0, 4320, ref changed);
        s.LayoutGap = Clamp(s.LayoutGap, 0, 40, ref changed);
        s.CustomRenderQuality = Clamp(s.CustomRenderQuality, 1, 10, ref changed);
        s.WaveSize = Clamp(s.WaveSize, 1, 50, ref changed);
        s.WaveDelaySeconds = Clamp(s.WaveDelaySeconds, 0, 120, ref changed);
        s.MaxRejoinsPerHour = Clamp(s.MaxRejoinsPerHour, 0, 200, ref changed);
        s.RejoinCooldownSeconds = Clamp(s.RejoinCooldownSeconds, 1, 600, ref changed);
        s.AntiAfkIntervalSeconds = Clamp(s.AntiAfkIntervalSeconds, 5, 3600, ref changed);
        s.FreezeThresholdChecks = Clamp(s.FreezeThresholdChecks, 2, 20, ref changed);
        s.AutoStopMinutes = Clamp(s.AutoStopMinutes, 0, 1440, ref changed);
        s.RollingRestartMinutes = Clamp(s.RollingRestartMinutes, 0, 1440, ref changed);
        s.AutoTrimIntervalSeconds = Clamp(s.AutoTrimIntervalSeconds, 15, 3600, ref changed);
        s.AutoTapIntervalMs = Clamp(s.AutoTapIntervalMs, 10, 60000, ref changed);
        s.AutoTapJitterPercent = Clamp(s.AutoTapJitterPercent, 0, 90, ref changed);
        s.AutoTapHoldMs = Clamp(s.AutoTapHoldMs, 0, 5000, ref changed);
        s.AutoTapXPercent = Clamp(s.AutoTapXPercent, 0, 100, ref changed);
        s.AutoTapYPercent = Clamp(s.AutoTapYPercent, 0, 100, ref changed);

        s.SettingsVersion = AppInfo.SettingsVersion;
        return changed;
    }

    private static bool ApplyCanonical(string? current, string[] allowed, string fallback, Action<string> set)
    {
        var trimmed = (current ?? "").Trim();
        foreach (var a in allowed)
        {
            if (!a.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(current, a, StringComparison.Ordinal))
            {
                set(a);
                return true;
            }
            return false;
        }
        set(fallback);
        return true;
    }

    private static int Clamp(int value, int min, int max, ref bool changed)
    {
        int c = Math.Clamp(value, min, max);
        if (c != value) changed = true;
        return c;
    }
}
