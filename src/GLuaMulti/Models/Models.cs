using System.Text.Json;
using System.Text.Json.Serialization;
using GLuaMulti.Core;

namespace GLuaMulti.Models;

public sealed class Account
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public long UserId { get; set; }

    /// <summary>DPAPI-protected .ROBLOSECURITY cookie (base64). The plain value is never persisted.</summary>
    public string CookieProtected { get; set; } = "";

    public string DefaultPlaceId { get; set; } = "";
    public string PrivateServerLink { get; set; } = "";

    /// <summary>Optional group/squad name used to select accounts for Play Hub launches.</summary>
    public string Squad { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Note { get; set; } = "";

    /// <summary>DPAPI-protected proxy URL for this account (ip:port[:user:pass] or http://user:pass@ip:port). Empty = use the default setting.</summary>
    public string ProxyProtected { get; set; } = "";

    /// <summary>Slot pin: 0 = any free slot, 1..32 = prefer that slot.</summary>
    public int PreferredSlot { get; set; }
    /// <summary>Empty = follow the global setting; otherwise Normal | BelowNormal | Idle.</summary>
    public string PriorityOverride { get; set; } = "";
    /// <summary>Empty = follow the global setting; otherwise Default | Low | Minimal | Custom.</summary>
    public string GraphicsPresetOverride { get; set; } = "";
    public string? LastStatus { get; set; }
    public DateTime? LastCheckedUtc { get; set; }
    public DateTime? LastUsedUtc { get; set; }

    [JsonIgnore]
    public string Cookie => Dpapi.Unprotect(CookieProtected);

    [JsonIgnore]
    public string Proxy => Dpapi.Unprotect(ProxyProtected);

    [JsonIgnore]
    public string Label => string.IsNullOrEmpty(Username)
        ? (UserId > 0 ? $"user{UserId}" : "(unnamed)")
        : Username;
}

public sealed class FavoritePlace
{
    public long PlaceId { get; set; }
    public string Name { get; set; } = "";
    public string Creator { get; set; } = "";
}

public sealed class MacroStep
{
    public int DelayMs { get; set; }
    /// <summary>Key | KeyUp | MouseDown | MouseUp | Wheel | WaitColor</summary>
    public string Type { get; set; } = "Key";
    public int Vk { get; set; }
    /// <summary>Normalized client coordinates 0..100 (percent of the target window client area).</summary>
    public double XPercent { get; set; }
    public double YPercent { get; set; }
    public string Button { get; set; } = "Left";
    public int WheelDelta { get; set; }
    /// <summary>WaitColor: absolute screen pixel and expected RGB (0xRRGGBB).</summary>
    public int ScreenX { get; set; }
    public int ScreenY { get; set; }
    public int Color { get; set; }
    public int Tolerance { get; set; } = 12;
    public int TimeoutMs { get; set; } = 15000;
}

public sealed class MacroDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Macro";
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public List<MacroStep> Steps { get; set; } = new();
}

/// <summary>Result of resolving a Play Hub target input.</summary>
public sealed class LaunchRequest
{
    public Account? Account { get; set; }
    public string Label => Account?.Label ?? "Manual";
    public long? PlaceId { get; set; }
    public string? JobId { get; set; }
    public PrivateServerTarget? PrivateServer { get; set; }
    /// <summary>Raw private server link resolved just before launching (used by multi-private split).</summary>
    public string? PrivateServerLink { get; set; }
    public string? FollowUserId { get; set; }
    /// <summary>Resolved destination (filled by the resolver).</summary>
    public PrivateServerTarget? ResolvedServer { get; set; }
    public string TargetText { get; set; } = "";
}

/// <summary>Saved window rectangle for one slot (used by the Custom layout mode).</summary>
public sealed class SlotRect
{
    public int Slot { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int W { get; set; }
    public int H { get; set; }
}

public sealed class AppSettings
{
    public int SettingsVersion { get; set; } = AppInfo.SettingsVersion;

    public string ClientFolder { get; set; } = "";

    public int MaxSlots { get; set; } = 8;
    public string DefaultPlaceId { get; set; } = "";
    public string DefaultPrivateServerLink { get; set; } = "";

    public bool AutoRejoin { get; set; } = true;
    public int RejoinDelaySeconds { get; set; } = 5;
    public int MaxRejoinAttempts { get; set; } = 5;
    public bool RenameWindowTitles { get; set; } = true;

    // Performance and launch behavior (app-side only; nothing is injected into Roblox).
    /// <summary>Normal | BelowNormal | Idle</summary>
    public string ProcessPriority { get; set; } = "Normal";
    public bool AutoFocusOnLaunch { get; set; } = true;
    public bool PauseUiWhenMinimized { get; set; } = true;
    public bool StartMinimized { get; set; }
    public bool ConfirmKillAll { get; set; } = true;
    public bool ConfirmOnExit { get; set; } = true;
    /// <summary>Tokens: {label}, {slot}, {pid}.</summary>
    public string WindowTitleTemplate { get; set; } = AppInfo.DefaultWindowTitleTemplate;

