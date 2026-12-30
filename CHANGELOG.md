# Changelog

All notable changes to GLua Multi are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/) (`0.x.y` during development, `1.0.0` for the first stable public release).

## [0.2.0] - 2026-12-30

### Added
- **UI redesign (GLua warm ink/gold):** new design system with embedded Archivo, JetBrains Mono and
  Lucide icon fonts; warm ink/gold dark and warm parchment light palettes; squared status badges
  and badges instead of pills. Main window is now card-based with an action bar, owner-drawn
  account and instance tables, per-card action toolbars/footers, a status bar (accounts, running,
  boost profile, singleton lock, version), and a clickable client-folder chip.
- **First-run onboarding checklist:** three-step cards (choose client folder, add account, launch
  and arrange) shown instead of empty tables when no client folder/account is ready, with cookie
  help, Guide & safety and **Skip for now** (persisted to `onboarding.done`).
- **Grouped Settings sidebar:** Workspace (General, Window layout, Play Hub), Performance
  (Graphics & FPS, Performance & OS), Automation (Auto-rejoin, Guard & automation), Connections
  (Integrations); scrollable card pages, performance profile cards, FPS cap segmented control,
  notice panels and a sticky Save/Cancel footer.
- **Account dialog redesign:** staged cards, visible **How to get your cookie** side panel with six
  steps, full-access warning and DPAPI privacy note, collapsible per-account overrides and
  organization/notes/proxy sections, inline cookie validation, and sticky Validate/Clear/Cancel/Save
  footer.
- **Themed tools windows:** Play Hub, Server Radar, Macros, Guide & Safety and Multi-View now use
  the shared cards, wrapped labels, themed menus and sticky footers; Guide & Safety covers the new
  Settings sidebar and Boost profiles.
- **Performance profiles (Boost):** Default Visuals, Balanced 30 FPS, Silent Multi-Run,
  Feather Texture and Zero-GPU Stealth. Each profile is a fixed bundle applied to explicit
  settings, allowlisted graphics flags, `GlobalBasicSettings_13.xml` and Smooth Plastic state,
  then retuned on running instances; no free-form flags or FPS unlockers.
- **Graphics & GlobalBasicSettings:** lowered FPS cap menu (8 / 10 / 15 / 30 / 60 or off), game
  quality level, audio/full mute and extra allowlisted Custom flags (skip texture mips, disable
  post-processing, skip high-res mips, disable shadows, disable wind). `GlobalBasicSettings_13.xml`
  is backed up once as `*.gluamulti.bak` and restored when overrides are turned off; failed
  applies retry on the next launch/settings pass.
- **Smooth Plastic:** reversible move of heavy `.png`/`.dds` textures from `content\textures`
  and `PlatformContent\pc\textures` into `.gluamulti-smooth-plastic`, preserving `brdfLUT.dds`,
  `wangIndex.dds` and `ui`, with a manifest and restore; partial/locked-file failures are reported
  without discarding prior manifest entries.
- **CPU & thermal control:** Job Object hard ceilings (Off / PerAccount / Total with per-instance
  fallback), E-core pinning and background core pinning on hybrid CPUs, Thermal Guard and Cool
  Mode (EcoQoS + Idle priority + CPU cap while hot, restored on cooldown or when disabled),
  staggered wave launch and screen-off on launch.
- **Memory & OS helpers:** periodic memory sweep, Memory Safety Brake (EcoQoS + VeryLow memory
  priority under low RAM or process pressure, restored after pressure clears), memory priority
  (Normal / Low / VeryLow), Deep RAM sweep, Roblox temp-cache flush, kernel standby sweep,
  pagefile expand/restore with `pagefile_backup.json`, page-combining toggle, UAC-elevated helper
  arguments restricted to known helpers, and persisted GPU preference (Auto / dGPU / iGPU).
- **Hardware scan & window tools:** expanded scan with CPU/hybrid topology, GPU/VRAM (DXGI with
  registry fallback), RAM, pagefile, disk free space, bottleneck and per-profile safe-slot
  estimates; F7 Quick Zoom hotkey, Turbo compact (320×180), Micro Stamp (240×150), turn off /
  restore all screens, and updated Guide & Safety and the Performance sidebar pages.
- **Tests:** CoreSmoke expanded from 63 to 78 checks covering migration v4, performance profiles,
  FPS caps, allowlisted custom flags, CPU rate/topology helpers, memory pressure, pagefile
  recommendations, hardware scan, GlobalBasicSettings apply/restore and Smooth Plastic
  move/preserve/restore.

