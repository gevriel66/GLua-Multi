using GLuaMulti.Core;
using GLuaMulti.Models;

// Client folder: GLUA_MULTI_CLIENT_FOLDER env var, a RobloxPlayerBeta.exe folder next to the
// repo (e.g. a WEAO-LIVE-WindowsPlayer-* copy), or the newest official Roblox install.
var ClientFolder = ResolveClientFolder();

int pass = 0, fail = 0;
void Check(bool cond, string name)
{
    if (cond) { pass++; Console.WriteLine($"  PASS  {name}"); }
    else { fail++; Console.WriteLine($"  FAIL  {name}"); }
}

static string ResolveClientFolder()
{
    foreach (var name in new[] { "GLUA_MULTI_CLIENT_FOLDER" })
    {
        var v = Environment.GetEnvironmentVariable(name);
        if (!string.IsNullOrWhiteSpace(v) && File.Exists(Path.Combine(v, "RobloxPlayerBeta.exe"))) return v;
    }
    try
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 7 && dir != null; depth++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "RobloxPlayerBeta.exe"))) return dir.FullName;
            foreach (var sub in Directory.EnumerateDirectories(dir.FullName, "WEAO-LIVE-WindowsPlayer-*"))
            {
                if (File.Exists(Path.Combine(sub, "RobloxPlayerBeta.exe"))) return sub;
            }
        }
        var versions = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "Versions");
        if (Directory.Exists(versions))
        {
            var hit = Directory.EnumerateDirectories(versions, "version-*")
                .Select(d => new FileInfo(Path.Combine(d, "RobloxPlayerBeta.exe")))
                .Where(fi => fi.Exists)
                .OrderByDescending(fi => fi.LastWriteTimeUtc)
                .FirstOrDefault();
            if (hit != null) return hit.DirectoryName!;
        }
    }
    catch { /* fall through */ }
    throw new InvalidOperationException(
        "Roblox client folder not found. Put RobloxPlayerBeta.exe next to the repo or set GLUA_MULTI_CLIENT_FOLDER.");
}

var settings = new AppSettings { ClientFolder = ClientFolder, MaxSlots = 4, AutoRejoin = false, RenameWindowTitles = true, ProcessPriority = "BelowNormal" };
var ctx = new ClientContext(ClientFolder);
using var mgr = new InstanceManager(ctx, settings, _ => null);

Console.WriteLine("== 1. client context ==");
Check(ctx.IsValid, "client valid");
Console.WriteLine($"  version: {ctx.ClientVersion}");

Console.WriteLine("== 1b. unit: DPAPI / cookie / launch URI / junction ==");
const string sample = ".ROBLOSECURITY=abcdefghijklmnopqrstuvwxyz0123456789";
var cookie = RobloxAuth.NormalizeCookie(sample);
Check(cookie == "abcdefghijklmnopqrstuvwxyz0123456789", "NormalizeCookie strips the prefix");
var prot = Dpapi.Protect(cookie);
Check(prot != cookie && !prot.Contains(cookie) && Dpapi.Unprotect(prot) == cookie, "DPAPI roundtrip (not plaintext)");
Check(Dpapi.Unprotect("not-base64!!") == "", "broken DPAPI input -> empty string");
var uri = LaunchUri.BuildPlay("TICKET.JWT.abc-_123", 920587237, null, 1234567890123L);
Check(uri.StartsWith("roblox-player:1+launchmode:play+gameinfo:TICKET.JWT.abc-_123+launchtime:") &&
      uri.Contains("+placelauncherurl:") && uri.Contains("+browsertrackerid:1234567890123+") &&
      uri.EndsWith("+robloxLocale:en_us+gameLocale:en_US+channel:+LaunchExp:InApp"), "LaunchUri main components");
var plEnc = uri.Split('+').First(x => x.StartsWith("placelauncherurl:")).Substring("placelauncherurl:".Length);
var pl = Uri.UnescapeDataString(plEnc);
Console.WriteLine("  placelauncherurl: " + pl);
Check(pl.StartsWith("https://assetgame.roblox.com/game/PlaceLauncher.ashx?") && pl.Contains("placeId=920587237") &&
      pl.Contains("request=RequestGame") && pl.Contains("browserTrackerId=1234567890123"), "PlaceLauncher URL encoded correctly");
