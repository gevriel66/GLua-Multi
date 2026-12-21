using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>Describes one boost profile preset (all values are applied explicitly to settings).</summary>
public sealed record PerformanceProfile(
    string Name,
    string Badge,
    string Summary,
    int FpsCap,
    string GraphicsPreset,
    int GlobalQualityLevel,
    bool AudioMute,
    bool FullMute,
    bool SmoothPlastic,
    bool CustomTextureLowest,
    bool CustomDisableMsaa,
    bool CustomDisableGrass,
    bool CustomPauseVoxelizer,
    bool CustomGraySky,
    bool CustomReduceCsgDetail,
    bool CustomSkipMips,
    bool CustomDisablePostFx,
    bool CustomSkipHighResMips,
    bool CustomDisableShadows,
    bool CustomDisableWind,
    string CpuLimitMode,
    int CpuLimitPercent,
    bool EfficiencyMode,
    bool ECorePin,
    bool BackgroundCorePin,
    bool ThermalGuardEnabled,
    bool CoolModeEnabled,
    bool AutoTrimRam,
    int AutoTrimIntervalSeconds,
    bool MemorySweepEnabled,
    int MemorySweepIntervalSeconds,
    bool MemorySafetyBrakeEnabled,
    string MemoryPriority,
    bool StaggeredLaunchEnabled,
    int StaggerDelayMs,
    bool ScreenOffOnLaunch)
{
    public int MemoryBrakeFreeMb { get; init; } = 800;
    public int MemoryBrakeProcessMb { get; init; } = 1800;
    public int ThermalCpuThresholdPercent { get; init; } = 85;
    public int ThermalTempThresholdC { get; init; } = 90;
    public bool KernelStandbySweepEnabled { get; init; }
}

/// <summary>
/// BloxCloner-style performance profiles. Every profile is a fixed, documented bundle of
/// app-side settings and Roblox-allowlisted flags; nothing is injected into the client.
/// </summary>
public static class PerformanceProfiles
{
    public const string DefaultVisuals = "Default Visuals";
    public const string Balanced30 = "Balanced 30 FPS";
    public const string SilentMultiRun = "Silent Multi-Run";
    public const string FeatherTexture = "Feather Texture";
    public const string ZeroGpuStealth = "Zero-GPU Stealth";

    public static readonly string[] Names =
    {
        DefaultVisuals, Balanced30, SilentMultiRun, FeatherTexture, ZeroGpuStealth,
    };

    private static readonly Dictionary<string, PerformanceProfile> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        [DefaultVisuals] = new(
            DefaultVisuals,
            "Default Visuals",
            "Roblox defaults with performance helpers off.",
            FpsCap: 0,
            GraphicsPreset: GraphicsPreset.Default,
            GlobalQualityLevel: 0,
            AudioMute: false, FullMute: false, SmoothPlastic: false,
            CustomTextureLowest: true, CustomDisableMsaa: true, CustomDisableGrass: true,
            CustomPauseVoxelizer: false, CustomGraySky: false, CustomReduceCsgDetail: false,
            CustomSkipMips: false, CustomDisablePostFx: false, CustomSkipHighResMips: false,
            CustomDisableShadows: false, CustomDisableWind: false,
            CpuLimitMode: "Off", CpuLimitPercent: 50, EfficiencyMode: false,
            ECorePin: false, BackgroundCorePin: false, ThermalGuardEnabled: false, CoolModeEnabled: false,
            AutoTrimRam: false, AutoTrimIntervalSeconds: 60,
            MemorySweepEnabled: false, MemorySweepIntervalSeconds: 15, MemorySafetyBrakeEnabled: false,
            MemoryPriority: "Normal",
            StaggeredLaunchEnabled: false, StaggerDelayMs: 1200, ScreenOffOnLaunch: false),

        [Balanced30] = new(
            Balanced30,
            "Balanced 30 FPS · Auto RAM Trim · Thermal Cap",
            "30 FPS cap, Low preset, 30 FPS cap in GlobalBasicSettings, auto RAM trim and thermal guard.",
            FpsCap: 30,
            GraphicsPreset: GraphicsPreset.Low,
            GlobalQualityLevel: 3,
            AudioMute: false, FullMute: false, SmoothPlastic: false,
            CustomTextureLowest: true, CustomDisableMsaa: true, CustomDisableGrass: true,
            CustomPauseVoxelizer: false, CustomGraySky: false, CustomReduceCsgDetail: false,
            CustomSkipMips: false, CustomDisablePostFx: false, CustomSkipHighResMips: false,
            CustomDisableShadows: false, CustomDisableWind: false,
            CpuLimitMode: "Off", CpuLimitPercent: 50, EfficiencyMode: false,
            ECorePin: false, BackgroundCorePin: false, ThermalGuardEnabled: true, CoolModeEnabled: false,
            AutoTrimRam: true, AutoTrimIntervalSeconds: 60,
            MemorySweepEnabled: true, MemorySweepIntervalSeconds: 30, MemorySafetyBrakeEnabled: true,
            MemoryPriority: "Low",
            StaggeredLaunchEnabled: true, StaggerDelayMs: 1200, ScreenOffOnLaunch: false)
        {
            ThermalCpuThresholdPercent = 88,
        },