    /// <summary>Auto | Grid | Cascade | Custom</summary>
    public string LayoutMode { get; set; } = "Auto";
    public int LayoutColumns { get; set; }
    public int LayoutRows { get; set; }
    public int WindowWidth { get; set; }
    public int WindowHeight { get; set; }
    public int LayoutGap { get; set; } = 4;
    public bool AutoArrangeOnLaunch { get; set; } = true;
    public List<SlotRect> SavedLayout { get; set; } = new();

    /// <summary>Default | Low | Minimal | Custom</summary>
    public string GraphicsPreset { get; set; } = "Default";
    /// <summary>Auto | D3D11 | Vulkan | OpenGL</summary>
    public string GraphicsRenderer { get; set; } = "Auto";
    public bool GraphicsDisableDpiScale { get; set; }
    public bool ApplyGraphicsOnLaunch { get; set; } = true;

    // Options for the Custom graphics preset (same allowlisted flags as the built-in presets).
    public int CustomRenderQuality { get; set; } = 1;
    public bool CustomTextureLowest { get; set; } = true;
    public bool CustomDisableMsaa { get; set; } = true;
    public bool CustomDisableGrass { get; set; } = true;
    public bool CustomPauseVoxelizer { get; set; }
    public bool CustomGraySky { get; set; }
    public bool CustomReduceCsgDetail { get; set; }

    /// <summary>Dark | Light</summary>
    public string Theme { get; set; } = "Dark";
    /// <summary>UI language: en | id | tl (applies to the main window chrome/status labels).</summary>
    public string Language { get; set; } = "en";

    // Launch / Play Hub
    /// <summary>Empty = standard RobloxPlayerBeta.exe; otherwise a custom launcher (Bloxstrap/Fishstrap/Voidstrap/custom exe).</summary>
    public string ClientExecutable { get; set; } = "";
    public int WaveSize { get; set; } = 20;
    public int WaveDelaySeconds { get; set; } = 3;
    public List<FavoritePlace> FavoritePlaces { get; set; } = new();

    // Guard & auto-rejoin
    public bool RejoinOnKick { get; set; } = true;
    public int MaxRejoinsPerHour { get; set; } = 10;
    public int RejoinCooldownSeconds { get; set; } = 10;
    public bool AntiAfkEnabled { get; set; }
    public int AntiAfkIntervalSeconds { get; set; } = 180;
    /// <summary>Space | MicroClick</summary>
    public string AntiAfkAction { get; set; } = "Space";
    public bool PresenceWatchdogEnabled { get; set; }
    public bool FreezeWatchdogEnabled { get; set; }
    public int FreezeThresholdChecks { get; set; } = 3;
    public int AutoStopMinutes { get; set; }
    public int RollingRestartMinutes { get; set; }

    // Performance helpers (app-side only)
    public bool AutoTrimRam { get; set; }
    public int AutoTrimIntervalSeconds { get; set; } = 60;
    /// <summary>Apply Windows EcoQoS / efficiency mode to Roblox processes (best effort, app-side only).</summary>
    public bool EfficiencyMode { get; set; }

    // BloxCloner-style performance features (all explicit, reversible and app-side only).
    /// <summary>Default Visuals | Balanced 30 FPS | Silent Multi-Run | Feather Texture | Zero-GPU Stealth</summary>
    public string PerformanceProfile { get; set; } = "Default Visuals";
    /// <summary>0 = off (Roblox default); lowered caps only: 8, 10, 15, 30, 60. Never an FPS unlocker.</summary>
    public int FpsCap { get; set; }
    /// <summary>0 = leave Roblox's GraphicsQualityLevel alone; 1..10 overrides it in GlobalBasicSettings_13.xml.</summary>
    public int GlobalQualityLevel { get; set; }
    public bool AudioMute { get; set; }
    public bool FullMute { get; set; }
    /// <summary>Move heavy texture files to a backup folder (keeps brdfLUT/wangIndex/ui).</summary>
    public bool SmoothPlastic { get; set; }

    // Additional shader/texture flags for the Custom graphics preset.
    public bool CustomSkipMips { get; set; }
    public bool CustomDisablePostFx { get; set; }
    public bool CustomSkipHighResMips { get; set; }
    public bool CustomDisableShadows { get; set; }
    public bool CustomDisableWind { get; set; }

    // CPU ceiling with Job Objects, E-core pinning and thermal guard.
    /// <summary>Off | PerAccount | Total</summary>
    public string CpuLimitMode { get; set; } = "Off";
    public int CpuLimitPercent { get; set; } = 35;
    public bool ECorePin { get; set; }
    public bool BackgroundCorePin { get; set; }
    public bool ThermalGuardEnabled { get; set; }
    public bool CoolModeEnabled { get; set; }
    public int ThermalCpuThresholdPercent { get; set; } = 80;
    public int ThermalTempThresholdC { get; set; } = 85;