var jUri = LaunchUri.BuildPlay("T", 1, "job-abc", 1);
Check(Uri.UnescapeDataString(jUri).Contains("request=RequestGameJob") && Uri.UnescapeDataString(jUri).Contains("gameId=job-abc"), "JobId -> RequestGameJob");
var pUri = LaunchUri.BuildPlay("T", 0, null, 1, new PrivateServerTarget(4242, "srv-1", "code-1", "access-1"));
var pUrl = Uri.UnescapeDataString(pUri.Split('+').First(x => x.StartsWith("placelauncherurl:")).Substring("placelauncherurl:".Length));
Check(pUrl.Contains("placeId=4242") && pUrl.Contains("request=RequestPrivateGame") && pUrl.Contains("accessCode=access-1"), "private server -> RequestPrivateGame + accessCode");
var accJson = System.Text.Json.JsonSerializer.Serialize(new Account { CookieProtected = prot, DefaultPlaceId = "920587237" });
Check(!accJson.Contains(cookie) && !accJson.Contains("\"Cookie\"") && accJson.Contains("CookieProtected"), "Account serialization never leaks the plaintext cookie");
var slotExe = ctx.EnsureSlot(1);
Check(File.Exists(slotExe) && slotExe.StartsWith(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GLuaMulti", "slots")),
    "slot = junction in LocalAppData (exe name stays RobloxPlayerBeta.exe)");
Check(File.Exists(ctx.EnsureSlot(1)), "EnsureSlot is idempotent");

Console.WriteLine("== 1c. unit: window layout ==");
var screen1080 = new Rectangle(0, 0, 1920, 1032);
var screen1440 = new Rectangle(0, 0, 2560, 1400);
var auto = new AppSettings { LayoutMode = "Auto", LayoutGap = 4 };
var plan2 = WindowLayout.Compute(new[] { 1, 2 }, screen1080, auto, out var note2);
Console.WriteLine($"  2 windows @1080p: {note2} -> {string.Join(", ", plan2.Select(p => p.Rect))}");
Check(plan2.Count == 2 && plan2.All(p => p.Rect.Width >= WindowLayout.MinWidth && p.Rect.Height >= WindowLayout.MinHeight) &&
      plan2.All(p => p.Rect.Left >= screen1080.Left && p.Rect.Top >= screen1080.Top &&
                     p.Rect.Right <= screen1080.Right && p.Rect.Bottom <= screen1080.Bottom) &&
      plan2[0].Rect.Right <= plan2[1].Rect.Left, "Auto: 2 windows side by side on 1080p");
var plan3 = WindowLayout.Compute(new[] { 1, 2, 3 }, screen1080, auto, out var note3);
Console.WriteLine($"  3 windows @1080p: {note3}");
Check(plan3.Count == 3 && note3.StartsWith("grid 3x1") &&
      plan3.All(p => p.Rect.Left >= screen1080.Left && p.Rect.Top >= screen1080.Top &&
                     p.Rect.Right <= screen1080.Right && p.Rect.Bottom <= screen1080.Bottom),
    "Auto: 3 windows fit in a 3x1 grid on 1080p");
var plan4 = WindowLayout.Compute(new[] { 1, 2, 3, 4 }, screen1440, auto, out var note4);
Console.WriteLine($"  4 windows @1440p: {note4}");
Check(plan4.Count == 4 && note4.StartsWith("grid 2x2"), "Auto: 4 windows form a 2x2 grid on 1440p");
var grid33 = WindowLayout.Compute(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }, screen1080, new AppSettings { LayoutMode = "Grid", LayoutColumns = 3, LayoutRows = 3, LayoutGap = 4 }, out var note33);
Console.WriteLine($"  3x3 @1080p: {note33}");
Check(grid33.Count == 9 && note33.StartsWith("grid 3x3") && !note33.Contains("overlap") &&
      grid33.All(p => p.Rect.Left >= screen1080.Left && p.Rect.Top >= screen1080.Top &&
                      p.Rect.Right <= screen1080.Right && p.Rect.Bottom <= screen1080.Bottom),
    "3x3 grid fits inside 1080p without overlap");
