using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>
/// Owns every running Roblox instance: launching into per-slot junctions, singleton locking,
/// monitoring logs/processes, error-aware auto-rejoin with rate limits, watchdogs, anti-AFK,
/// scheduled stop / rolling restart, and window operations (focus/arrange/kill).
/// </summary>
public sealed class InstanceManager : IDisposable
{
    private static readonly Regex DisconnectRx = new(
        @"(client->server disconnect|server->client disconnect|connection lost|lost connection|disconnected from (?:the )?(?:game|server)|disconnected with reason|disconnect(?:ed)? with reason|you have been kicked|kicked from the experience|lost connection to server)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex JoinRx = new(
        @"(! Joining game|Joining game|Joining experience|Joined game|Successfully joined|Connection established)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly object _gate = new();
    private readonly List<LiveInstance> _instances = new();
    private readonly SemaphoreSlim _launchGate = new(1, 1);
    private readonly System.Threading.Timer _timer;
    private readonly Func<Guid, Account?> _accountLookup;

    // Per-account rejoin bookkeeping (rate limit + cooldown).
    private readonly Dictionary<Guid, List<DateTime>> _rejoinHistory = new();
    private readonly Dictionary<Guid, DateTime> _lastRejoinUtc = new();

    private ClientContext _client;
    private AppSettings _settings;
    private int _ticking;
    private DateTime? _arrangeAtUtc;
    private IntPtr _focusHwnd;
    private string _graphicsSignature = "";

    private DateTime _nextAntiAfkUtc = DateTime.MinValue;
    private DateTime _nextTrimUtc = DateTime.MinValue;
    private DateTime _nextPresenceUtc = DateTime.MinValue;
    private DateTime _nextRollingUtc = DateTime.MinValue;
    private DateTime? _runStartedUtc;
    private int _presenceBusy;
    private int _autoStopBusy;

    public event Action? Changed;

    /// <summary>Latest automation notice (auto-stop, rolling restart, ...), polled by the UI.</summary>
    public string LastNotice { get; private set; } = "";

    /// <summary>Session start used by Auto-stop (resets when no instance is active).</summary>
    public DateTime? RunStartedUtc => _runStartedUtc;

    public InstanceManager(ClientContext client, AppSettings settings, Func<Guid, Account?> accountLookup)
    {
        _client = client;
        _settings = settings;
        _accountLookup = accountLookup;
        _timer = new System.Threading.Timer(_ => Tick(), null, 1000, 1000);
    }

    public void UpdateContext(ClientContext client, AppSettings settings)
    {
        _client = client;
        _settings = settings;
    }

    /// <summary>Effective proxy (account override first, then global default).</summary>
    public string EffectiveProxy(Account? account) => ProxyConfig.Effective(account, _settings);

    /// <summary>Thread-safe copy of the instance list for the UI.</summary>
    public List<LiveInstance> Snapshot()
    {
        lock (_gate)
        {
            return _instances.Select(Clone).ToList();
        }
    }

    public int ActiveCount
    {
        get { lock (_gate) return _instances.Count(i => i.State != InstanceState.Exited); }
    }

    public int? ActiveSlotForAccount(Guid accountId)
    {
        lock (_gate)
        {
            var hit = _instances.FirstOrDefault(i => i.AccountId == accountId && i.State != InstanceState.Exited);
            return hit?.Slot;
        }
    }

    public string? LogFileForSlot(int slot)
    {
        lock (_gate) return _instances.LastOrDefault(i => i.Slot == slot && i.State != InstanceState.Exited)?.LogFile;
    }

    private static LiveInstance Clone(LiveInstance i) => new()
    {
        Slot = i.Slot,
        ExePath = i.ExePath,
        AccountId = i.AccountId,
        Label = i.Label,
        PlaceId = i.PlaceId,
        JobId = i.JobId,
        FollowUserId = i.FollowUserId,
        PrivateServerId = i.PrivateServerId,
        PrivateServerLinkCode = i.PrivateServerLinkCode,
        PrivateServerAccessCode = i.PrivateServerAccessCode,
        Pid = i.Pid,
        Hwnd = i.Hwnd,
        StartedUtc = i.StartedUtc,
        WindowFoundUtc = i.WindowFoundUtc,
        JoinedGameUtc = i.JoinedGameUtc,
        DisconnectedUtc = i.DisconnectedUtc,
        State = i.State,
        LogFile = i.LogFile,
        LogOffset = i.LogOffset,
        RejoinAttempts = i.RejoinAttempts,
        UserStopRequested = i.UserStopRequested,
        RejoinPending = i.RejoinPending,
        StatusNote = i.StatusNote,
        WindowTitle = i.WindowTitle,
        ExitedUtc = i.ExitedUtc,
        LastErrorCode = i.LastErrorCode,
        LastErrorLabel = i.LastErrorLabel,
        RejoinBlocked = i.RejoinBlocked,
        HungChecks = i.HungChecks,
        PresenceMisses = i.PresenceMisses,
        Ghosted = i.Ghosted,
        IsCustomClient = i.IsCustomClient,
        LastMemoryTrimUtc = i.LastMemoryTrimUtc,
        LastRejoinCode = i.LastRejoinCode,
        DisconnectConfirmed = i.DisconnectConfirmed,
        DisconnectDetectedUtc = i.DisconnectDetectedUtc,
        PriorityOverride = i.PriorityOverride,
    };

    // ------------------------------------------------------------------ launch

    public async Task<LiveInstance?> LaunchAsync(Account? account, long? placeId, string? jobId = null,
        int? preferredSlot = null, int rejoinAttempts = 0, PrivateServerTarget? privateServer = null,
        CancellationToken ct = default, string? followUserId = null)
    {
        if (!_client.IsValid)
            throw new InvalidOperationException("Client folder is not set or RobloxPlayerBeta.exe was not found.");

        if (privateServer != null) placeId = privateServer.PlaceId;

        ApplyGraphicsIfNeeded(account?.GraphicsPresetOverride);

        await _launchGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            int? slotPin = preferredSlot ?? (account is { PreferredSlot: > 0 } ? account.PreferredSlot : null);
            int slot = AllocateSlot(slotPin);
            if (slot < 0)
                throw new InvalidOperationException($"All slots are in use (max {_settings.MaxSlots}). Close an instance first.");

            string customExe = (_settings.ClientExecutable ?? "").Trim();
            bool customClient = customExe.Length > 0;
            string exe;
            if (customClient)
            {
                if (!File.Exists(customExe))
                    throw new InvalidOperationException($"Configured custom client executable was not found: {customExe}");
                exe = customExe;
            }
            else
            {
                exe = _client.EnsureSlot(slot);
            }

            // Lock the singleton event if it already exists; the first instance creates it about
            // 1.3s after start, so wait and lock it once it appears.
            var lockState = SingletonLock.TryLock();

            string? uri = null;
            string proxy = ProxyConfig.Effective(account, _settings);
            if (account != null && (placeId.HasValue || !string.IsNullOrWhiteSpace(followUserId)))
            {
                var ticket = await RobloxAuth.GetTicketAsync(account.Cookie, ct, proxy).ConfigureAwait(false);
                var btid = Random.Shared.NextInt64(1_000_000_000_000, 9_999_999_999_999);
                uri = LaunchUri.BuildPlay(ticket, placeId ?? 0, jobId, btid, privateServer, followUserId);
            }

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? _client.Folder,
                UseShellExecute = false,
            };
            if (uri != null)
            {
                psi.ArgumentList.Add("-app");
                psi.ArgumentList.Add(uri);
            }

            var startedUtc = DateTime.UtcNow;
            var proc = Process.Start(psi) ?? throw new InvalidOperationException("Could not start the Roblox process.");
            ApplyProcessPriority(proc, account?.PriorityOverride);
            var inst = new LiveInstance
            {
                Slot = slot,
                ExePath = exe,
                AccountId = account?.Id,
                Label = account?.Label ?? "Manual",
                PlaceId = placeId,
                JobId = jobId,
                FollowUserId = followUserId,
                PrivateServerId = privateServer?.PrivateServerId,
                PrivateServerLinkCode = privateServer?.LinkCode,
                PrivateServerAccessCode = privateServer?.AccessCode,
                Pid = proc.Id,
                Process = proc,
                StartedUtc = startedUtc,
                State = InstanceState.Starting,
                RejoinAttempts = rejoinAttempts,
                IsCustomClient = customClient,
                PriorityAppliedUtc = DateTime.UtcNow,
                PriorityOverride = account?.PriorityOverride,
            };
            lock (_gate)
            {
                _instances.Add(inst);
                _runStartedUtc ??= startedUtc;
            }
            if (_settings.RollingRestartMinutes > 0 && _nextRollingUtc == DateTime.MinValue)
                _nextRollingUtc = startedUtc.AddMinutes(_settings.RollingRestartMinutes);

            if (lockState == LockResult.NotFound && !customClient)
            {
                var deadline = DateTime.UtcNow.AddSeconds(20);
                bool locked = false;
                while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
                {
                    if (proc.HasExited) break;
                    var r = SingletonLock.TryLock();
                    if (r is LockResult.Acquired or LockResult.AlreadyLocked) { locked = true; break; }
                    await Task.Delay(120, ct).ConfigureAwait(false);
                }
                if (!locked) inst.StatusNote = "Warning: could not lock the singleton event";
            }
            else if (lockState == LockResult.Error && !customClient)
            {
                inst.StatusNote = "Warning: failed to lock the singleton event";
            }

            Changed?.Invoke();
            return inst;
        }
        finally
        {
            _launchGate.Release();
        }
    }

    private void ApplyGraphicsIfNeeded(string? presetOverride = null)
    {
        if (!_settings.ApplyGraphicsOnLaunch || !_client.IsValid) return;

        var preset = LaunchPolicy.ResolveGraphicsPreset(_settings.GraphicsPreset, presetOverride);
        AppSettings effective = preset.Equals(_settings.GraphicsPreset, StringComparison.OrdinalIgnoreCase)
            ? _settings
            : WithPreset(_settings, preset);

        var signature = _client.Folder.ToLowerInvariant() + "|" + GraphicsPreset.Signature(effective);
        if (signature == _graphicsSignature) return;
        GraphicsPreset.Apply(effective, _client);
        _graphicsSignature = signature;
    }

    private static AppSettings WithPreset(AppSettings source, string preset)
    {
        var copy = source.Clone();
        copy.GraphicsPreset = preset;
        return copy;
    }

    private void ApplyProcessPriority(Process proc, string? accountOverride)
    {
        try
        {
            var name = LaunchPolicy.ResolvePriority(_settings.ProcessPriority, accountOverride);
            proc.PriorityClass = LaunchPolicy.ToPriorityClass(name);
        }
        catch
        {
            // Priority is a best-effort optimization; the process may have already exited.
        }
        if (_settings.EfficiencyMode)
        {
            try { MemoryTools.ApplyEcoQoS(proc.Id); } catch { /* best effort */ }
        }
    }

    private int AllocateSlot(int? preferred)
    {
        lock (_gate)
        {
            var used = _instances.Where(i => i.State != InstanceState.Exited).Select(i => i.Slot).ToHashSet();
            if (preferred.HasValue && preferred.Value >= 1 && !used.Contains(preferred.Value)) return preferred.Value;
            for (int s = 1; s <= Math.Max(1, _settings.MaxSlots); s++)
                if (!used.Contains(s)) return s;
            return -1;
        }
    }

    // ------------------------------------------------------------------ monitor

    public static string LastTickError { get; private set; } = "";

    private void Tick()
    {
        if (Interlocked.Exchange(ref _ticking, 1) == 1) return;
        try { TickCore(); LastTickError = ""; }
        catch (Exception ex) { LastTickError = ex.ToString(); }
        finally { Interlocked.Exchange(ref _ticking, 0); }
    }

    private void TickCore()
    {
        var now = DateTime.UtcNow;
        List<LiveInstance> list;
        lock (_gate) list = _instances.ToList();

        bool changed = false;
        bool windowAppeared = false;

        foreach (var inst in list)
        {
            if (inst.State == InstanceState.Rejoining) continue;

            if (inst.State == InstanceState.Exited)
            {
                if (inst.ExitedUtc.HasValue && (DateTime.UtcNow - inst.ExitedUtc.Value).TotalSeconds > 120)
                {
                    lock (_gate) _instances.Remove(inst);
                    changed = true;
                }
                continue;
            }

            var proc = inst.Process;
            bool alive = proc != null && !SafeHasExited(proc);
            if (!alive)
            {
                inst.State = InstanceState.Exited;
                inst.ExitedUtc = DateTime.UtcNow;
                inst.Hwnd = IntPtr.Zero;
                inst.StatusNote = inst.UserStopRequested
                    ? "Stopped"
                    : (inst.LastErrorLabel.Length > 0 ? inst.LastErrorLabel : "Process exited");
                changed = true;

                if (!inst.UserStopRequested)
                    SendNotification($"Slot {inst.Slot} ({inst.Label}) exited: {inst.StatusNote}");

                if (ShouldAutoRejoin(inst))
                    _ = ScheduleRejoinAsync(inst, "process exited");
                continue;
            }

            // Roblox can reset its own priority during startup; keep the configured class applied.
            if (proc != null && (DateTime.UtcNow - inst.PriorityAppliedUtc).TotalSeconds >= 3)
            {
                ApplyProcessPriority(proc, inst.PriorityOverride);
                inst.PriorityAppliedUtc = DateTime.UtcNow;
            }

            if (inst.Hwnd == IntPtr.Zero)
            {
                var h = Native.FindMainWindow((uint)inst.Pid);
                if (h != IntPtr.Zero)
                {
                    inst.Hwnd = h;
                    inst.WindowFoundUtc = DateTime.UtcNow;
                    inst.State = inst.PlaceId.HasValue ? InstanceState.Joining : InstanceState.InApp;
                    inst.WindowTitle = Native.GetWindowTitle(h);
                    if (_settings.RenameWindowTitles) ApplyTitle(inst);
                    changed = true;
                    windowAppeared = true;
                }
            }
            else if (!Native.IsWindow(inst.Hwnd))
            {
                inst.Hwnd = IntPtr.Zero;
                inst.TitleRenamed = false;
                changed = true;
            }
            else
            {
                var t = Native.GetWindowTitle(inst.Hwnd);
                if (!string.Equals(t, inst.WindowTitle, StringComparison.Ordinal))
                {
                    inst.WindowTitle = t;
                    changed = true;
                }
                // Roblox rewrites the title to "Roblox" (e.g. when joining); reapply while needed.
                if (_settings.RenameWindowTitles && inst.WindowFoundUtc.HasValue &&
                    (DateTime.UtcNow - inst.WindowFoundUtc.Value).TotalMilliseconds > 500)
                {
                    var desired = MakeTitle(inst);
                    if (!string.Equals(t, desired, StringComparison.Ordinal))
                    {
                        ApplyTitle(inst);
                        changed = true;
                    }
                }
            }

            if (inst.LogFile == null && (DateTime.UtcNow - inst.StartedUtc).TotalSeconds < 20)
            {
                inst.LogFile = RobloxLogs.FindLogFor(inst.StartedUtc, inst.Slot);
                if (inst.LogFile != null) changed = true;
            }

            if (inst.LogFile != null)
            {
                var lines = RobloxLogs.ReadNewLines(inst);
                if (lines.Count > 0 && ProcessLines(inst, lines)) changed = true;
            }

            // Heuristic: window + place + 10s without a disconnect counts as in game.
            if (inst.State == InstanceState.Joining && inst.PlaceId.HasValue && inst.WindowFoundUtc.HasValue &&
                (DateTime.UtcNow - inst.WindowFoundUtc.Value).TotalSeconds > 10 && inst.DisconnectedUtc == null)
            {
                inst.State = InstanceState.InGame;
                changed = true;
            }

            // Disconnect confirmation: 6s grace period, cancelled by a join line (e.g. teleport).
            if (inst.DisconnectedUtc.HasValue && !inst.DisconnectConfirmed &&
                (DateTime.UtcNow - inst.DisconnectedUtc.Value).TotalSeconds >= 6)
            {
                inst.DisconnectConfirmed = true;
                changed = true;
                if (ShouldAutoRejoin(inst))
                    _ = ScheduleRejoinAsync(inst, "disconnect detected");
            }

            // Freeze watchdog (app-side health check, best effort).
            if (_settings.FreezeWatchdogEnabled && inst.Hwnd != IntPtr.Zero &&
                inst.State is InstanceState.InGame or InstanceState.InApp or InstanceState.Joining &&
                now >= inst.LastHealthCheckUtc.AddSeconds(5))
            {
                inst.LastHealthCheckUtc = now;
                bool hung = WindowTools.IsHung(inst.Hwnd);
                if (hung)
                {
                    inst.HungChecks++;
                    changed = true;
                    if (inst.HungChecks >= Math.Max(2, _settings.FreezeThresholdChecks))
                    {
                        inst.HungChecks = 0;
                        if (inst.AccountId.HasValue && inst.PlaceId.HasValue && !inst.UserStopRequested)
                        {
                            inst.StatusNote = "Window frozen — restarting";
                            changed = true;
                            SendNotification($"Slot {inst.Slot} ({inst.Label}) window frozen, restarting.");
                            _ = ScheduleRejoinAsync(inst, "frozen window");
                        }
                        else
                        {
                            inst.StatusNote = "Window not responding";
                        }
                    }
                }
                else if (inst.HungChecks > 0)
                {
                    inst.HungChecks = 0;
                    changed = true;
                }
            }
        }

        ApplyAntiAfkAndTrim(list, now, ref changed);

        if (now >= _nextPresenceUtc)
        {
            _nextPresenceUtc = now.AddSeconds(45);
            if (_settings.PresenceWatchdogEnabled && Interlocked.CompareExchange(ref _presenceBusy, 1, 0) == 0)
                _ = RunPresenceCheckAsync(list);
        }

        HandleRollingRestart(list, now);
        HandleAutoStop(now, ref changed);

        lock (_gate)
        {
            if (!_instances.Any(i => i.State != InstanceState.Exited))
            {
                _runStartedUtc = null;
                if (_instances.Count == 0) _nextRollingUtc = DateTime.MinValue;
            }
        }

        if (windowAppeared)
        {
            _arrangeAtUtc = DateTime.UtcNow.AddMilliseconds(900);
            if (_settings.AutoFocusOnLaunch)
            {
                var newest = Snapshot().Where(i => i.WindowFoundUtc.HasValue && i.Hwnd != IntPtr.Zero)
                    .OrderByDescending(i => i.WindowFoundUtc).FirstOrDefault();
                if (newest != null) _focusHwnd = newest.Hwnd;
            }
        }

        if (_arrangeAtUtc.HasValue && DateTime.UtcNow >= _arrangeAtUtc.Value)
        {
            _arrangeAtUtc = null;
            if (_settings.AutoArrangeOnLaunch) ArrangeAll();
            if (_focusHwnd != IntPtr.Zero)
            {
                var h = _focusHwnd;
                _focusHwnd = IntPtr.Zero;
                if (Native.IsWindow(h)) Native.ForceForeground(h);
            }
        }

        if (changed) Changed?.Invoke();
    }

    private void ApplyAntiAfkAndTrim(List<LiveInstance> list, DateTime now, ref bool changed)
    {
        if (_settings.AntiAfkEnabled && now >= _nextAntiAfkUtc)
        {
            _nextAntiAfkUtc = now.AddSeconds(Math.Max(5, _settings.AntiAfkIntervalSeconds));
            foreach (var inst in list)
            {
                if (inst.State != InstanceState.InGame || inst.Hwnd == IntPtr.Zero || !Native.IsWindow(inst.Hwnd)) continue;
                try { Automation.AntiAfkPulse(inst.Hwnd, _settings.AntiAfkAction); } catch { /* best effort */ }
            }
        }

        if (_settings.AutoTrimRam && now >= _nextTrimUtc)
        {
            _nextTrimUtc = now.AddSeconds(Math.Max(15, _settings.AutoTrimIntervalSeconds));
            foreach (var inst in list)
            {
                if (inst.State == InstanceState.Exited) continue;
                try
                {
                    if (MemoryTools.TrimWorkingSet(inst.Pid))
                    {
                        inst.LastMemoryTrimUtc = now;
                        changed = true;
                    }
                }
                catch { /* best effort */ }
            }
        }
    }

    private async Task RunPresenceCheckAsync(List<LiveInstance> list)
    {
        try
        {
            var groups = new Dictionary<string, (string Cookie, List<(LiveInstance Inst, long UserId)> Items)>(StringComparer.Ordinal);
            foreach (var inst in list)
            {
                if (inst.State != InstanceState.InGame || inst.AccountId is not { } accId || !inst.PlaceId.HasValue ||
                    inst.Hwnd == IntPtr.Zero || inst.RejoinPending)
                    continue;
                var account = _accountLookup(accId);
                if (account == null || account.UserId <= 0) continue;
                var ck = account.Cookie;
                if (ck.Length < 20) continue;
                var proxy = ProxyConfig.Effective(account, _settings);
                if (!groups.TryGetValue(proxy, out var g))
                {
                    g = (ck, new List<(LiveInstance, long)>());
                    groups[proxy] = g;
                }
                g.Items.Add((inst, account.UserId));
            }
            if (groups.Count == 0) return;

            bool changed = false;
            foreach (var (proxy, group) in groups)
            {
                var userIds = group.Items.Select(x => x.UserId).Distinct().ToList();
                Dictionary<long, UserPresence> map;
                try { map = await RobloxApi.GetPresencesAsync(userIds, group.Cookie, proxy).ConfigureAwait(false); }
                catch { continue; }
                if (map.Count == 0) continue;

                foreach (var (inst, userId) in group.Items)
                {
                    if (inst.State != InstanceState.InGame || inst.RejoinPending || inst.UserStopRequested) continue;
                    if (!map.TryGetValue(userId, out var p)) continue;
                    bool online = p.PresenceType != 0 &&
                                  (!inst.PlaceId.HasValue || !p.PlaceId.HasValue || p.PlaceId.Value == inst.PlaceId.Value);
                    if (online)
                    {
                        if (inst.PresenceMisses != 0 || inst.Ghosted)
                        {
                            inst.PresenceMisses = 0;
                            inst.Ghosted = false;
                            changed = true;
                        }
                    }
                    else
                    {
                        inst.PresenceMisses++;
                        changed = true;
                        if (inst.PresenceMisses >= 3)
                        {
                            inst.PresenceMisses = 0;
                            inst.Ghosted = true;
                            if (inst.AccountId.HasValue && inst.PlaceId.HasValue)
                            {
                                inst.StatusNote = "Presence offline (ghosted)";
                                if (ShouldAutoRejoin(inst))
                                    _ = ScheduleRejoinAsync(inst, "presence offline (ghosted)");
                            }
                        }
                    }
                }
            }
            if (changed) Changed?.Invoke();
        }
        finally
        {
            Interlocked.Exchange(ref _presenceBusy, 0);
        }
    }

    private void HandleRollingRestart(List<LiveInstance> list, DateTime now)
    {
        int minutes = _settings.RollingRestartMinutes;
        if (minutes <= 0) return;
        if (_nextRollingUtc == DateTime.MinValue)
        {
            _nextRollingUtc = now.AddMinutes(minutes);
            return;
        }
        if (now < _nextRollingUtc) return;
        _nextRollingUtc = now.AddMinutes(minutes);

        var victim = list
            .Where(i => i.State is InstanceState.InGame or InstanceState.InApp &&
                        i.AccountId.HasValue && i.PlaceId.HasValue && !i.RejoinPending && !i.UserStopRequested)
            .OrderBy(i => i.StartedUtc)
            .FirstOrDefault();
        if (victim == null) return;

        victim.HungChecks = 0;
        victim.PresenceMisses = 0;
        victim.Ghosted = false;
        LastNotice = $"Rolling restart: slot {victim.Slot} ({victim.Label}).";
        SendNotification(LastNotice);
        _ = ScheduleRejoinAsync(victim, "rolling restart", resetAttempts: true, honorCooldown: false);
    }

    private void HandleAutoStop(DateTime now, ref bool changed)
    {
        int minutes = _settings.AutoStopMinutes;
        if (minutes <= 0 || !_runStartedUtc.HasValue) return;
        if (now < _runStartedUtc.Value.AddMinutes(minutes)) return;
        if (Interlocked.Exchange(ref _autoStopBusy, 1) == 1) return;
        try
        {
            int active = ActiveCount;
            if (active > 0)
            {
                KillAll();
                LastNotice = $"Auto-stop: stopped {active} instance(s) after {minutes} minute(s).";
                SendNotification(LastNotice);
                changed = true;
            }
            _runStartedUtc = null;
        }
        finally
        {
            Interlocked.Exchange(ref _autoStopBusy, 0);
        }
    }

    private bool ProcessLines(LiveInstance inst, List<string> lines)
    {
        bool changed = false;
        foreach (var line in lines)
        {
            int? code = ErrorCatalog.TryParse(line);
            if (code.HasValue && code != inst.LastErrorCode)
            {
                inst.LastErrorCode = code;
                inst.LastErrorLabel = ErrorCatalog.Describe(code.Value);
                changed = true;
            }

            if (JoinRx.IsMatch(line))
            {
                if (inst.DisconnectedUtc != null) changed = true;
                inst.DisconnectedUtc = null;
                inst.DisconnectConfirmed = false;
                if (inst.LastErrorCode != null || inst.RejoinBlocked)
                {
                    inst.LastErrorCode = null;
                    inst.LastErrorLabel = "";
                    inst.RejoinBlocked = false;
                    changed = true;
                }
                if (inst.PlaceId.HasValue && inst.State != InstanceState.InGame && inst.State != InstanceState.Rejoining)
                {
                    inst.State = InstanceState.InGame;
                    inst.JoinedGameUtc ??= DateTime.UtcNow;
                    changed = true;
                }
            }
            else if (DisconnectRx.IsMatch(line) && inst.State != InstanceState.Rejoining)
            {
                bool first = inst.DisconnectedUtc == null;
                inst.State = InstanceState.Disconnected;
                inst.DisconnectedUtc = DateTime.UtcNow;
                inst.DisconnectConfirmed = false;
                inst.StatusNote = code.HasValue ? ErrorCatalog.Describe(code.Value) : Shorten(line, 120);
                changed = true;
                if (first && !inst.UserStopRequested)
                    SendNotification($"Slot {inst.Slot} ({inst.Label}) disconnected: {inst.StatusNote}");
            }
        }
        return changed;
    }

    private bool ShouldAutoRejoin(LiveInstance inst)
    {
        if (inst.UserStopRequested || inst.RejoinPending || !_settings.AutoRejoin) return false;
        if (inst.RejoinBlocked) return false;
        if (!inst.PlaceId.HasValue && string.IsNullOrWhiteSpace(inst.FollowUserId)) return false;
        if (!inst.AccountId.HasValue) return false;

        if (inst.LastErrorCode.HasValue &&
            !ErrorCatalog.ShouldAutoRejoin(inst.LastErrorCode.Value, _settings.RejoinOnKick))
        {
            inst.RejoinBlocked = true;
            inst.StatusNote = ErrorCatalog.Describe(inst.LastErrorCode.Value) + " — auto-rejoin disabled";
            return false;
        }

        if (inst.RejoinAttempts >= _settings.MaxRejoinAttempts)
        {
            inst.RejoinBlocked = true;
            inst.StatusNote = "Rejoin blocked: attempt limit reached";
            return false;
        }

        int maxPerHour = _settings.MaxRejoinsPerHour;
        if (maxPerHour > 0 && inst.AccountId.HasValue && CountRejoinsLastHour(inst.AccountId.Value) >= maxPerHour)
        {
            inst.RejoinBlocked = true;
            inst.StatusNote = $"Rejoin blocked: max {maxPerHour}/hour reached";
            return false;
        }

        if (inst.AccountId.HasValue)
        {
            var last = LastRejoinFor(inst.AccountId.Value);
            if (last.HasValue)
            {
                double elapsed = (DateTime.UtcNow - last.Value).TotalSeconds;
                if (elapsed < 0) elapsed = 0;
                // Cooldown is applied as an extra delay inside ScheduleRejoinAsync, not as a block.
            }
        }
        return true;
    }

    private int CountRejoinsLastHour(Guid accountId)
    {
        lock (_gate)
        {
            if (!_rejoinHistory.TryGetValue(accountId, out var list)) return 0;
            var cutoff = DateTime.UtcNow.AddHours(-1);
            list.RemoveAll(t => t < cutoff);
            return list.Count;
        }
    }

    private DateTime? LastRejoinFor(Guid accountId)
    {
        lock (_gate)
            return _lastRejoinUtc.TryGetValue(accountId, out var t) ? t : null;
    }

    private void RecordRejoin(Guid accountId, DateTime when)
    {
        lock (_gate)
        {
            _lastRejoinUtc[accountId] = when;
            if (!_rejoinHistory.TryGetValue(accountId, out var list))
            {
                list = new List<DateTime>();
                _rejoinHistory[accountId] = list;
            }
            var cutoff = when.AddHours(-1);
            list.RemoveAll(t => t < cutoff);
            list.Add(when);
        }
    }

    private async Task ScheduleRejoinAsync(LiveInstance inst, string reason, bool resetAttempts = false,
        bool honorCooldown = true)
    {
        lock (_gate)
        {
            if (inst.RejoinPending) return;
            inst.RejoinPending = true;
        }
        inst.State = InstanceState.Rejoining;
        inst.StatusNote = "Rejoining: " + reason;
        LastRejoinCodeOn(inst);
        Changed?.Invoke();

        int delaySeconds = Math.Max(1, _settings.RejoinDelaySeconds);
        DateTime now = DateTime.UtcNow;
        Guid? accId = inst.AccountId;
        if (accId.HasValue)
        {
            if (honorCooldown)
            {
                var last = LastRejoinFor(accId.Value);
                if (last.HasValue)
                {
                    double cooldown = Math.Max(1, _settings.RejoinCooldownSeconds);
                    double remaining = cooldown - (now - last.Value).TotalSeconds;
                    if (remaining > delaySeconds) delaySeconds = (int)Math.Ceiling(remaining);
                }
            }
            RecordRejoin(accId.Value, now);
        }

        try
        {
            await Task.Delay(delaySeconds * 1000).ConfigureAwait(false);
            if (inst.UserStopRequested) return;

            KillProcessSafe(inst);
            lock (_gate) _instances.Remove(inst);

            var account = inst.AccountId.HasValue ? _accountLookup(inst.AccountId.Value) : null;
            if (account == null) return;

            PrivateServerTarget? target = null;
            if (!string.IsNullOrEmpty(inst.PrivateServerId) || !string.IsNullOrEmpty(inst.PrivateServerLinkCode) ||
                !string.IsNullOrEmpty(inst.PrivateServerAccessCode))
                target = new PrivateServerTarget(inst.PlaceId ?? 0, inst.PrivateServerId, inst.PrivateServerLinkCode,
                    inst.PrivateServerAccessCode);

            int nextAttempts = resetAttempts ? 1 : inst.RejoinAttempts + 1;
            var relaunched = await LaunchAsync(account, inst.PlaceId, inst.JobId, preferredSlot: inst.Slot,
                rejoinAttempts: nextAttempts, privateServer: target, followUserId: inst.FollowUserId).ConfigureAwait(false);
            if (relaunched != null)
            {
                relaunched.LastRejoinCode = inst.LastErrorCode;
                if (_settings.NotifyOnRejoin)
                    SendNotification($"Slot {relaunched.Slot} ({relaunched.Label}) rejoined ({reason}).");
            }
        }
        catch
        {
            // Relaunch failed; the entry stays listed as exited so the user can launch manually.
        }
        finally
        {
            inst.RejoinPending = false;
        }
    }

    private static void LastRejoinCodeOn(LiveInstance inst)
    {
        // Remember the code that caused the rejoin for diagnostics.
        if (inst.LastErrorCode.HasValue) inst.LastRejoinCode = inst.LastErrorCode;
    }

    private void SendNotification(string text)
    {
        var s = _settings;
        if (!s.DiscordEnabled && !s.TelegramEnabled) return;
        try
        {
            _ = Task.Run(async () =>
            {
                try { await Notifier.NotifyAsync(s, text).ConfigureAwait(false); }
                catch { /* integrations are best effort */ }
            });
        }
        catch { /* ignore */ }
    }

    private static bool SafeHasExited(Process p)
    {
        try { return p.HasExited; }
        catch { return true; }
    }

    // ------------------------------------------------------------------ window ops

    private string MakeTitle(LiveInstance inst) =>
        LaunchPolicy.FormatTitle(_settings.WindowTitleTemplate, inst.Label, inst.Slot, inst.Pid);

    private void ApplyTitle(LiveInstance inst)
    {
        var title = MakeTitle(inst);
        if (Native.SetWindowTextW(inst.Hwnd, title))
        {
            inst.TitleRenamed = true;
            inst.WindowTitle = title;
        }
    }

    public bool Focus(int slot)
    {
        var inst = Find(slot);
        if (inst == null || inst.Hwnd == IntPtr.Zero) return false;
        return Native.ForceForeground(inst.Hwnd);
    }

    public bool Rejoin(int slot)
    {
        var inst = Find(slot);
        if (inst == null || !inst.PlaceId.HasValue || !inst.AccountId.HasValue) return false;
        if (inst.RejoinPending) return false;
        inst.UserStopRequested = false;
        inst.RejoinBlocked = false;
        inst.RejoinAttempts = 0;
        inst.DisconnectConfirmed = true;
        _ = ScheduleRejoinAsync(inst, "manual request", resetAttempts: true, honorCooldown: false);
        return true;
    }

    public void Kill(int slot)
    {
        LiveInstance? inst;
        lock (_gate) inst = _instances.LastOrDefault(i => i.Slot == slot && i.State != InstanceState.Exited);
        if (inst == null) return;
        inst.UserStopRequested = true;
        KillProcessSafe(inst);
    }

    public void KillAll()
    {
        List<LiveInstance> list;
        lock (_gate)
        {
            foreach (var i in _instances) i.UserStopRequested = true;
            list = _instances.ToList();
        }
        foreach (var i in list) KillProcessSafe(i);
    }

    public static string LastKillError { get; private set; } = "";
    public static string LastKillDetail { get; private set; } = "";

    private static void KillProcessSafe(LiveInstance inst)
    {
        try
        {
            if (inst.Process == null) { LastKillDetail = $"slot {inst.Slot} proc=null"; return; }
            if (SafeHasExited(inst.Process)) { LastKillDetail = $"slot {inst.Slot} pid {inst.Pid} already exited"; return; }
            // Plain Kill() terminates the main process. Kill(entireProcessTree:true) can fail as a
            // whole if one child process cannot be terminated; try both so a crash handler cannot
            // keep the singleton event alive after the slot is gone.
            bool killed = false;
            try { inst.Process.Kill(); killed = true; }
            catch (Exception ex) { LastKillError = $"slot {inst.Slot} pid {inst.Pid}: {ex.GetType().Name}: {ex.Message}"; }
            try { inst.Process.Kill(entireProcessTree: true); killed = true; } catch { /* main process already gone */ }
            if (killed)
            {
                LastKillDetail = $"slot {inst.Slot} pid {inst.Pid} Kill=ok";
                return;
            }
        }
        catch (Exception ex)
        {
            LastKillError = $"slot {inst.Slot} pid {inst.Pid}: {ex.GetType().Name}: {ex.Message}";
            LastKillDetail = LastKillError;
        }
    }

    public static string LastTileDetail { get; private set; } = "";

    /// <summary>Arranges all visible Roblox windows using the layout settings and the work area of the primary screen.</summary>
    public string ArrangeAll(AppSettings? settingsOverride = null)
    {
        var settings = settingsOverride ?? _settings;
        var wins = Snapshot().Where(i => i.Hwnd != IntPtr.Zero && Native.IsWindow(i.Hwnd)).OrderBy(i => i.Slot).ToList();
        if (wins.Count == 0)
        {
            LastTileDetail = "no windows";
            return "No open Roblox windows to arrange.";
        }

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1080);
        var plan = WindowLayout.Compute(wins.Select(w => w.Slot).ToList(), area, settings, out var note);
        if (plan.Count == 0)
        {
            LastTileDetail = "layout failed: " + note;
            return "Layout not applied: " + note;
        }

        var sb = new System.Text.StringBuilder();
        sb.Append($"area={area} n={wins.Count} {note} ");
        foreach (var p in plan)
        {
            var inst = wins.First(w => w.Slot == p.Slot);
            Native.ShowWindow(inst.Hwnd, Native.SW_RESTORE);
            bool ok = Native.SetWindowPos(inst.Hwnd, IntPtr.Zero, p.Rect.X, p.Rect.Y, p.Rect.Width, p.Rect.Height,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOSENDCHANGING);
            int err = ok ? 0 : Marshal.GetLastWin32Error();
            sb.Append($"[slot {inst.Slot} ok={ok} err={err} @{p.Rect.X},{p.Rect.Y} {p.Rect.Width}x{p.Rect.Height}] ");
        }
        LastTileDetail = sb.ToString();
        return $"Arranged {plan.Count} window(s): {note}.";
    }

    /// <summary>Stores the current window rectangles (matched by slot) as the custom layout.</summary>
    public int CaptureLayout(AppSettings? settingsOverride = null)
    {
        var saved = new List<SlotRect>();
        foreach (var inst in Snapshot().Where(i => i.Hwnd != IntPtr.Zero && Native.IsWindow(i.Hwnd)))
        {
            if (Native.GetWindowRect(inst.Hwnd, out var r) && r.Width > 0 && r.Height > 0)
                saved.Add(new SlotRect { Slot = inst.Slot, X = r.Left, Y = r.Top, W = r.Width, H = r.Height });
        }
        if (settingsOverride != null)
        {
            settingsOverride.SavedLayout = saved;
        }
        else
        {
            _settings.SavedLayout = saved;
            Storage.SaveSettings(_settings);
        }
        return saved.Count;
    }

    /// <summary>Trims the working set of one slot's Roblox process.</summary>
    public bool TrimSlot(int slot)
    {
        var inst = Find(slot);
        if (inst == null || inst.State == InstanceState.Exited) return false;
        bool ok = MemoryTools.TrimWorkingSet(inst.Pid);
        if (ok)
        {
            inst.LastMemoryTrimUtc = DateTime.UtcNow;
            Changed?.Invoke();
        }
        return ok;
    }

    /// <summary>Applies EcoQoS efficiency mode to every running instance (best effort).</summary>
    public int ApplyEfficiencyToAll()
    {
        int count = 0;
        foreach (var inst in Snapshot().Where(i => i.State != InstanceState.Exited))
            if (MemoryTools.ApplyEcoQoS(inst.Pid)) count++;
        return count;
    }

    private LiveInstance? Find(int slot)
    {
        lock (_gate) return _instances.LastOrDefault(i => i.Slot == slot && i.State != InstanceState.Exited);
    }

    private static string Shorten(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    public void Dispose()
    {
        _timer.Dispose();
        _launchGate.Dispose();
    }
}