    // Memory tools.
    public bool MemorySweepEnabled { get; set; }
    public int MemorySweepIntervalSeconds { get; set; } = 15;
    public bool MemorySafetyBrakeEnabled { get; set; }
    public int MemoryBrakeFreeMb { get; set; } = 800;
    public int MemoryBrakeProcessMb { get; set; } = 1800;
    /// <summary>Normal | Low | VeryLow</summary>
    public string MemoryPriority { get; set; } = "Normal";
    public bool KernelStandbySweepEnabled { get; set; }

    // Launch / window integration.
    public bool StaggeredLaunchEnabled { get; set; }
    public int StaggerDelayMs { get; set; } = 1200;
    public bool ScreenOffOnLaunch { get; set; }
    /// <summary>Auto | HighPerformance | PowerSaving (UI labels: Auto / dGPU / iGPU)</summary>
    public string GpuPreference { get; set; } = "Auto";

    // Per-account / default proxy (DPAPI protected)
    public string DefaultProxyProtected { get; set; } = "";

    // Integrations (secrets are DPAPI protected)
    public bool DiscordEnabled { get; set; }
    public string DiscordWebhookProtected { get; set; } = "";
    public bool TelegramEnabled { get; set; }
    public string TelegramTokenProtected { get; set; } = "";
    public string TelegramChatId { get; set; } = "";
    public bool NotifyOnDisconnect { get; set; } = true;
    public bool NotifyOnRejoin { get; set; } = true;
    public bool NotifyOnExit { get; set; } = true;

    // Automation (P2; higher ban risk - disabled by default)
    public string AutoTapButton { get; set; } = "Left";
    public int AutoTapIntervalMs { get; set; } = 250;
    public int AutoTapJitterPercent { get; set; }
    public int AutoTapHoldMs { get; set; } = 30;
    public int AutoTapXPercent { get; set; } = 50;
    public int AutoTapYPercent { get; set; } = 50;

    /// <summary>Minimize to the system tray instead of the taskbar.</summary>
    public bool MinimizeToTray { get; set; }
    public bool EnableHotkeys { get; set; } = true;

    public AppSettings Clone() =>
        JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this)) ?? new AppSettings();

    /// <summary>Copies every value from another instance, keeping this object's identity
    /// (InstanceManager holds a reference to the live settings object).</summary>
    public void CopyFrom(AppSettings other)
    {
        var copy = other.Clone();
        foreach (var p in typeof(AppSettings).GetProperties())
            if (p.CanWrite) p.SetValue(this, p.GetValue(copy));
    }
}

public enum InstanceState
{
    Starting,
    InApp,
    Joining,
    InGame,
    Disconnected,
    Rejoining,
    Exited,
}

public sealed class LiveInstance
{
    public int Slot { get; init; }
    public string ExePath { get; init; } = "";
    public Guid? AccountId { get; init; }
    public string Label { get; init; } = "";
    public long? PlaceId { get; init; }
    public string? JobId { get; init; }
    public string? FollowUserId { get; init; }
    public string? PrivateServerId { get; init; }
    public string? PrivateServerLinkCode { get; init; }
    public string? PrivateServerAccessCode { get; init; }
    public int Pid { get; set; }
    public IntPtr Hwnd { get; set; }
    public DateTime StartedUtc { get; init; }
    public DateTime? WindowFoundUtc { get; set; }
    public DateTime? JoinedGameUtc { get; set; }
    public DateTime? DisconnectedUtc { get; set; }
    public InstanceState State { get; set; } = InstanceState.Starting;
    public string? LogFile { get; set; }
    public long LogOffset { get; set; }
    public int RejoinAttempts { get; set; }
    public bool UserStopRequested { get; set; }
    public bool RejoinPending { get; set; }
    public string StatusNote { get; set; } = "";
    public string WindowTitle { get; set; } = "";
    public DateTime? ExitedUtc { get; set; }

    // Guard / watchdog state
    public int? LastErrorCode { get; set; }
    public string LastErrorLabel { get; set; } = "";
    public bool RejoinBlocked { get; set; }
    public int HungChecks { get; set; }
    public int PresenceMisses { get; set; }
    public bool Ghosted { get; set; }
    public bool IsCustomClient { get; init; }
    public DateTime? LastMemoryTrimUtc { get; set; }
    public int? LastRejoinCode { get; set; }
    internal string ScaleMode { get; set; } = "";
    internal bool AffinityPinned { get; set; }
    internal ulong OriginalAffinity { get; set; }
    internal bool BackgroundPinned { get; set; }
    internal DateTime LastCpuTuneUtc { get; set; }
    internal bool CoolModeMarked { get; set; }
    internal long LastMemoryBrakeUtcTicks { get; set; }
    internal IntPtr CpuJob { get; set; }
    internal bool SharedCpuJobActive { get; set; }

    internal System.Diagnostics.Process? Process { get; set; }
    internal bool TitleRenamed { get; set; }
    internal DateTime DisconnectDetectedUtc { get; set; }
    internal bool DisconnectConfirmed { get; set; }
    internal DateTime PriorityAppliedUtc { get; set; }
    internal string? PriorityOverride { get; set; }
    internal DateTime LastHealthCheckUtc { get; set; }
}