var custom = new AppSettings { LayoutMode = "Custom", SavedLayout = { new SlotRect { Slot = 1, X = 100, Y = 100, W = 900, H = 700 } } };
var planC = WindowLayout.Compute(new[] { 1 }, screen1080, custom, out var noteC);
Check(planC.Count == 1 && planC[0].Rect == new Rectangle(100, 100, 900, 700), "Custom layout applies saved positions");

Console.WriteLine("== 1c2. unit: launch policy + settings migration ==");
Check(LaunchPolicy.FormatTitle("{label} - {slot} - {pid}", "Alice", 2, 1234) == "Alice - 2 - 1234", "custom window title template");
Check(LaunchPolicy.FormatTitle("", "Bob", 3, 99) == "Bob · Slot 3 · PID 99", "empty title template falls back to default");
Check(LaunchPolicy.ResolvePriority("Normal", "Idle") == "Idle" && LaunchPolicy.ResolvePriority("BelowNormal", "") == "BelowNormal",
    "priority override resolves over global");
Check(LaunchPolicy.ResolveGraphicsPreset("Low", "Custom") == "Custom" && LaunchPolicy.ResolveGraphicsPreset("Low", "") == "Low",
    "graphics preset override resolves over global");
var old = new AppSettings
{
    SettingsVersion = 0, Theme = "light", LayoutMode = "bogus", GraphicsPreset = "nope", GraphicsRenderer = "d3d11",
    ProcessPriority = "High", WindowTitleTemplate = "  ", MaxSlots = 999, RejoinDelaySeconds = 0, SavedLayout = null!,
};
bool migrated = SettingsMigration.Migrate(old);
Check(migrated && old.SettingsVersion == AppInfo.SettingsVersion && old.Theme == "Light" && old.LayoutMode == "Auto" &&
      old.GraphicsPreset == "Default" && old.GraphicsRenderer == "D3D11" && old.ProcessPriority == "Normal" &&
      old.WindowTitleTemplate == AppInfo.DefaultWindowTitleTemplate && old.MaxSlots == 32 &&
      old.RejoinDelaySeconds == 1 && old.SavedLayout != null,
    "migration normalizes old settings and stamps schema version");
var old3 = new AppSettings
{
    SettingsVersion = 2, Language = "xx", WaveSize = 0, WaveDelaySeconds = -5, AutoTapXPercent = 999,
    AutoTapButton = "middle", RejoinCooldownSeconds = 0, FreezeThresholdChecks = 1,
    AutoTrimIntervalSeconds = 1, AntiAfkAction = "jump",
};
SettingsMigration.Migrate(old3);
Check(old3.SettingsVersion == AppInfo.SettingsVersion && old3.Language == "en" && old3.WaveSize == 1 &&
      old3.WaveDelaySeconds == 0 && old3.AutoTapXPercent == 100 && old3.AutoTapButton == "Left" &&
      old3.RejoinCooldownSeconds == 1 && old3.FreezeThresholdChecks == 2 &&
      old3.AutoTrimIntervalSeconds == 15 && old3.AntiAfkAction == "Space",
    "migration v3 normalizes Play Hub / guard / automation fields");

Console.WriteLine("== 1c3. unit: play hub planner + error catalog ==");
var urlParsed = LaunchPlanner.ParseTargetInput("https://www.roblox.com/games/920587237/My-Game?jobId=abc-123");
Check(urlParsed.PlaceId == 920587237 && urlParsed.JobId == "abc-123", "ParseTargetInput: experience URL + jobId");
var shareParsed = LaunchPlanner.ParseTargetInput("https://www.roblox.com/share?code=ABC123DEF&type=Server");
Check(shareParsed.PrivateServerLink != null && LaunchPlanner.LooksLikePrivateLink(shareParsed.PrivateServerLink),
    "ParseTargetInput: private server share link");
var pipeParsed = LaunchPlanner.ParseTargetInput("123456|job-xyz");
Check(pipeParsed.PlaceId == 123456 && pipeParsed.JobId == "job-xyz", "ParseTargetInput: placeId|jobId syntax");
var friendParsed = LaunchPlanner.ParseTargetInput("https://www.roblox.com/users/42/profile");
Check(friendParsed.FollowUserId == "42", "ParseTargetInput: user profile -> follow user id");