        [SilentMultiRun] = new(
            SilentMultiRun,
            "15s Memory Sweep · Memory Safety Brake · Staggered Wave Launch",
            "15 FPS cap, efficiency mode, 15s memory sweep, safety brake, 50% CPU ceiling and staggered launch.",
            FpsCap: 15,
            GraphicsPreset: GraphicsPreset.Low,
            GlobalQualityLevel: 2,
            AudioMute: true, FullMute: false, SmoothPlastic: false,
            CustomTextureLowest: true, CustomDisableMsaa: true, CustomDisableGrass: true,
            CustomPauseVoxelizer: true, CustomGraySky: false, CustomReduceCsgDetail: false,
            CustomSkipMips: false, CustomDisablePostFx: false, CustomSkipHighResMips: false,
            CustomDisableShadows: false, CustomDisableWind: false,
            CpuLimitMode: "PerAccount", CpuLimitPercent: 50, EfficiencyMode: true,
            ECorePin: false, BackgroundCorePin: true, ThermalGuardEnabled: true, CoolModeEnabled: false,
            AutoTrimRam: true, AutoTrimIntervalSeconds: 60,
            MemorySweepEnabled: true, MemorySweepIntervalSeconds: 15, MemorySafetyBrakeEnabled: true,
            MemoryPriority: "Low",
            StaggeredLaunchEnabled: true, StaggerDelayMs: 1200, ScreenOffOnLaunch: false)
        {
            ThermalCpuThresholdPercent = 85,
        },

        [FeatherTexture] = new(
            FeatherTexture,
            "Skip Heavy Textures · Flat Smooth Plastic · 30 FPS Cap",
            "Custom low-detail flags, Smooth Plastic texture removal, audio mute and memory sweep.",
            FpsCap: 30,
            GraphicsPreset: GraphicsPreset.Custom,
            GlobalQualityLevel: 1,
            AudioMute: true, FullMute: false, SmoothPlastic: true,
            CustomTextureLowest: true, CustomDisableMsaa: true, CustomDisableGrass: true,
            CustomPauseVoxelizer: true, CustomGraySky: false, CustomReduceCsgDetail: true,
            CustomSkipMips: true, CustomDisablePostFx: true, CustomSkipHighResMips: true,
            CustomDisableShadows: true, CustomDisableWind: true,
            CpuLimitMode: "PerAccount", CpuLimitPercent: 55, EfficiencyMode: true,
            ECorePin: true, BackgroundCorePin: true, ThermalGuardEnabled: true, CoolModeEnabled: false,
            AutoTrimRam: true, AutoTrimIntervalSeconds: 45,
            MemorySweepEnabled: true, MemorySweepIntervalSeconds: 15, MemorySafetyBrakeEnabled: true,
            MemoryPriority: "Low",
            StaggeredLaunchEnabled: true, StaggerDelayMs: 1200, ScreenOffOnLaunch: false)
        {
            ThermalCpuThresholdPercent = 85,
        },

