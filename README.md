<p align="center">
  <img src="assets/glua-logo.png" alt="GLua" width="150">
</p>

# GLua Multi - Instance Manager

[GLua](https://glua.app/) · [Discord](https://discord.gg/glua)

Windows desktop app (C# WinForms, .NET 8, single-file exe) for running several Roblox instances
side by side from the same client folder (`RobloxPlayerBeta.exe`), with cookie-based accounts,
Play Hub batch launching, monitoring, guard options, window layouts, Multi-View and opt-in
automation.

- **Download:** [Latest release](https://github.com/gevriel66/GLua-Multi/releases/latest) -
  `GLuaMulti-<version>-portable.zip` (or standalone `GLuaMulti-<version>.exe`) with
  `SHA256SUMS.txt`
- **Source:** `src\GLuaMulti\`
- **Core tests (no GUI):** `tests\CoreSmoke\`
- **Research / validation scripts:** `tools\research\` (historical probes, not needed to run the app)

> **Warning:** running multiple instances this way violates Roblox's Terms of Service and can get
> accounts banned. Automation (Anti-AFK, Auto Tap, Input Clone, macros) carries an even higher ban
> risk. Use at your own risk, preferably not on your main account.
>
> GLua Multi is an independent community project by GLua and is not affiliated with or endorsed by
> Roblox Corporation. It does not inject code, read process memory, steal cookies, unlock FPS or
> use unlisted/free-form Fast Flags (FPS caps are lowered caps only).

## Features

### Accounts & Play Hub

- **Multi-instance:** launch up to `MaxSlots` (default 8) instances side by side. Each instance
  gets its own slot, unique window title (`Account · Slot N · PID xxxx`), and can be focused or
  killed individually.
- **Account management:** store accounts with DPAPI-encrypted `.ROBLOSECURITY` cookies; validate a
  cookie and fill in username / User ID automatically. Cookies never leave your machine except to
  Roblox endpoints, and are never written in plaintext.
- **Organization:** squad/group, tag and note per account; per-account proxy override; preferred
  slot, process priority and graphics preset overrides.
- **Bulk cookie import:** read a `.txt` file with one cookie per line (also accepts
  `username----cookie`, tab/space separated lines and browser-style dumps), validate each cookie,
  and de-duplicate by User ID.
- **Refresh all / Clean expired:** re-validate every cookie (using the account/default proxy) and
  remove accounts whose last check failed.
- **Play Hub:** one dialog for batch launches:
  - **Place / URL / share link (auto):** numeric place ID, `roblox.com/games/...` URL, or a private
    server share link.
  - **Job ID:** launch every selected account into one specific server (`placeId|jobId` also works).
  - **Join Friend:** follow a numeric friend user ID; if no place is given, the friend's presence
    supplies it.
  - **Private servers (multi-link split):** paste one link per line and distribute accounts using
    Balanced (round-robin), Max per server (cap per server) or One per line. Extra accounts stay
    unassigned instead of silently joining the wrong server.
  - **Favorites:** resolve a target to see name/creator, save it, and reuse it later.
  - **Squads and waves:** check a whole squad, then launch in waves of `WaveSize` with
    `WaveDelaySeconds` between batches.
- **Server Radar:** list public servers for a place, sort by lowest reported ping, filter by a ping
  threshold, join one server, or rotate all idle accounts across the lowest-ping servers in waves.

### Guards & monitoring

- **Launch into a place:** request an auth ticket through Roblox's official authentication-ticket
  endpoint and start the client with the `roblox-player:` launch URI.
- **Private servers:** per-account or default link (modern `roblox.com/share?code=...&type=Server`
  and legacy invite links), resolved through Roblox's share-link endpoint.
- **Monitoring:** per-instance state (Starting / In app / Joining / In game / Disconnected /
  Rejoining / Exited), uptime, PID, mapped log file and event notes.
- **Error-code-aware auto-rejoin:** parses Roblox disconnect/error codes (256–287). Non-retryable
  errors (update required, moderation, auth failure, region/parental blocks) stop auto-rejoin;
  retryable ones rejoin after the configured delay. Per-account max rejoins/hour and cooldown are
  enforced. Manual **Rejoin now** resets the attempt counter and bypasses the cooldown.
- **Anti-AFK pulse:** posts Space (or a small center click) to in-game windows every N seconds.
- **Presence watchdog:** checks Roblox presence every ~45s for accounts with a user ID; three
  consecutive offline results mark the instance as ghosted and trigger a rejoin if enabled.
- **Freeze watchdog:** detects not-responding windows and restarts the instance after N checks.
- **Scheduled auto-stop:** kills all instances after N minutes.
- **Rolling restart:** recycles the oldest running instance once per interval, one at a time.

### Windows, performance & UI

- **Window tools:** focus, kill one / kill all, manual rejoin, and an **Arrange** menu with
  Auto (fit screen), fixed grids (2 columns, 3 columns, 2×2, 3×3), Cascade, and Save/Apply current
  positions. Windows can be resized below Roblox's normal 816×638 minimum (practical minimum
  480×320), so a 3×3 grid fits on a 1080p work area.
- **Per-window actions:** toggle borderless, ghost/hide, quick zoom (640×360 compact corner,
  F7), Turbo compact (320×180), Micro Stamp (240×150), turn off/restore all screens, hide/show
  the Windows taskbar, move to the next monitor, trim RAM.
- **Multi-View:** a grid of live DWM thumbnails of every running window with per-tile actions and
  double-click focus. Read-only DWM composites - nothing is injected into the client.
- **Graphics presets & lowered FPS caps:** Default / Low / Minimal / Custom using only flags from
  Roblox's published allowlist, renderer choice (Auto / D3D11 / Vulkan / OpenGL), an optional
  disable-DPI scaling flag and extra Custom toggles (texture mips, post-processing, high-res mips,
  shadows, wind). Lowered FPS caps (8 / 10 / 15 / 30 / 60, or off), game quality and mute / full
  mute are written to `GlobalBasicSettings_13.xml` with a one-time `*.gluamulti.bak` backup and
  restored when disabled. Existing Fast Flag files are backed up once (`*.gluamulti.bak`) and
  restored when switching back to Default. No FPS unlocker and no free-form/unlisted flags.
- **Boost profiles:** one-click fixed bundles (Default Visuals, Balanced 30 FPS, Silent Multi-Run,
  Feather Texture, Zero-GPU Stealth) applied to Settings, graphics files, GlobalBasicSettings and
  Smooth Plastic state, then retuned on running instances. Every field remains visible and
  editable in Settings.
- **Smooth Plastic:** moves heavy `.png`/`.dds` textures from `content\textures` and
  `PlatformContent\pc\textures` into a local `.gluamulti-smooth-plastic` backup folder (preserving
  `brdfLUT.dds`, `wangIndex.dds` and `ui`) and restores them from its manifest when turned off.
- **CPU & thermal controls:** Windows Job Object hard CPU ceilings (Off / PerAccount / Total with
  fallback), E-core pinning on detected hybrid CPUs, background core pinning for
  minimized/ghosted windows, Thermal Guard (EcoQoS + Idle priority + CPU cap when hot) and Cool
  Mode (earlier thresholds and stronger throttling), all restored on cooldown or when disabled.
  Includes staggered launch spacing and optional screen-off on launch.
- **Memory & hardware tools:** auto-trim, manual trim, Deep RAM sweep, periodic memory sweep
  (configurable, default 15s), Memory Safety Brake under low RAM or per-process pressure (restores
  memory priority/EcoQoS after pressure clears), memory priority (`Normal` / `Low` / `VeryLow`),
  Roblox temp-cache flush, old log cleanup, optional elevated kernel standby sweep, and a hardware
  scan with CPU/hybrid-core topology, GPU/VRAM (DXGI), RAM, pagefile, disk free space, bottleneck
  and per-profile safe-slot estimates.
- **OS tweaks (optional, best effort):** per-user Windows Graphics preference (Auto / dGPU / iGPU)
  for the client exe; pagefile expand/restore with `pagefile_backup.json`, page-combining toggle
  and kernel standby sweep through explicit UAC-elevated helpers; plus links to Windows
  Performance Options / Advanced System Properties. Admin-only changes are never written silently,
  and pagefile/page-combining changes note that a Windows restart is required.
- **Redesigned interface:** warm ink/gold dark and parchment light themes matching glua.app, a
  card-based Main window with account/instance tables, Lucide icon buttons, grouped Settings
  sidebar (Workspace, Performance, Automation, Connections), a staged Account dialog with a
  cookie-help side panel (steps, full-access warning, DPAPI note), and a first-run onboarding
  checklist (choose client folder, add account, launch) shown instead of empty tables. Onboarding
  can be skipped with **Skip for now** and stays hidden until needed again (`onboarding.done`).
- **Themes & languages:** Dark/Light themes; English, Indonesian and Filipino UI strings.
- **Tray & hotkeys:** minimize to tray and global F6–F10 hotkeys (toggleable).
- **Guide & Safety:** built-in guidebook covering setup, cookies, Play Hub, guards, performance,
  Windows tools and safety limits; available from the header, onboarding and Tools.
- **Diagnostics:** copy a plain-text report (app/client version, OS, layout/graphics summary,
  running instances; never cookies or private server links).

### Integrations, vault & automation

- **Notifications (opt-in):** Discord webhook and/or Telegram bot messages on disconnect, rejoin
  and exit. Secrets are DPAPI-encrypted and notifications never include cookies or private server
  links.
- **Proxy support:** per-account or global default proxy (`ip:port`, `ip:port:user:pass`,
  `http://user:pass@host:port`) for app-side Roblox API calls. Roblox game traffic does not read
  this setting - use Windows/VPN proxying if you need per-game proxying.
- **Encrypted vault:** export/import accounts, favorites and macros as a password-protected
  `.gluavault` file (PBKDF2-SHA256 100,000 iterations + AES-256-GCM). Import merges by User ID /
  username and never writes plaintext cookies to disk.
- **Automation (high ban risk, off by default):** F6 Auto Tap, F8 Input Clone, F9/F10 macro
  recorder & playback (relative keys/clicks plus pixel-trigger `WaitColor` steps added from
  **Tools → Macros**).
- **Custom launcher support:** optional user-supplied launcher executable started as
  `<exe> -app <launch URI>` (never downloaded or bundled).

No DLL injection, no process-memory writes, no cookie stealing, no FPS unlockers (lowered caps
only), and no free-form/unlisted Fast Flags. Input helpers use posted window messages and
documented Win32 hooks.

## How to use

1. Download the release zip, extract it and run `GLuaMulti.exe`.
2. On first run, the onboarding checklist replaces the empty tables: **Choose folder...**, **Add
   account**, then **Launch**. You can also click the client chip at the top to change the folder
   (GLua Multi looks for the folder containing `RobloxPlayerBeta.exe` next to the app, in a sibling
   `WEAO-LIVE-WindowsPlayer-*` folder, or in the official install under
   `%LOCALAPPDATA%\Roblox\Versions`), or set it in **Settings → General**. Use **Skip for now** to
   hide onboarding.
3. **Add account** opens a staged form: paste the `.ROBLOSECURITY` cookie on the left (with a
   cookie-help side panel, full-access warning and DPAPI note), optionally expand **Per-account
   overrides** or **Organization, notes & proxy**, fill in default place ID, private server link,
   squad/tag/note and proxy, and leave "Validate cookie with Roblox" checked so username and User ID
   are filled in. Click **Save account**.
4. Select an account and click **Launch selected** (or **Launch all**). If no place ID or private
   server link is set when launching manually, the app asks for a place ID (leave empty to open the
   app home without auto-login).
5. **Play Hub** opens the batch launcher: pick a mode, paste targets/links, check accounts (or a
   squad), choose wave size/delay, then **Launch**.
6. **Tools → Launch manual client** opens an instance without an account (app home / manual login).
7. Use the Accounts and Running instances card toolbars for **Add account**, **Import cookies...**,
   **Check cookie**, **Edit**, **Remove**, **Refresh all**, **Clean expired**, **Arrange**,
   **Multi-View**, **Focus**, **Rejoin now**, **Kill**, **Kill all**, **Auto-rejoin on disconnect**,
   and **Rename window titles**. Right-click an instance for borderless, ghost, quick zoom (F7),
   Turbo compact, Micro Stamp, turn off/restore screens, next monitor, taskbar and RAM-trim actions.
8. **Boost** applies one of the fixed performance profiles (and offers Deep RAM sweep / cache
   flush). **Tools** contains Launch manual client, Multi-View, Server Radar, Macros, vault
   export/import, diagnostics, language, taskbar, window restore and the guidebook. The header has
   the client folder chip, the Dark/Light theme toggle, **Settings**, and **Guide & safety**.
9. **Settings** uses a grouped sidebar:
   - **Workspace → General:** client folder, max instances, theme, language, process priority,
     default place ID/link, launch behavior, tray/hotkeys, title template, diagnostics.
   - **Workspace → Window layout:** mode, columns/rows, size, gap, auto-arrange, save/apply
     positions.
   - **Workspace → Play Hub:** custom launcher exe, wave size/delay.
   - **Performance → Graphics & FPS:** full-width performance profile cards, preset, renderer,
     lowered FPS cap segmented control, GlobalBasicSettings quality, mute/full mute, Smooth
     Plastic, DPI scaling, apply-on-launch, Custom options.
   - **Performance → Performance & OS:** Boost profile actions, CPU ceiling/Job Object,
     E-core/background pinning, Thermal Guard/Cool Mode, staggered launch and screen-off on launch,
     auto-trim, memory sweep, Memory Safety Brake, memory priority, EcoQoS, hardware scan, default
     proxy, GPU preference, pagefile/standby/page-combining admin helpers and Windows performance
     dialogs.
   - **Automation → Auto-rejoin:** enable, delay, attempts, rename titles, auto-stop, rolling
     restart.
   - **Automation → Guard & automation:** kick handling, per-hour cap/cooldown, Anti-AFK,
     presence/freeze watchdogs, Auto Tap configuration.
   - **Connections → Integrations:** Discord/Telegram secrets, notification toggles, test message.
   Settings has a sticky **Cancel / Save changes** footer.

Settings and accounts live in `%APPDATA%\GLuaMulti\settings.json` and `accounts.json`; macros live
in `macros.json`. All files are schema-versioned and older files are migrated automatically.
Runtime slot junctions live in `%LOCALAPPDATA%\GLuaMulti\slots`. GLua Multi has no telemetry and
makes no network requests except to Roblox endpoints, an explicitly enabled Discord/Telegram
notification endpoint, or a proxy you configure.

## How it works

- **Per-slot launch paths:** Roblox keys process-local resources on the full exe path and rejects
  renamed/hardlinked copies of the player executable. Instead of copying or renaming the binary,
  each slot gets a directory junction `<slot>\RobloxPlayerBeta.exe` pointing at the original client
  folder, so the file name stays `RobloxPlayerBeta.exe` and the binary is never modified.
- **Multi-instance lock:** the app holds the `ROBLOX_singletonEvent` handoff lock so opening a new
  instance does not ask the existing one to close.
- **Auto-join:** the app authenticates with an auth ticket and passes the launch URI through
  `-app`; private servers and follow-friend joins use the corresponding launch parameters.
- **Storage & secrets:** cookies, proxies, webhook URLs and bot tokens are DPAPI-encrypted
  (`CurrentUser`), and the plaintext `Cookie` property is excluded from JSON serialization.
- **Monitoring & auto-rejoin:** the app tails each instance's Roblox log for disconnect/join
  patterns and error codes, confirms a disconnect, kills the instance and relaunches it into the
  same target within configured limits.
- **Graphics, GlobalBasicSettings & Smooth Plastic:** Fast Flags are written to allowlisted keys
  only, with original files copied once to `*.gluamulti.bak` and restored on Default or when
  overrides are turned off. `GlobalBasicSettings_13.xml` is patched from its backup for lowered
  FPS caps, quality and mute; backups are kept until overrides are disabled. Smooth Plastic moves
  only `.png`/`.dds` files under the two texture roots into a manifest-tracked backup folder and
  restores them on demand - moved textures are never injected or edited.
- **CPU & memory tuning:** Job Objects provide hard CPU rate caps via `SetInformationJobObject`;
  EcoQoS, memory priority and affinity use documented Win32 process APIs, and Thermal Guard samples
  CPU load with `GetSystemTimes` plus best-effort ACPI temperature. All changes are app-side and
  react to settings changes or cooldown; nothing is injected or written to Roblox memory.
- **Layout:** Roblox normally clamps its outer window to 816×638 px, but GLua Multi resizes with
  `SWP_NOSENDCHANGING` (bypassing the clamp) and uses a practical minimum cell of 480×320 px.
  Layouts fit the primary monitor's work area, including 3×3 on 1080p; grids that still cannot
  fit are reported as overlapping.

## Limitations & notes

- **Real-account join and private server join are not verified end-to-end** in this public release
  (no real cookie or invite was available during development). Verified: fake-cookie rejection,
  launch URI construction and UI flows with synthetic data. Please test with one account and one
  place first.
- **Private server access-code lookup is best-effort.** Share links are resolved through the
  official resolve-link endpoint; otherwise the client falls back to `linkCode` /
  `privateServerId`. Roblox can change this at any time.
- **Graphics Fast Flags and GlobalBasicSettings only work if Roblox allows them.** Presets use
  only allowlisted flags; lowered FPS caps (8 / 10 / 15 / 30 / 60) are implemented as
  `DFIntTaskSchedulerTargetFps` and `FramerateCap` in
  `%LOCALAPPDATA%\Roblox\GlobalBasicSettings_13.xml`. No FPS unlocker, memory write or free-form
  flag is implemented. Restart running clients after changes and check the generated
  `ClientAppSettings.json` / GlobalBasicSettings backup after a Roblox update. Settings are
  re-applied automatically when a file appears later, but apply/restore is best effort if Roblox
  locks or rewrites the file.
- **Smooth Plastic moves files in your client folder.** It is off by default and reversible, but
  running clients can lock textures so some moves may be skipped; close clients before enabling.
  Only `.png`/`.dds` files under `content\textures` and `PlatformContent\pc\textures` are moved -
  `brdfLUT.dds`, `wangIndex.dds` and `ui` are always preserved.
- **CPU, thermal, memory and admin helpers are best effort.** Job Object ceilings, E-core pinning,
  Thermal Guard/Cool Mode, EcoQoS, memory priority and memory sweeps depend on Windows version,
  process state and hardware; ACPI temperature may be unavailable (CPU-load threshold is still
  used). Pagefile expand/restore, kernel standby sweep and page combining require elevation (UAC
  prompt) and pagefile/page-combining changes take effect after a Windows restart. Hardware scan
  uses DXGI with a registry fallback; safe-slot estimates are conservative guidance, not a
  guarantee.
- **Disconnect regexes and error codes are heuristic** and can change between Roblox versions; the
  process-exit fallback still triggers a rejoin.
- **Proxy only covers app-side API calls.** Game traffic does not honour this setting.
- **Automation can get accounts banned.** Anti-AFK, Auto Tap, Input Clone, macros and auto-rejoin
  are optional and off by default.
- **`weblauncher.exe`** in a client folder is not used or modified. The original
  `RobloxPlayerBeta.exe` is not modified either. A custom launcher executable is user-supplied and
  only started if you configure it explicitly in Settings → Play Hub.
- Windows SmartScreen may warn about unsigned community builds; release assets include
  `SHA256SUMS.txt` so you can verify the download.
- Report security issues privately (never in a public issue and never with cookies or private
  server links). See [SECURITY.md](SECURITY.md).

## License

The source code is licensed under the [MIT License](LICENSE).

The GLua name, the GLua logo and the GLua Multi app icon (`assets/`,
`src/GLuaMulti/Assets/`) are brand assets of GLua and are **not** covered by the MIT License;
forks and redistributions must use their own name and icon. Roblox is a trademark of Roblox
Corporation; GLua Multi is not affiliated with or endorsed by Roblox Corporation.

Bundled UI fonts: Archivo and JetBrains Mono under the SIL Open Font License 1.1, and Lucide icons
under the ISC License; license texts are in `assets/fonts/`.

## Build & test

```powershell
# build
.\.dotnet\dotnet.exe build .\src\GLuaMulti\GLuaMulti.csproj -c Release

# full release: smoke test + single-file publish to dist\GLuaMulti + standalone exe
# + docs + portable zip + SHA256SUMS.txt
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-release.ps1

# core smoke test only (units, layout, graphics preset, Play Hub planner, vault,
# performance/migration/profile helpers, 3 live instances, arrange, kill, lock cycle,
# fake auth, UI construction)
.\.dotnet\dotnet.exe run --project .\tests\CoreSmoke\CoreSmoke.csproj -c Release
```

The core smoke test needs a Roblox client folder: set `GLUA_MULTI_CLIENT_FOLDER`, place a
`RobloxPlayerBeta.exe` folder next to the repo, or have the official Roblox install present. It
starts three real local instances, so close any running Roblox players first.

The release script clears and republishes `dist\GLuaMulti`, writes
`dist\GLuaMulti-<Version>.exe` (standalone), `dist\GLuaMulti-<Version>-portable.zip` (exe,
README, CHANGELOG, LICENSE, logo) and `dist\SHA256SUMS.txt`.
Bump `<Version>` / `<InformationalVersion>` / `<FileVersion>` in
`src\GLuaMulti\GLuaMulti.csproj` and add a `CHANGELOG.md` entry when releasing. Increment
`AppInfo.SettingsVersion` and extend `SettingsMigration` whenever the settings schema changes.

`settings.json` fields include: `SettingsVersion`, `ClientFolder`, `MaxSlots`, `DefaultPlaceId`,
`DefaultPrivateServerLink`, `AutoRejoin`, `RejoinDelaySeconds`, `MaxRejoinAttempts`,
`RenameWindowTitles`, `ProcessPriority`, `AutoFocusOnLaunch`, `PauseUiWhenMinimized`,
`StartMinimized`, `ConfirmKillAll`, `ConfirmOnExit`, `WindowTitleTemplate`, `LayoutMode`,
`LayoutColumns`, `LayoutRows`, `WindowWidth`, `WindowHeight`, `LayoutGap`, `AutoArrangeOnLaunch`,
`SavedLayout`, `GraphicsPreset`, `GraphicsRenderer`, `GraphicsDisableDpiScale`,
`ApplyGraphicsOnLaunch`, `CustomRenderQuality`, `CustomTextureLowest`, `CustomDisableMsaa`,
`CustomDisableGrass`, `CustomPauseVoxelizer`, `CustomGraySky`, `CustomReduceCsgDetail`, `Theme`,
`Language`, `ClientExecutable`, `WaveSize`, `WaveDelaySeconds`, `FavoritePlaces`, `RejoinOnKick`,
`MaxRejoinsPerHour`, `RejoinCooldownSeconds`, `AntiAfkEnabled`, `AntiAfkIntervalSeconds`,
`AntiAfkAction`, `PresenceWatchdogEnabled`, `FreezeWatchdogEnabled`, `FreezeThresholdChecks`,
`AutoStopMinutes`, `RollingRestartMinutes`, `AutoTrimRam`, `AutoTrimIntervalSeconds`,
`EfficiencyMode`, `DefaultProxyProtected`, `DiscordEnabled`, `DiscordWebhookProtected`,
`TelegramEnabled`, `TelegramTokenProtected`, `TelegramChatId`, `NotifyOnDisconnect`,
`NotifyOnRejoin`, `NotifyOnExit`, `AutoTapButton`, `AutoTapIntervalMs`, `AutoTapJitterPercent`,
`AutoTapHoldMs`, `AutoTapXPercent`, `AutoTapYPercent`, `MinimizeToTray`, `EnableHotkeys`,
`PerformanceProfile`, `FpsCap`, `GlobalQualityLevel`, `AudioMute`, `FullMute`, `SmoothPlastic`,
`CustomSkipMips`, `CustomDisablePostFx`, `CustomSkipHighResMips`, `CustomDisableShadows`,
`CustomDisableWind`, `CpuLimitMode`, `CpuLimitPercent`, `ECorePin`, `BackgroundCorePin`,
`ThermalGuardEnabled`, `CoolModeEnabled`, `ThermalCpuThresholdPercent`, `ThermalTempThresholdC`,
`MemorySweepEnabled`, `MemorySweepIntervalSeconds`, `MemorySafetyBrakeEnabled`, `MemoryBrakeFreeMb`,
`MemoryBrakeProcessMb`, `MemoryPriority`, `KernelStandbySweepEnabled`, `StaggeredLaunchEnabled`,
`StaggerDelayMs`, `ScreenOffOnLaunch`, `GpuPreference`.

Per-account fields in `accounts.json`: `Squad`, `Tag`, `Note`, `ProxyProtected`, `PreferredSlot`,
`PriorityOverride`, `GraphicsPresetOverride` (empty = follow Settings).