var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
var links = new[] { "link-a", "link-b" };
var balanced = LaunchPlanner.SplitPrivateLinks(ids, links, LaunchPlanner.SplitBalanced, 2);
Check(balanced.Count == 5 && balanced[ids[0]] == "link-a" && balanced[ids[1]] == "link-b" && balanced[ids[2]] == "link-a",
    "SplitPrivateLinks: balanced round-robin");
var maxed = LaunchPlanner.SplitPrivateLinks(ids, links, LaunchPlanner.SplitMaxPerServer, 2);
Check(maxed.Count == 4 && maxed[ids[0]] == "link-a" && maxed[ids[1]] == "link-a" &&
      maxed[ids[2]] == "link-b" && !maxed.ContainsKey(ids[4]), "SplitPrivateLinks: max per server leaves extras unassigned");
var onePer = LaunchPlanner.SplitPrivateLinks(ids, links, LaunchPlanner.SplitOnePerLine, 2);
Check(onePer.Count == 2 && onePer[ids[0]] == "link-a" && onePer[ids[1]] == "link-b", "SplitPrivateLinks: one per line");
var waves = LaunchPlanner.BuildWaves(Enumerable.Range(1, 5).ToList(), 2);
Check(waves.Count == 3 && waves[0].Count == 2 && waves[2].Count == 1, "BuildWaves: 5 accounts / size 2 -> 2,2,1");

Check(ErrorCatalog.TryParse("Client: Disconnected with Error Code 268") == 268, "ErrorCatalog parses error code 268");
Check(!ErrorCatalog.ShouldAutoRejoin(275, rejoinOnKick: true), "Error 275 (auth) blocks auto-rejoin");
Check(!ErrorCatalog.ShouldAutoRejoin(272, rejoinOnKick: true), "Error 272 (update required) blocks auto-rejoin");
Check(ErrorCatalog.ShouldAutoRejoin(268, rejoinOnKick: true) && ErrorCatalog.ShouldAutoRejoin(268, rejoinOnKick: false),
    "Error 268 (unexpected disconnect) is retried even without RejoinOnKick");
Check(ErrorCatalog.ShouldAutoRejoin(267, rejoinOnKick: true) && !ErrorCatalog.ShouldAutoRejoin(267, rejoinOnKick: false),
    "Error 267 (kicked) respects RejoinOnKick");

Console.WriteLine("== 1c4. unit: proxy config ==");
Check(ProxyConfig.Normalize("1.2.3.4:8080") == "http://1.2.3.4:8080", "proxy ip:port normalized");
Check(ProxyConfig.Normalize("1.2.3.4:8080:user:p@ss") == "http://user:p%40ss@1.2.3.4:8080", "proxy ip:port:user:pass normalized");
var masked = ProxyConfig.Mask("1.2.3.4:8080:user:secret");
Check(masked.Contains("1.2.3.4:8080") && !masked.Contains("secret"), "proxy mask hides the password");
Check(ProxyConfig.Create("1.2.3.4:8080") != null, "proxy WebProxy created");

Console.WriteLine("== 1c5. unit: encrypted vault ==");
var vaultPath = Path.Combine(Path.GetTempPath(), "glua-vault-" + Guid.NewGuid().ToString("N") + ".gluavault");
var vaultAccounts = new List<Account>
{
    new() { Username = "alice", UserId = 42, CookieProtected = Dpapi.Protect(cookie), Squad = "Alpha", Note = "main" },
};
var vaultSettings = new AppSettings { FavoritePlaces = { new FavoritePlace { PlaceId = 920587237, Name = "Fav" } } };
var vaultMacros = new List<MacroDefinition>
{
    new() { Name = "jump", Steps = { new MacroStep { Type = "Key", Vk = 32 } } },
};
VaultBackup.Export(vaultPath, "correct horse battery", vaultAccounts, vaultSettings, vaultMacros);
var vaultBytes = File.ReadAllBytes(vaultPath);
Check(!System.Text.Encoding.UTF8.GetString(vaultBytes).Contains(cookie), "vault file does not contain the plaintext cookie");
var vaultPayload = VaultBackup.Import(vaultPath, "correct horse battery");
Check(vaultPayload.Accounts.Count == 1 && vaultPayload.Accounts[0].Cookie == cookie &&
      vaultPayload.Accounts[0].Squad == "Alpha" && vaultPayload.Favorites.Count == 1 && vaultPayload.Macros.Count == 1,
    "vault export/import roundtrip (cookie, squad, favorites, macros)");