        [ZeroGpuStealth] = new(
            ZeroGpuStealth,
            "Zero-GPU Stealth · 8 FPS Cap · Screen Off · Full Mute · 35% CPU Ceiling · E-Core Pinning · Thermal Cap",
            "8 FPS cap, Minimal preset, Smooth Plastic, screen-off on launch, full mute, 35% Job Object CPU ceiling, E-core pinning, cool mode and safety brake.",
            FpsCap: 8,
            GraphicsPreset: GraphicsPreset.Minimal,
            GlobalQualityLevel: 1,
            AudioMute: true, FullMute: true, SmoothPlastic: true,
            CustomTextureLowest: true, CustomDisableMsaa: true, CustomDisableGrass: true,
            CustomPauseVoxelizer: true, CustomGraySky: true, CustomReduceCsgDetail: true,
            CustomSkipMips: true, CustomDisablePostFx: true, CustomSkipHighResMips: true,
            CustomDisableShadows: true, CustomDisableWind: true,
            CpuLimitMode: "PerAccount", CpuLimitPercent: 35, EfficiencyMode: true,
            ECorePin: true, BackgroundCorePin: true, ThermalGuardEnabled: true, CoolModeEnabled: true,
            AutoTrimRam: true, AutoTrimIntervalSeconds: 30,
            MemorySweepEnabled: true, MemorySweepIntervalSeconds: 15, MemorySafetyBrakeEnabled: true,
            MemoryPriority: "VeryLow",
            StaggeredLaunchEnabled: true, StaggerDelayMs: 2000, ScreenOffOnLaunch: true)
        {
            ThermalCpuThresholdPercent = 80,
            ThermalTempThresholdC = 85,
            KernelStandbySweepEnabled = false,
        },
    };

    public static string Normalize(string? name)
    {
        var trimmed = (name ?? "").Trim();
        foreach (var n in Names)
            if (n.Equals(trimmed, StringComparison.OrdinalIgnoreCase)) return n;
        return DefaultVisuals;
    }

    public static PerformanceProfile Get(string? name) => Map[Normalize(name)];

    public static string Describe(string? name) => Get(name).Badge;

    public static string Capabilities(string? name) => Get(name).Summary;

    /// <summary>
    /// Applies every field owned by the chosen profile to the settings object. Fields that are
    /// not part of any profile (window layout, auto-rejoin, proxy, GPU preference, etc.) are
    /// left untouched.
    /// </summary>
    public static PerformanceProfile ApplyToSettings(AppSettings s, string name)
    {
        var p = Get(name);
        s.PerformanceProfile = p.Name;
        s.FpsCap = GraphicsPreset.NormalizeFpsCap(p.FpsCap);
        s.GraphicsPreset = p.GraphicsPreset;
        s.GlobalQualityLevel = Math.Clamp(p.GlobalQualityLevel, 0, 10);
        s.AudioMute = p.AudioMute;
        s.FullMute = p.FullMute;
        s.SmoothPlastic = p.SmoothPlastic;

        s.CustomRenderQuality = 1;
        s.CustomTextureLowest = p.CustomTextureLowest;
        s.CustomDisableMsaa = p.CustomDisableMsaa;
        s.CustomDisableGrass = p.CustomDisableGrass;
        s.CustomPauseVoxelizer = p.CustomPauseVoxelizer;
        s.CustomGraySky = p.CustomGraySky;
        s.CustomReduceCsgDetail = p.CustomReduceCsgDetail;
        s.CustomSkipMips = p.CustomSkipMips;
        s.CustomDisablePostFx = p.CustomDisablePostFx;
        s.CustomSkipHighResMips = p.CustomSkipHighResMips;
        s.CustomDisableShadows = p.CustomDisableShadows;
        s.CustomDisableWind = p.CustomDisableWind;

        s.CpuLimitMode = p.CpuLimitMode;
        s.CpuLimitPercent = Math.Clamp(p.CpuLimitPercent, 1, 100);
        s.EfficiencyMode = p.EfficiencyMode;
        s.ECorePin = p.ECorePin;
        s.BackgroundCorePin = p.BackgroundCorePin;
        s.ThermalGuardEnabled = p.ThermalGuardEnabled;
        s.CoolModeEnabled = p.CoolModeEnabled;
        s.ThermalCpuThresholdPercent = p.ThermalCpuThresholdPercent;
        s.ThermalTempThresholdC = p.ThermalTempThresholdC;

        s.AutoTrimRam = p.AutoTrimRam;
        s.AutoTrimIntervalSeconds = p.AutoTrimIntervalSeconds;
        s.MemorySweepEnabled = p.MemorySweepEnabled;
        s.MemorySweepIntervalSeconds = p.MemorySweepIntervalSeconds;
        s.MemorySafetyBrakeEnabled = p.MemorySafetyBrakeEnabled;
        s.MemoryBrakeFreeMb = p.MemoryBrakeFreeMb;
        s.MemoryBrakeProcessMb = p.MemoryBrakeProcessMb;
        s.MemoryPriority = p.MemoryPriority;
        s.KernelStandbySweepEnabled = p.KernelStandbySweepEnabled;

        s.StaggeredLaunchEnabled = p.StaggeredLaunchEnabled;
        s.StaggerDelayMs = p.StaggerDelayMs;
        s.ScreenOffOnLaunch = p.ScreenOffOnLaunch;
        return p;
    }
}