### Fixed
- **Thermal/Cool Mode restore:** turning Thermal Guard / Cool Mode off now restores priorities,
  EcoQoS and CPU caps even when instances were still marked cool; periodic priority reapply skips
  cool-marked instances.
- **Settings & file apply:** unknown `--*` command-line args again start the normal GUI (only known
  elevated helper args are intercepted); failed GlobalBasicSettings applies are no longer cached
  as applied so they retry later; GPU preference is applied when saving Settings.
- **Window layout & Quick Zoom:** Roblox windows can now be resized below the normal 816×638
  minimum by using `SWP_NOSENDCHANGING`; layouts use a practical 480×320 minimum so 3×3 and
  2×2 grids fit on 1080p without windows being pushed off-screen. Quick zoom now uses a 640×360
  compact corner.
- **Play Hub UI:** dark-theme styling for `ListBox`/`CheckedListBox`, fixed clipped/overlapping
  labels and notes, and kept the left column within its lane so controls no longer collide with
  the Favorite places panel.

### Changed
- **Settings schema v4:** adds the performance/OS fields with migration and normalization
  (profile names, FPS caps, CPU limits, memory priority and GPU preference).
- Repository housekeeping: added MIT `LICENSE`, `SECURITY.md`, GitHub issue forms, a build
  workflow, and moved development probe scripts to `tools\research\` with configurable client
  folder paths.
- Release assets now also include a standalone `GLuaMulti-<version>.exe`; `SHA256SUMS.txt` lists
  both downloadable assets.
- `.gitignore` covers vault exports and research slot links.

## [0.1.0] - 2026-12-20

First public release.

### Added
- **Multi-instance manager:** launch up to `MaxSlots` Roblox instances side by side from one
  client folder using per-slot directory junctions, with a per-slot unique window title, focus,
  kill one, kill all, manual rejoin and live state monitoring.
- **Accounts & secrets:** DPAPI-encrypted `.ROBLOSECURITY` cookies, cookie validation and
  auto-fill of username/User ID, squad/tag/note organization, per-account slot/priority/graphics
  overrides and proxy, bulk `.txt` cookie import, Refresh all, Clean expired.
- **Play Hub:** automatic target parsing (place ID, game URL, share link, `placeId|jobId`),
  Job ID mode, Join Friend mode, multi-private-server splitting (Balanced, Max per server, One
  per line), favorites with place info lookup, squad selection and wave launching.
- **Server Radar:** public server list sorted by lowest ping, ping filter, single-server join and
  batch account rotation.
- **Guards:** error-code-aware auto-rejoin (codes 256–287) with per-hour cap and cooldown,
  Anti-AFK pulse, presence watchdog, freeze watchdog, scheduled auto-stop and rolling restart.
- **Windows & performance:** window arrangement (Auto, grid presets, Cascade, Custom saved
  positions) respecting Roblox's 816×638 minimum, borderless, ghost/hide, quick zoom, taskbar
  hide/show, move to next monitor, RAM trim, auto-trim, EcoQoS efficiency mode, log cleanup and
  hardware scan; restore-all on exit.
- **Multi-View:** live DWM thumbnail grid with per-tile focus and window actions.
- **Graphics presets:** Default / Low / Minimal / Custom using only allowlisted Fast Flags,
  renderer selection, optional DPI scaling disable, backup/restore of user settings.
- **Integrations:** opt-in Discord webhook and Telegram bot notifications (DPAPI-protected
  secrets, test button), per-account/default proxy for app-side Roblox API calls.
- **Encrypted vault:** password-protected export/import of accounts, favorites and macros
  (PBKDF2-SHA256 100,000 iterations + AES-256-GCM), merging by User ID/username.
- **Automation (high ban risk, off by default):** F6 Auto Tap, F8 Input Clone, F9/F10 macro
  recorder & playback, pixel-trigger macro steps.
- **Personalization:** Dark/Light themes, English/Indonesian/Filipino UI, system tray minimize,
  global F6–F10 hotkeys, first-run Guide & Safety and Tools guidebook, plain-text diagnostics.
- **Branding:** GLua Multi app icon and logo, GLua website and Discord links.
- **License:** MIT for the source code; the GLua name, logo and app icon remain brand assets of
  GLua.
- **Tests & releases:** core smoke test covering units (DPAPI, launch URI, layout, migration,
  Play Hub planner, error catalog, proxy, vault) plus three live local instances, window
  arrangement, kill/lock cycles, fake-auth rejection and UI construction; release script producing
  a single-file portable build, zip and `SHA256SUMS.txt`.