try
{
    VaultBackup.Import(vaultPath, "wrong password");
    Check(false, "wrong vault password should fail");
}
catch (InvalidOperationException)
{
    Check(true, "wrong vault password rejected");
}
try { File.Delete(vaultPath); } catch { /* ignore */ }

Console.WriteLine("== 1d. unit: graphics preset ==");
var gfx = new AppSettings { GraphicsPreset = GraphicsPreset.Minimal, GraphicsRenderer = "D3D11", GraphicsDisableDpiScale = true };
var gfxPath = Path.Combine(ClientFolder, "ClientSettings", "ClientAppSettings.json");
var gfxExisted = File.Exists(gfxPath);
var (gfxOk, gfxDetail) = GraphicsPreset.Apply(gfx, ctx);
Console.WriteLine("  " + gfxDetail.Replace("\n", " | "));
var gfxText = File.Exists(gfxPath) ? File.ReadAllText(gfxPath) : "";
Check(gfxOk && gfxText.Contains("DFIntDebugFRMQualityLevelOverride") && gfxText.Contains("FFlagDebugGraphicsPreferD3D11"), "Minimal preset + D3D11 written to ClientAppSettings.json");
var (backOk, _) = GraphicsPreset.Apply(new AppSettings { GraphicsPreset = GraphicsPreset.Default, GraphicsRenderer = "Auto" }, ctx);
Check(backOk && File.Exists(gfxPath) == gfxExisted, "Default preset restores/removes the generated ClientAppSettings.json");
var customGfx = new AppSettings
{
    GraphicsPreset = GraphicsPreset.Custom, CustomRenderQuality = 4, CustomTextureLowest = false,
    CustomDisableMsaa = true, CustomDisableGrass = false, CustomPauseVoxelizer = true,
    CustomGraySky = false, CustomReduceCsgDetail = true,
};
var (cusOk, _) = GraphicsPreset.Apply(customGfx, ctx);
var cusText = File.Exists(gfxPath) ? File.ReadAllText(gfxPath) : "";
Check(cusOk && cusText.Contains("\"DFIntDebugFRMQualityLevelOverride\": \"4\"") &&
      cusText.Contains("DFFlagDebugPauseVoxelizer") && cusText.Contains("DFIntCSGLevelOfDetailSwitchingDistance") &&
      cusText.Contains("FIntDebugForceMSAASamples") &&
      !cusText.Contains("DFIntTextureQualityOverride") && !cusText.Contains("FFlagDebugSkyGray") &&
      !cusText.Contains("FIntFRMMaxGrassDistance"),
    "Custom preset writes only selected allowlisted flags");
var (back2Ok, _) = GraphicsPreset.Apply(new AppSettings { GraphicsPreset = GraphicsPreset.Default }, ctx);
Check(back2Ok && File.Exists(gfxPath) == gfxExisted && !File.Exists(gfxPath + ".gluamulti.bak"),
    "Default restores after Custom without leaving a backup of generated flags");

Console.WriteLine("== 2. launch 3 manual instances ==");
var sw = System.Diagnostics.Stopwatch.StartNew();
var a = await mgr.LaunchAsync(null, null) ?? throw new Exception("launch a returned null");
var t1 = sw.Elapsed;
Console.WriteLine($"  after first launch: TryLock={SingletonLock.TryLock()} detail='{SingletonLock.LastDetail}'");
var b = await mgr.LaunchAsync(null, null) ?? throw new Exception("launch b returned null");
var c = await mgr.LaunchAsync(null, null) ?? throw new Exception("launch c returned null");
Check(true, "3 launches without error");
Console.WriteLine($"  first launch (wait + lock singleton): {t1.TotalMilliseconds:F0} ms");
Console.WriteLine($"  total 3 launches: {sw.ElapsedMilliseconds} ms");
Check(a.Slot != b.Slot && b.Slot != c.Slot, $"unique slots: {a.Slot},{b.Slot},{c.Slot}");
string prioName = "";
try { using var rp = System.Diagnostics.Process.GetProcessById(a.Pid); prioName = rp.PriorityClass.ToString(); } catch { }
Check(prioName == "BelowNormal", $"global process priority applied on launch (got '{prioName}')");

