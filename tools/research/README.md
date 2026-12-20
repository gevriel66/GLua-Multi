# Research & validation scripts

Historical Python probes used during development to validate Roblox client behavior
(per-slot launch paths, singleton lock handling, window minimum size, launch URI handling and
similar). They are kept for reference when a new Roblox client version needs re-validation.

These scripts are **not needed to use or run GLua Multi**, are Windows-only and are not part of
the release build. Their docstrings are in Indonesian and they may be outdated.

Useful setup:

- Point the scripts at a Roblox client folder containing `RobloxPlayerBeta.exe`:
  ```powershell
  $env:GLUA_MULTI_CLIENT_FOLDER = "C:\path\to\Roblox\client"
  ```
  By default they fall back to `C:\Roblox`.
- Some scripts create temporary links under `.slotlinks\` in the repository root (git-ignored)
  and start/kill `RobloxPlayerBeta.exe` processes. Review a script before running it.
- Use a throwaway account and test environment only.