var windowDeadline = DateTime.UtcNow.AddSeconds(30);
while (DateTime.UtcNow < windowDeadline)
{
    var cur = mgr.Snapshot();
    if (cur.All(s => s.Hwnd != IntPtr.Zero || s.State == InstanceState.Exited)) break;
    await Task.Delay(500);
}
var aliveCheckAt = sw.Elapsed + TimeSpan.FromMilliseconds(15000);
var remaining = aliveCheckAt - sw.Elapsed;
if (remaining > TimeSpan.Zero) await Task.Delay(remaining);
if (InstanceManager.LastTickError.Length > 0) Console.WriteLine("  TICK ERROR: " + InstanceManager.LastTickError);
var snap = mgr.Snapshot();
foreach (var s in snap)
{
    var wins = string.Join(" / ", Native.TopLevelWindows((uint)s.Pid).Select(h => $"{h:X}:{Native.GetWindowTitle(h)}"));
    Console.WriteLine($"  slot {s.Slot} pid {s.Pid} state={s.State} hwnd=0x{s.Hwnd:X} title='{s.WindowTitle}' log={s.LogFile} note='{s.StatusNote}' windows=[{wins}]");
}
Check(snap.Count(s => s.State != InstanceState.Exited) == 3, "3 instances alive after 15s (passes ClientBlockedImage)");
Check(snap.All(s => s.Hwnd != IntPtr.Zero), "all have a window");
Check(snap.All(s => s.WindowTitle.Contains("Slot ")), "window titles renamed");
Check(snap.All(s => s.LogFile != null), "log files mapped");

Console.WriteLine("== 3. arrange windows (auto) ==");
Console.WriteLine("  work area: " + Screen.PrimaryScreen!.WorkingArea);
Console.WriteLine("  arrange: " + mgr.ArrangeAll());
await Task.Delay(600);
var snapT = mgr.Snapshot();
var rects = snapT.Select(s => { bool ok = Native.GetWindowRect(s.Hwnd, out var r); return (ok, s.Slot, s.Hwnd, r); }).ToList();
foreach (var (ok, slot, hwnd, r) in rects) Console.WriteLine($"  rect slot {slot} ok={ok} hwnd=0x{hwnd:X} {r.Left},{r.Top},{r.Right},{r.Bottom} ({r.Width}x{r.Height})");
var wa = Screen.PrimaryScreen!.WorkingArea;
Check(rects.All(x => x.ok && x.r.Width >= WindowLayout.MinWidth && x.r.Height >= WindowLayout.MinHeight &&
                     x.r.Left >= wa.Left && x.r.Top >= wa.Top && x.r.Right <= wa.Right && x.r.Bottom <= wa.Bottom),
    $"windows stay inside the work area {wa} (min {WindowLayout.MinWidth}x{WindowLayout.MinHeight})");
var savedCount = mgr.CaptureLayout(new AppSettings());
Check(savedCount == 3, "CaptureLayout saves 3 slot rectangles");

async Task<bool> WaitSnap(Func<List<LiveInstance>, bool> cond, double seconds)
{
    var end = DateTime.UtcNow.AddSeconds(seconds);
    while (DateTime.UtcNow < end)
    {
        if (cond(mgr.Snapshot())) return true;
        await Task.Delay(200);
    }
    return cond(mgr.Snapshot());
}

Console.WriteLine("== 4. kill one slot ==");
int killSlot = b.Slot;
mgr.Kill(killSlot);
await WaitSnap(s => s.FirstOrDefault(x => x.Slot == killSlot)?.State == InstanceState.Exited, 12);
Console.WriteLine($"  kill detail: '{InstanceManager.LastKillDetail}'");
Console.WriteLine($"  kill error: '{InstanceManager.LastKillError}'");
if (InstanceManager.LastTickError.Length > 0) Console.WriteLine("  TICK ERROR: " + InstanceManager.LastTickError);
var snap2 = mgr.Snapshot();
foreach (var s in snap2) Console.WriteLine($"  slot {s.Slot} pid {s.Pid} state={s.State} exitedUtc={s.ExitedUtc} window=0x{s.Hwnd:X}");
var killed = snap2.First(s => s.Slot == killSlot);
Check(killed.State == InstanceState.Exited, $"slot {killSlot} exited");
Check(snap2.Count(s => s.State != InstanceState.Exited) == 2, "the other 2 instances stay alive");

Console.WriteLine("== 5. kill all + second lock cycle ==");
mgr.KillAll();
await WaitSnap(s => s.All(x => x.State == InstanceState.Exited), 12);
if (InstanceManager.LastTickError.Length > 0) Console.WriteLine("  TICK ERROR: " + InstanceManager.LastTickError);
snap2 = mgr.Snapshot();
foreach (var s in snap2) Console.WriteLine($"  slot {s.Slot} pid {s.Pid} state={s.State} exitedUtc={s.ExitedUtc}");
Check(snap2.All(s => s.State == InstanceState.Exited), "all exited");
var afterKill = SingletonLock.TryLock();
var killDeadline = DateTime.UtcNow.AddSeconds(15);
while (afterKill != LockResult.NotFound && DateTime.UtcNow < killDeadline)
{
    await Task.Delay(250);
    afterKill = SingletonLock.TryLock();
}
Console.WriteLine($"  SingletonLock.TryLock after kill all = {afterKill}");
Check(afterKill == LockResult.NotFound, "singleton event gone (NotFound) after all exited");

var d = await mgr.LaunchAsync(null, null);
Check(d != null, "relaunch after kill all");
Console.WriteLine($"  after relaunch: state={d?.State} pid={d?.Pid} note='{d?.StatusNote}' tickErr='{InstanceManager.LastTickError}'");
var lockAfter = SingletonLock.TryLock();
var lockDeadline = DateTime.UtcNow.AddSeconds(15);
int step = 0;
while (lockAfter != LockResult.AlreadyLocked && DateTime.UtcNow < lockDeadline)
{
    var alive = d != null && System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").Any(p => p.Id == d.Pid);
    Console.WriteLine($"    t+{step * 500}ms TryLock={lockAfter} detail='{SingletonLock.LastDetail}' alive={alive} state={mgr.Snapshot().FirstOrDefault(x => x.Pid == d!.Pid)?.State}");
    await Task.Delay(500);
    step++;
    lockAfter = SingletonLock.TryLock();
}
Check(lockAfter == LockResult.AlreadyLocked, "second cycle: event is locked again");
mgr.KillAll();
await WaitSnap(s => s.All(x => x.State == InstanceState.Exited), 12);

Console.WriteLine("== 6. auth: fake cookie must fail cleanly ==");
try
{
    var ticket = await RobloxAuth.GetTicketAsync("A".PadRight(400, 'B'));
    Check(false, $"fake cookie should be rejected (got ticket len {ticket.Length})");
}
catch (RobloxAuthException ex)
{
    Console.WriteLine($"  message: {ex.Message}");
    Check(true, "fake cookie rejected with RobloxAuthException");
}

Console.WriteLine("== 7. UI construction (STA) ==");
bool uiOk = true;
string uiErr = "";
var uiThread = new Thread(() =>
{
    try
    {
        var uiSettings = new AppSettings { ClientFolder = ClientFolder };
        var uiCtx = new ClientContext(ClientFolder);
        using var accDlg = new GLuaMulti.UI.AccountDialog("t", "", "", "", "", "", 0, false, 0, "", "",
            "squad", "tag", "note", "1.2.3.4:8080");
        using var setDlg = new GLuaMulti.UI.SettingsDialog(uiSettings, uiCtx, mgr, new List<Account>(), 4);
        using var hub = new GLuaMulti.UI.PlayHubDialog(new List<Account>(), new List<FavoritePlace>(), _ => "", uiSettings);
        using var radar = new GLuaMulti.UI.ServerRadarDialog(new List<Account>(), mgr, uiSettings);
        using var macroDlg = new GLuaMulti.UI.MacrosDialog(new List<MacroDefinition>(), _ => { });
        using var guide = new GLuaMulti.UI.GuideDialog();
        using var multiView = new GLuaMulti.UI.MultiViewForm(mgr);
    }
    catch (Exception ex)
    {
        uiOk = false;
        uiErr = ex.ToString();
    }
});
uiThread.SetApartmentState(ApartmentState.STA);
uiThread.Start();
uiThread.Join();
Check(uiOk, "all dialogs + Multi-View construct without exceptions" + (uiOk ? "" : ": " + uiErr));

Console.WriteLine($"\nRESULT: {pass} pass, {fail} fail");
return fail == 0 ? 0 : 1;
