using System.Diagnostics;
using GLuaMulti.Core;
using GLuaMulti.Models;

namespace GLuaMulti.UI;

/// <summary>Simple text prompt (e.g. asking for a place ID).</summary>
public sealed class PromptDialog : Form
{
    private readonly TextBox _txt;

    private PromptDialog(string title, string prompt, string initial, bool password = false)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(450, 150);
        Font = new Font("Segoe UI", 9.5f);
        ShowInTaskbar = false;
        Branding.Apply(this);

        var lbl = new Label { Text = prompt, Location = new Point(16, 14), Size = new Size(418, 40), Tag = Roles.Title };
        _txt = new TextBox { Location = new Point(16, 60), Width = 418, Text = initial, UseSystemPasswordChar = password };
        var ok = new Button { Text = "OK", Location = new Point(254, 104), Size = new Size(84, 30), DialogResult = DialogResult.OK, Tag = Roles.AccentButton };
        var cancel = new Button { Text = "Cancel", Location = new Point(346, 104), Size = new Size(84, 30), DialogResult = DialogResult.Cancel };
        AcceptButton = ok;
        CancelButton = cancel;
        Controls.AddRange(new Control[] { lbl, _txt, ok, cancel });
        Theme.Apply(this);
        Shown += (_, _) => { _txt.Focus(); _txt.SelectAll(); };
    }

    public static string? Ask(IWin32Window owner, string title, string prompt, string initial)
    {
        using var dlg = new PromptDialog(title, prompt, initial);
        return dlg.ShowDialog(owner) == DialogResult.OK ? dlg._txt.Text : null;
    }

    public static string? AskPassword(IWin32Window owner, string title, string prompt)
    {
        using var dlg = new PromptDialog(title, prompt, "", password: true);
        return dlg.ShowDialog(owner) == DialogResult.OK ? dlg._txt.Text : null;
    }
}

/// <summary>Add/edit account: cookie, default place, private server link, per-account overrides, squad/tag/note/proxy.</summary>
public sealed class AccountDialog : Form
{
    private readonly TextBox _txtCookie = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f) };
    private readonly TextBox _txtPlace = new();
    private readonly TextBox _txtLink = new();
    private readonly TextBox _txtSquad = new();
    private readonly TextBox _txtTag = new();
    private readonly TextBox _txtNote = new() { Multiline = true, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _txtProxy = new();
    private readonly NumericUpDown _numSlot = new();
    private readonly ComboBox _cmbPriority = new();
    private readonly ComboBox _cmbPresetOverride = new();
    private readonly Label _lblResult = new() { AutoSize = false, Size = new Size(600, 44), Tag = Roles.Muted };
    private readonly CheckBox _chkValidate = new() { AutoSize = true, Text = "Validate cookie with Roblox (fills username and user ID automatically)" };
    private readonly Button _btnSave = new() { Text = "Save", Size = new Size(100, 32), Tag = Roles.AccentButton };

    public string Cookie { get; private set; } = "";
    public string PlaceId { get; private set; } = "";
    public string PrivateServerLink { get; private set; } = "";
    public string Username { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public long UserId { get; private set; }
    public string StatusText { get; private set; } = "Not checked";
    public int PreferredSlot { get; private set; }
    public string PriorityOverride { get; private set; } = "";
    public string GraphicsPresetOverride { get; private set; } = "";
    public string Squad { get; private set; } = "";
    public string AccountTag { get; private set; } = "";
    public string Note { get; private set; } = "";
    public string Proxy { get; private set; } = "";

    public AccountDialog(string title, string cookie, string placeId, string privateServerLink,
        string username, string displayName, long userId, bool hasSavedCookie,
        int preferredSlot = 0, string priorityOverride = "", string graphicsPresetOverride = "",
        string squad = "", string tag = "", string note = "", string proxy = "")
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(700, 686);
        Font = new Font("Segoe UI", 9.5f);
        ShowInTaskbar = false;
        Branding.Apply(this);

        Username = username;
        DisplayName = displayName;
        UserId = userId;

        var lblCookie = new Label { Text = "Cookie .ROBLOSECURITY (prefix optional, normalised automatically):", Location = new Point(16, 12), AutoSize = true };
        _txtCookie.Location = new Point(16, 34);
        _txtCookie.Size = new Size(668, 80);
        _txtCookie.Text = cookie;

        var lblNote = new Label
        {
            Text = "Stored encrypted with Windows DPAPI — only this Windows user can read it.",
            Location = new Point(16, 118),
            AutoSize = true,
            Tag = Roles.Muted,
        };

        var lblPlace = new Label { Text = "Default place ID (optional)", Location = new Point(16, 148), AutoSize = true };
        _txtPlace.Location = new Point(16, 170);
        _txtPlace.Width = 150;
        _txtPlace.Text = placeId;

        var lblLink = new Label { Text = "Private server link (optional)", Location = new Point(182, 148), AutoSize = true };
        _txtLink.Location = new Point(182, 170);
        _txtLink.Width = 502;
        _txtLink.Text = privateServerLink;
        _txtLink.PlaceholderText = "https://www.roblox.com/share?code=...&type=Server";
        var lblLinkNote = new Label
        {
            Text = "Share link (roblox.com/share?code=…&type=Server) or invite link. Overrides the place when launching.",
            Location = new Point(182, 198),
            Size = new Size(502, 40),
            Tag = Roles.Muted,
        };

        var lblOverrides = new Label { Text = "Per-account overrides (optional)", Location = new Point(16, 246), AutoSize = true };

        var lblSlot = new Label { Text = "Preferred slot (0 = auto)", Location = new Point(16, 270), AutoSize = true };
        SetupNumeric(_numSlot, 16, 292, 80, 0, 32, preferredSlot);

        var lblPriority = new Label { Text = "Process priority", Location = new Point(110, 270), AutoSize = true };
        SetupCombo(_cmbPriority, 110, 292, 140);
        _cmbPriority.Items.AddRange(new object[] { "Use Settings default", "Normal", "BelowNormal", "Idle" });
        _cmbPriority.SelectedIndex = (priorityOverride ?? "").Trim().ToLowerInvariant() switch
        {
            "normal" => 1,
            "belownormal" => 2,
            "idle" => 3,
            _ => 0,
        };

        var lblPreset = new Label { Text = "Graphics preset", Location = new Point(264, 270), AutoSize = true };
        SetupCombo(_cmbPresetOverride, 264, 292, 140);
        _cmbPresetOverride.Items.AddRange(new object[] { "Use Settings default", "Default", "Low", "Minimal", "Custom" });
        _cmbPresetOverride.SelectedIndex = (graphicsPresetOverride ?? "").Trim().ToLowerInvariant() switch
        {
            "default" => 1,
            "low" => 2,
            "minimal" => 3,
            "custom" => 4,
            _ => 0,
        };

        var lblOverrideNote = new Label
        {
            Text = "Overrides the global default for this account. Slot 0 picks any free slot.",
            Location = new Point(420, 270),
            Size = new Size(280, 48),
            Tag = Roles.Muted,
        };

        var grp = new GroupBox
        {
            Text = "Organization, notes & proxy",
            Location = new Point(16, 344),
            Size = new Size(668, 176),
        };
        grp.Controls.Add(new Label { Text = "Squad / group", Location = new Point(12, 22), AutoSize = true });
        _txtSquad.Location = new Point(12, 44);
        _txtSquad.Width = 140;
        _txtSquad.Text = squad;
        grp.Controls.Add(new Label { Text = "Tag", Location = new Point(166, 22), AutoSize = true });
        _txtTag.Location = new Point(166, 44);
        _txtTag.Width = 140;
        _txtTag.Text = tag;
        grp.Controls.Add(new Label { Text = "Proxy override (optional)", Location = new Point(320, 22), AutoSize = true });
        _txtProxy.Location = new Point(320, 44);
        _txtProxy.Width = 336;
        _txtProxy.Text = proxy;
        grp.Controls.Add(new Label
        {
            Text = "Empty = use Settings default. ip:port, ip:port:user:pass or http://user:pass@host:port. Stored DPAPI-encrypted; used for Roblox API calls.",
            Location = new Point(320, 72),
            Size = new Size(336, 56),
            Tag = Roles.Muted,
        });
        grp.Controls.Add(new Label { Text = "Note", Location = new Point(12, 92), AutoSize = true });
        _txtNote.Location = new Point(12, 114);
        _txtNote.Size = new Size(292, 50);
        _txtNote.Text = note;
        grp.Controls.AddRange(new Control[] { _txtSquad, _txtTag, _txtProxy, _txtNote });

        _chkValidate.Location = new Point(16, 530);
        _chkValidate.Checked = !hasSavedCookie;

        var lblStatus = new Label { Text = "Status:", Location = new Point(16, 566), AutoSize = true };
        _lblResult.Location = new Point(74, 566);

        _btnSave.Location = new Point(468, 638);
        _btnSave.Click += async (_, _) => await SaveAsync();
        var btnCancel = new Button { Text = "Cancel", Size = new Size(100, 32), Location = new Point(578, 638), DialogResult = DialogResult.Cancel };

        AcceptButton = _btnSave;
        CancelButton = btnCancel;

        Controls.AddRange(new Control[]
        {
            lblCookie, _txtCookie, lblNote, lblPlace, _txtPlace, lblLink, _txtLink, lblLinkNote,
            lblOverrides, lblSlot, _numSlot, lblPriority, _cmbPriority, lblPreset, _cmbPresetOverride, lblOverrideNote,
            grp, _chkValidate, lblStatus, _lblResult, _btnSave, btnCancel,
        });
        Theme.Apply(this);
    }

    private async Task SaveAsync()
    {
        var cookie = RobloxAuth.NormalizeCookie(_txtCookie.Text);
        if (cookie.Length < 20)
        {
            MessageBox.Show(this, "Cookie is empty or too short.", "GLua Multi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var place = _txtPlace.Text.Trim();
        if (place.Length > 0 && (!long.TryParse(place, out var pid) || pid <= 0))
        {
            MessageBox.Show(this, "Place ID must be a positive number.", "GLua Multi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var proxyRaw = _txtProxy.Text.Trim();
        if (proxyRaw.Length > 0)
        {
            try { ProxyConfig.Normalize(proxyRaw); }
            catch (FormatException ex)
            {
                MessageBox.Show(this, ex.Message, "Proxy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        _btnSave.Enabled = false;
        SetResult("Checking cookie…", Roles.Muted);
        try
        {
            if (_chkValidate.Checked)
            {
                var u = await RobloxAuth.GetUserInfoAsync(cookie, default, proxyRaw);
                Username = u.Name;
                DisplayName = u.DisplayName;
                UserId = u.Id;
                StatusText = "OK";
                SetResult($"✓ {u.DisplayName} (@{u.Name}, id {u.Id})", Roles.Ok);
            }
            else
            {
                StatusText = "Not checked";
                SetResult("Skipped.", Roles.Muted);
            }

            Cookie = cookie;
            PlaceId = place;
            PrivateServerLink = _txtLink.Text.Trim();
            PreferredSlot = (int)_numSlot.Value;
            PriorityOverride = _cmbPriority.SelectedIndex <= 0 ? "" : _cmbPriority.SelectedItem as string ?? "";
            GraphicsPresetOverride = _cmbPresetOverride.SelectedIndex <= 0 ? "" : _cmbPresetOverride.SelectedItem as string ?? "";
            Squad = _txtSquad.Text.Trim();
            AccountTag = _txtTag.Text.Trim();
            Note = _txtNote.Text.Trim();
            Proxy = proxyRaw.Length == 0 ? "" : ProxyConfig.Normalize(proxyRaw);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            StatusText = "Invalid: " + ex.Message;
            SetResult("✗ " + ex.Message, Roles.Error);
        }
        finally
        {
            _btnSave.Enabled = true;
        }
    }

    private void SetResult(string text, string role)
    {
        _lblResult.Tag = role;
        _lblResult.ForeColor = role == Roles.Ok ? Theme.Current.Ok : role == Roles.Error ? Theme.Current.Error : Theme.Current.Muted;
        _lblResult.Text = text;
    }

    private static void SetupNumeric(NumericUpDown n, int x, int y, int width, int min, int max, int value)
    {
        n.Location = new Point(x, y);
        n.Width = width;
        n.Minimum = min;
        n.Maximum = max;
        n.Value = Math.Clamp(value, min, max);
    }

    private static void SetupCombo(ComboBox c, int x, int y, int width)
    {
        c.Location = new Point(x, y);
        c.Width = width;
        c.DropDownStyle = ComboBoxStyle.DropDownList;
    }
}

/// <summary>Tabbed settings window; edits a copy and exposes it as <see cref="Result"/>.</summary>
public sealed class SettingsDialog : Form
{
    private readonly AppSettings _s;
    private readonly InstanceManager _manager;
    private readonly IReadOnlyList<Account> _accounts;

    private readonly TextBox _txtFolder = new();
    private readonly NumericUpDown _numSlots = new();
    private readonly ComboBox _cmbTheme = new();
    private readonly ComboBox _cmbLanguage = new();
    private readonly ComboBox _cmbPriority = new();
    private readonly TextBox _txtPlace = new();
    private readonly TextBox _txtLink = new();
    private readonly TextBox _txtTitle = new();
    private readonly CheckBox _chkAutoFocus = new() { AutoSize = true, Text = "Focus newly opened windows" };
    private readonly CheckBox _chkPauseMinimized = new() { AutoSize = true, Text = "Reduce UI updates while minimized" };
    private readonly CheckBox _chkStartMinimized = new() { AutoSize = true, Text = "Start minimized" };
    private readonly CheckBox _chkConfirmKill = new() { AutoSize = true, Text = "Confirm Kill all" };
    private readonly CheckBox _chkConfirmExit = new() { AutoSize = true, Text = "Confirm exit while instances run" };
    private readonly CheckBox _chkMinimizeTray = new() { AutoSize = true, Text = "Minimize to system tray" };
    private readonly CheckBox _chkHotkeys = new() { AutoSize = true, Text = "Enable F6-F10 hotkeys" };
    private readonly Label _lblDiagInfo = new() { AutoSize = false, Size = new Size(196, 34), Tag = Roles.Muted, AutoEllipsis = true };

    private readonly ComboBox _cmbLayout = new();
    private readonly NumericUpDown _numCols = new();
    private readonly NumericUpDown _numRows = new();
    private readonly NumericUpDown _numW = new();
    private readonly NumericUpDown _numH = new();
    private readonly NumericUpDown _numGap = new();
    private readonly CheckBox _chkAutoArrange = new() { AutoSize = true, Text = "Arrange windows automatically when an instance opens" };
    private readonly Label _lblLayoutInfo = new() { AutoSize = false, Size = new Size(640, 60), Tag = Roles.Muted };

    private readonly ComboBox _cmbPreset = new();
    private readonly ComboBox _cmbRenderer = new();
    private readonly CheckBox _chkDpi = new() { AutoSize = true, Text = "Disable DPI scaling (smaller in-game UI)" };
    private readonly CheckBox _chkApplyLaunch = new() { AutoSize = true, Text = "Apply these graphics settings on every launch" };
    private readonly Label _lblGfxInfo = new() { AutoSize = false, Size = new Size(560, 40), Tag = Roles.Muted };
    private readonly NumericUpDown _numCustomQuality = new();
    private readonly CheckBox _chkCustomTexture = new() { AutoSize = true, Text = "Force lowest texture quality" };
    private readonly CheckBox _chkCustomMsaa = new() { AutoSize = true, Text = "Disable MSAA" };
    private readonly CheckBox _chkCustomGrass = new() { AutoSize = true, Text = "Disable grass" };
    private readonly CheckBox _chkCustomVoxelizer = new() { AutoSize = true, Text = "Pause voxelizer" };
    private readonly CheckBox _chkCustomSky = new() { AutoSize = true, Text = "Grey sky" };
    private readonly CheckBox _chkCustomCsg = new() { AutoSize = true, Text = "Reduce CSG detail" };
    private readonly ComboBox _cmbFpsCap = new();
    private readonly NumericUpDown _numGlobalQuality = new();
    private readonly CheckBox _chkSmoothPlastic = new() { AutoSize = true, Text = "Smooth Plastic (heavy textures backed up & reversible)" };
    private readonly CheckBox _chkAudioMute = new() { AutoSize = true, Text = "Mute audio" };
    private readonly CheckBox _chkFullMute = new() { AutoSize = true, Text = "Full mute" };
    private readonly CheckBox _chkCustomSkipMips = new() { AutoSize = true, Text = "Skip texture mips" };
    private readonly CheckBox _chkCustomPostFx = new() { AutoSize = true, Text = "Disable post-processing" };
    private readonly CheckBox _chkCustomHighResMips = new() { AutoSize = true, Text = "Skip high-res texture mips" };
    private readonly CheckBox _chkCustomShadows = new() { AutoSize = true, Text = "Disable shadows" };
    private readonly CheckBox _chkCustomWind = new() { AutoSize = true, Text = "Disable wind rendering" };
    private readonly List<Control> _customControls = new();

    private readonly CheckBox _chkAutoRejoin = new() { AutoSize = true, Text = "Auto-rejoin when an instance disconnects or exits" };
    private readonly NumericUpDown _numDelay = new();
    private readonly NumericUpDown _numAttempts = new();
    private readonly CheckBox _chkRename = new() { AutoSize = true, Text = "Rename Roblox window title per instance" };
    private readonly NumericUpDown _numAutoStop = new();
    private readonly NumericUpDown _numRolling = new();

    private readonly CheckBox _chkRejoinOnKick = new() { AutoSize = true, Text = "Auto-rejoin kick-related errors too (RejoinOnKick)" };
    private readonly NumericUpDown _numMaxPerHour = new();
    private readonly NumericUpDown _numCooldown = new();
    private readonly CheckBox _chkAntiAfk = new() { AutoSize = true, Text = "Enable Anti-AFK pulse" };
    private readonly NumericUpDown _numAntiAfkInterval = new();
    private readonly ComboBox _cmbAntiAfkAction = new();
    private readonly CheckBox _chkPresence = new() { AutoSize = true, Text = "Presence watchdog (Roblox presence API; needs valid accounts/cookies)" };
    private readonly CheckBox _chkFreeze = new() { AutoSize = true, Text = "Freeze / not-responding watchdog" };
    private readonly NumericUpDown _numFreezeChecks = new();
    private readonly ComboBox _cmbTapButton = new();
    private readonly NumericUpDown _numTapInterval = new();
    private readonly NumericUpDown _numTapJitter = new();
    private readonly NumericUpDown _numTapHold = new();
    private readonly NumericUpDown _numTapX = new();
    private readonly NumericUpDown _numTapY = new();

    private readonly CheckBox _chkDiscord = new() { AutoSize = true, Text = "Discord webhook notifications" };
    private readonly TextBox _txtDiscord = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _chkTelegram = new() { AutoSize = true, Text = "Telegram bot notifications" };
    private readonly TextBox _txtTelegramToken = new() { UseSystemPasswordChar = true };
    private readonly TextBox _txtTelegramChat = new();
    private readonly CheckBox _chkNotifyDisconnect = new() { AutoSize = true, Text = "On disconnect" };
    private readonly CheckBox _chkNotifyRejoin = new() { AutoSize = true, Text = "On rejoin" };
    private readonly CheckBox _chkNotifyExit = new() { AutoSize = true, Text = "On process exit" };
    private readonly Label _lblNotifyInfo = new() { AutoSize = false, Size = new Size(500, 60), Tag = Roles.Muted };

    private readonly CheckBox _chkAutoTrim = new() { AutoSize = true, Text = "Auto-trim Roblox working sets every" };
    private readonly NumericUpDown _numTrimInterval = new();
    private readonly CheckBox _chkEfficiency = new() { AutoSize = true, Text = "Efficiency mode (Windows EcoQoS) on Roblox processes (best effort)" };
    private readonly TextBox _txtProxy = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _chkShowProxy = new() { AutoSize = true, Text = "Show" };
    private readonly Label _lblHardware = new() { AutoSize = false, Size = new Size(676, 42), Tag = Roles.Muted };
    private readonly Label _lblPerfInfo = new() { AutoSize = false, Size = new Size(676, 62), Tag = Roles.Muted };

    private readonly TextBox _txtClientExe = new();
    private readonly NumericUpDown _numWaveSize = new();
    private readonly NumericUpDown _numWaveDelay = new();

    // Performance profiles & advanced performance controls.
    private readonly ComboBox _cmbProfile = new();
    private readonly ComboBox _cmbCpuMode = new();
    private readonly NumericUpDown _numCpuPercent = new();
    private readonly CheckBox _chkECore = new() { AutoSize = true, Text = "E-Core pinning (hybrid CPUs)" };
    private readonly CheckBox _chkBackgroundCore = new() { AutoSize = true, Text = "Background core pin (minimized/ghosted)" };
    private readonly CheckBox _chkThermalGuard = new() { AutoSize = true, Text = "Thermal Guard" };
    private readonly NumericUpDown _numThermalCpu = new();
    private readonly NumericUpDown _numThermalTemp = new();
    private readonly CheckBox _chkCoolMode = new() { AutoSize = true, Text = "Cool Mode (stronger throttle)" };
    private readonly CheckBox _chkStaggered = new() { AutoSize = true, Text = "Staggered wave launch" };
    private readonly NumericUpDown _numStaggerMs = new();
    private readonly CheckBox _chkScreenOffLaunch = new() { AutoSize = true, Text = "Turn screen off on launch (hide new windows)" };
    private readonly CheckBox _chkMemorySweep = new() { AutoSize = true, Text = "Deep memory sweep every" };
    private readonly NumericUpDown _numSweepSeconds = new();
    private readonly CheckBox _chkMemoryBrake = new() { AutoSize = true, Text = "Memory Safety Brake" };
    private readonly NumericUpDown _numBrakeFree = new();
    private readonly NumericUpDown _numBrakeProcess = new();
    private readonly ComboBox _cmbMemoryPriority = new();
    private readonly CheckBox _chkKernelStandby = new() { AutoSize = true, Text = "Auto kernel standby sweep (admin)" };
    private readonly ComboBox _cmbGpuPref = new();
    private readonly Label _lblProfile = new() { AutoSize = false, Tag = Roles.Muted };

    private static readonly int[] FpsCapMenu = { 0, 60, 30, 15, 10, 8 };
    private static string FpsCapLabel(int cap) => cap <= 0 ? "Off (default)" : $"{cap} FPS";

    public AppSettings Result => _s;
    public string ApplyDetail { get; private set; } = "";

    public SettingsDialog(AppSettings liveSettings, ClientContext client, InstanceManager manager,
        IReadOnlyList<Account> accounts, int startTab = 0)
    {
        _s = liveSettings.Clone();
        _manager = manager;
        _accounts = accounts;

        Text = "Settings";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(740, 670);
        Font = new Font("Segoe UI", 9.5f);
        ShowInTaskbar = false;
        Branding.Apply(this);

        var tabs = new TabControl { Location = new Point(14, 12), Size = new Size(712, 600) };
        tabs.TabPages.Add(BuildGeneralTab(client));
        tabs.TabPages.Add(BuildWindowTab());
        tabs.TabPages.Add(BuildGraphicsTab());
        tabs.TabPages.Add(BuildRejoinTab());
        tabs.TabPages.Add(BuildGuardTab());
        tabs.TabPages.Add(BuildIntegrationsTab());
        tabs.TabPages.Add(BuildPerformanceTab());
        tabs.TabPages.Add(BuildPlayHubTab());
        if (startTab >= 0 && startTab < tabs.TabPages.Count) tabs.SelectedIndex = startTab;

        var ok = new Button { Text = "Save", Size = new Size(100, 32), Location = new Point(514, 622), Tag = Roles.AccentButton };
        var cancel = new Button { Text = "Cancel", Size = new Size(100, 32), Location = new Point(624, 622), DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) => SaveAndClose();
        AcceptButton = ok;
        CancelButton = cancel;

        Controls.AddRange(new Control[] { tabs, ok, cancel });
        Theme.Apply(this);
    }

    // ------------------------------------------------------------------ tabs

    private TabPage BuildGeneralTab(ClientContext client)
    {
        var tab = new TabPage("General");

        tab.Controls.Add(MakeLabel("Client folder (contains RobloxPlayerBeta.exe)", 18, 12));
        _txtFolder.Location = new Point(18, 34);
        _txtFolder.Size = new Size(520, 26);
        _txtFolder.Text = _s.ClientFolder;
        var browse = new Button { Text = "Browse…", Location = new Point(548, 32), Size = new Size(104, 30) };
        browse.Click += (_, _) =>
        {
            using var fbd = new FolderBrowserDialog
            {
                Description = "Pick the folder that contains RobloxPlayerBeta.exe",
                SelectedPath = Directory.Exists(_txtFolder.Text) ? _txtFolder.Text : client.Folder,
                ShowNewFolderButton = false,
            };
            if (fbd.ShowDialog(this) == DialogResult.OK) _txtFolder.Text = fbd.SelectedPath;
        };

        tab.Controls.Add(MakeLabel("Max instances (slots)", 18, 74));
        SetupNumeric(_numSlots, 18, 96, 70, 1, 32, _s.MaxSlots);

        tab.Controls.Add(MakeLabel("Theme", 150, 74));
        SetupCombo(_cmbTheme, 150, 96, 100);
        _cmbTheme.Items.AddRange(new object[] { "Dark", "Light" });
        _cmbTheme.SelectedItem = string.Equals(_s.Theme, "Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark";

        tab.Controls.Add(MakeLabel("Process priority", 286, 74));
        SetupCombo(_cmbPriority, 286, 96, 140);
        _cmbPriority.Items.AddRange(LaunchPolicy.Priorities.Cast<object>().ToArray());
        _cmbPriority.SelectedItem = LaunchPolicy.NormalizePriority(_s.ProcessPriority);
        tab.Controls.Add(MakeNote("BelowNormal / Idle keeps Roblox from starving the desktop.", 442, 92, 240, 52));

        tab.Controls.Add(MakeLabel("Default place ID", 18, 136));
        _txtPlace.Location = new Point(18, 158);
        _txtPlace.Width = 140;
        _txtPlace.Text = _s.DefaultPlaceId;

        tab.Controls.Add(MakeLabel("Default private server link", 170, 136));
        _txtLink.Location = new Point(170, 158);
        _txtLink.Width = 512;
        _txtLink.Text = _s.DefaultPrivateServerLink;
        _txtLink.PlaceholderText = "https://www.roblox.com/share?code=...&type=Server";
        tab.Controls.Add(MakeNote(
            "Used when an account has no link of its own. Accepts roblox.com/share?code=…&type=Server and /games/ID?privateServerLinkCode=… links.",
            170, 186, 512, 46));

        _chkAutoFocus.Location = new Point(18, 242);
        _chkAutoFocus.Checked = _s.AutoFocusOnLaunch;
        _chkConfirmKill.Location = new Point(330, 242);
        _chkConfirmKill.Checked = _s.ConfirmKillAll;
        _chkPauseMinimized.Location = new Point(18, 266);
        _chkPauseMinimized.Checked = _s.PauseUiWhenMinimized;
        _chkConfirmExit.Location = new Point(330, 266);
        _chkConfirmExit.Checked = _s.ConfirmOnExit;
        _chkStartMinimized.Location = new Point(18, 290);
        _chkStartMinimized.Checked = _s.StartMinimized;

        tab.Controls.Add(MakeLabel("Window title template — tokens: {label} {slot} {pid}", 18, 320));
        _txtTitle.Location = new Point(18, 340);
        _txtTitle.Size = new Size(520, 26);
        _txtTitle.Text = _s.WindowTitleTemplate;
        var btnResetTitle = new Button { Text = "Reset", Location = new Point(548, 338), Size = new Size(104, 28) };
        btnResetTitle.Click += (_, _) => _txtTitle.Text = AppInfo.DefaultWindowTitleTemplate;

        var btnDiag = new Button { Text = "Copy diagnostics", Location = new Point(18, 374), Size = new Size(132, 28) };
        var btnData = new Button { Text = "Open app data folder", Location = new Point(156, 374), Size = new Size(150, 28) };
        var btnLogs = new Button { Text = "Open Roblox logs", Location = new Point(312, 374), Size = new Size(128, 28) };
        _lblDiagInfo.Location = new Point(450, 376);
        _lblDiagInfo.Text = $"App v{AppInfo.Version} · schema v{AppInfo.SettingsVersion}";

        btnDiag.Click += (_, _) =>
        {
            try
            {
                var report = Diagnostics.BuildReport(_s, new ClientContext(_s.ClientFolder), _accounts.Count, _manager.Snapshot());
                Clipboard.SetText(report);
                _lblDiagInfo.Text = "Diagnostics copied.";
            }
            catch (Exception ex)
            {
                _lblDiagInfo.Text = "Copy failed: " + ex.Message;
            }
        };
        btnData.Click += (_, _) => OpenFolder(Storage.Dir, create: true, "app data");
        btnLogs.Click += (_, _) =>
        {
            var logs = RobloxLogs.LogsDir;
            if (Directory.Exists(logs)) OpenFolder(logs, create: false, "Roblox logs");
            else OpenFolder(Path.GetDirectoryName(logs) ?? logs, create: true, "Roblox folder");
        };

        tab.Controls.Add(MakeLabel("Language", 18, 416));
        SetupCombo(_cmbLanguage, 120, 412, 90);
        _cmbLanguage.Items.AddRange(Localizer.Languages.Cast<object>().ToArray());
        _cmbLanguage.SelectedItem = Localizer.Languages.FirstOrDefault(l => l.Equals(_s.Language, StringComparison.OrdinalIgnoreCase)) ?? "en";
        _chkMinimizeTray.Location = new Point(238, 416);
        _chkMinimizeTray.Checked = _s.MinimizeToTray;
        _chkHotkeys.Location = new Point(450, 416);
        _chkHotkeys.Checked = _s.EnableHotkeys;

        tab.Controls.Add(MakeNote(
            "Settings and accounts are stored in %APPDATA%\\GLuaMulti. Cookies and secrets are encrypted with DPAPI.\n" +
            "Running multiple Roblox instances can get accounts banned — use at your own risk.",
            18, 452, 680, 54));

        tab.Controls.Add(browse);
        tab.Controls.AddRange(new Control[]
        {
            _txtFolder, _numSlots, _cmbTheme, _cmbLanguage, _cmbPriority, _txtPlace, _txtLink, _txtTitle, btnResetTitle,
            _chkAutoFocus, _chkPauseMinimized, _chkStartMinimized, _chkConfirmKill, _chkConfirmExit,
            _chkMinimizeTray, _chkHotkeys, btnDiag, btnData, btnLogs, _lblDiagInfo,
        });
        return tab;
    }

    private void OpenFolder(string path, bool create, string label)
    {
        try
        {
            if (create) Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            _lblDiagInfo.Text = $"Opened {label} folder.";
        }
        catch (Exception ex)
        {
            _lblDiagInfo.Text = "Open failed: " + ex.Message;
        }
    }

    private TabPage BuildWindowTab()
    {
        var tab = new TabPage("Window layout");

        tab.Controls.Add(MakeLabel("Layout mode", 18, 16));
        SetupCombo(_cmbLayout, 18, 40, 190);
        _cmbLayout.Items.AddRange(new object[] { "Auto (fit screen)", "Grid", "Cascade", "Custom (saved positions)" });
        _cmbLayout.SelectedIndex = WindowLayout.ParseMode(_s.LayoutMode) switch
        {
            LayoutMode.Grid => 1,
            LayoutMode.Cascade => 2,
            LayoutMode.Custom => 3,
            _ => 0,
        };

        tab.Controls.Add(MakeLabel("Columns (0 = auto)", 226, 16));
        SetupNumeric(_numCols, 226, 40, 80, 0, 8, _s.LayoutColumns);
        tab.Controls.Add(MakeLabel("Rows (0 = auto)", 360, 16));
        SetupNumeric(_numRows, 360, 40, 80, 0, 8, _s.LayoutRows);

        tab.Controls.Add(MakeLabel("Window width (0 = fill)", 18, 92));
        SetupNumeric(_numW, 18, 116, 100, 0, 7680, _s.WindowWidth);
        tab.Controls.Add(MakeLabel("Window height (0 = fill)", 182, 92));
        SetupNumeric(_numH, 182, 116, 100, 0, 4320, _s.WindowHeight);
        tab.Controls.Add(MakeLabel("Gap (px)", 346, 92));
        SetupNumeric(_numGap, 346, 116, 64, 0, 40, _s.LayoutGap);

        tab.Controls.Add(MakeNote(
            "GLua Multi can resize Roblox windows below the normal 816 × 638 minimum by bypassing its resize clamp. " +
            "Layouts use the primary screen's work area: Auto fits the largest non-overlapping grid (including 3 × 3 " +
            "on 1080p with smaller cells), Cascade offsets every window by 36 px. Grids that still do not fit report overlap.",
            18, 162, 660, 62));

        _chkAutoArrange.Location = new Point(18, 234);
        _chkAutoArrange.Checked = _s.AutoArrangeOnLaunch;

        var btnArrange = new Button { Text = "Arrange now", Location = new Point(18, 276), Size = new Size(120, 30), Tag = Roles.AccentButton };
        var btnSavePos = new Button { Text = "Save current positions", Location = new Point(148, 276), Size = new Size(170, 30) };
        var btnApplyPos = new Button { Text = "Apply saved positions", Location = new Point(328, 276), Size = new Size(170, 30) };
        var btnReset = new Button { Text = "Reset to auto", Location = new Point(508, 276), Size = new Size(120, 30) };

        btnArrange.Click += (_, _) =>
        {
            SyncLayoutFields();
            _lblLayoutInfo.Text = _manager.ArrangeAll(_s);
        };
        btnSavePos.Click += (_, _) =>
        {
            _cmbLayout.SelectedIndex = 3;
            SyncLayoutFields();
            int count = _manager.CaptureLayout(_s);
            _lblLayoutInfo.Text = count > 0
                ? $"Saved the current position of {count} window(s). Layout mode set to Custom."
                : "No open windows to save.";
        };
        btnApplyPos.Click += (_, _) =>
        {
            _cmbLayout.SelectedIndex = 3;
            SyncLayoutFields();
            _lblLayoutInfo.Text = _s.SavedLayout.Count > 0
                ? _manager.ArrangeAll(_s)
                : "No saved positions yet — arrange the windows and use \"Save current positions\" first.";
        };
        btnReset.Click += (_, _) =>
        {
            _cmbLayout.SelectedIndex = 0;
            _numCols.Value = 0;
            _numRows.Value = 0;
            _numW.Value = 0;
            _numH.Value = 0;
            _numGap.Value = 4;
            _lblLayoutInfo.Text = "Layout reset to Auto.";
        };

        tab.Controls.AddRange(new Control[]
        {
            _cmbLayout, _numCols, _numRows, _numW, _numH, _numGap, _chkAutoArrange,
            btnArrange, btnSavePos, btnApplyPos, btnReset, _lblLayoutInfo,
        });
        return tab;
    }

    private TabPage BuildGraphicsTab()
    {
        var tab = new TabPage("Graphics");

        tab.Controls.Add(MakeLabel("Preset", 18, 10));
        SetupCombo(_cmbPreset, 18, 32, 150);
        _cmbPreset.Items.AddRange(GraphicsPreset.Presets.Cast<object>().ToArray());
        _cmbPreset.SelectedItem = LaunchPolicy.NormalizePreset(_s.GraphicsPreset);

        tab.Controls.Add(MakeLabel("Renderer", 180, 10));
        SetupCombo(_cmbRenderer, 180, 32, 140);
        _cmbRenderer.Items.AddRange(GraphicsPreset.Renderers.Cast<object>().ToArray());
        _cmbRenderer.SelectedItem = GraphicsPreset.Renderers.FirstOrDefault(p => p.Equals(_s.GraphicsRenderer, StringComparison.OrdinalIgnoreCase)) ?? "Auto";

        tab.Controls.Add(MakeLabel("FPS cap (lowered only)", 332, 10));
        SetupCombo(_cmbFpsCap, 332, 32, 150);
        _cmbFpsCap.Items.AddRange(FpsCapMenu.Select(c => (object)FpsCapLabel(c)).ToArray());
        int fpsIdx = Array.IndexOf(FpsCapMenu, GraphicsPreset.NormalizeFpsCap(_s.FpsCap));
        _cmbFpsCap.SelectedIndex = fpsIdx >= 0 ? fpsIdx : 0;

        tab.Controls.Add(MakeLabel("Quality (0=off)", 494, 10));
        SetupNumeric(_numGlobalQuality, 494, 32, 60, 0, 10, Math.Clamp(_s.GlobalQualityLevel, 0, 10));

        _chkDpi.Location = new Point(18, 72);
        _chkDpi.Checked = _s.GraphicsDisableDpiScale;
        _chkApplyLaunch.Location = new Point(250, 72);
        _chkApplyLaunch.Checked = _s.ApplyGraphicsOnLaunch;

        SetupCheck(_chkSmoothPlastic, _s.SmoothPlastic, 18, 98);
        SetupCheck(_chkAudioMute, _s.AudioMute, 400, 98);
        SetupCheck(_chkFullMute, _s.FullMute, 560, 98);

        var apply = new Button { Text = "Apply now", Location = new Point(18, 132), Size = new Size(110, 30), Tag = Roles.AccentButton };
        apply.Click += (_, _) =>
        {
            SyncGraphicsFields();
            var folder = _txtFolder.Text.Trim();
            var ctx = new ClientContext(folder.Length > 0 ? folder : _s.ClientFolder);
            var (ok, detail) = GraphicsPreset.Apply(_s, ctx);
            var (rOk, rDetail) = RobloxGlobalSettings.Apply(_s);
            string smooth = "";
            if (ctx.IsValid || SmoothPlasticMode.IsApplied(ctx.Folder))
            {
                var (_, sDetail) = SmoothPlasticMode.Apply(ctx.Folder, _s.SmoothPlastic);
                smooth = " | " + sDetail;
            }
            _lblGfxInfo.Text = (ok ? "Applied: " : "Failed: ") + detail.Replace("\n", " | ") +
                               " | " + rDetail + smooth;
        };
        _lblGfxInfo.Location = new Point(140, 130);
        _lblGfxInfo.Size = new Size(548, 36);

        var grp = new GroupBox
        {
            Text = "Custom preset options (used when Preset = Custom)",
            Location = new Point(18, 176),
            Size = new Size(670, 218),
        };
        grp.Controls.Add(MakeLabel("Render quality level (1 = lowest, 10 = highest)", 14, 24));
        SetupNumeric(_numCustomQuality, 380, 20, 70, 1, 10, _s.CustomRenderQuality);
        SetupCheck(_chkCustomTexture, _s.CustomTextureLowest, 14, 54);
        SetupCheck(_chkCustomMsaa, _s.CustomDisableMsaa, 14, 78);
        SetupCheck(_chkCustomGrass, _s.CustomDisableGrass, 14, 102);
        SetupCheck(_chkCustomVoxelizer, _s.CustomPauseVoxelizer, 14, 126);
        SetupCheck(_chkCustomSky, _s.CustomGraySky, 230, 54);
        SetupCheck(_chkCustomCsg, _s.CustomReduceCsgDetail, 230, 78);
        SetupCheck(_chkCustomShadows, _s.CustomDisableShadows, 230, 102);
        SetupCheck(_chkCustomWind, _s.CustomDisableWind, 230, 126);
        SetupCheck(_chkCustomSkipMips, _s.CustomSkipMips, 440, 54);
        SetupCheck(_chkCustomPostFx, _s.CustomDisablePostFx, 440, 78);
        SetupCheck(_chkCustomHighResMips, _s.CustomSkipHighResMips, 440, 102);
        grp.Controls.Add(MakeNote(
            "Every option maps to Roblox's allowlisted Fast Flags (no free-form flags, no FPS unlockers). " +
            "Renderer, DPI scaling and FPS cap also apply to Custom.",
            14, 156, 642, 48));
        var customChildren = new Control[]
        {
            _numCustomQuality, _chkCustomTexture, _chkCustomMsaa, _chkCustomGrass,
            _chkCustomVoxelizer, _chkCustomSky, _chkCustomCsg, _chkCustomShadows, _chkCustomWind,
            _chkCustomSkipMips, _chkCustomPostFx, _chkCustomHighResMips,
        };
        grp.Controls.AddRange(customChildren);
        _customControls.AddRange(customChildren);

        _cmbPreset.SelectedIndexChanged += (_, _) => UpdateCustomControls();
        UpdateCustomControls();

        tab.Controls.Add(MakeNote(
            "Presets only write Roblox-allowlisted Fast Flags. Files: <client>\\ClientSettings\\ClientAppSettings.json and " +
            "%LOCALAPPDATA%\\Roblox\\ClientSettings\\ClientAppSettings.json (existing files are backed up once as *.gluamulti.bak " +
            "and restored on Default). FPS cap, game quality and mute are written to GlobalBasicSettings_13.xml (backed up once " +
            "and restored when all overrides are off). Smooth Plastic moves heavy .png/.dds textures to .gluamulti-smooth-plastic " +
            "and restores them when turned off. Restart clients to apply.",
            18, 404, 670, 104));

        tab.Controls.AddRange(new Control[]
        {
            _cmbPreset, _cmbRenderer, _cmbFpsCap, _numGlobalQuality, _chkDpi, _chkApplyLaunch,
            _chkSmoothPlastic, _chkAudioMute, _chkFullMute, apply, _lblGfxInfo, grp,
        });
        return tab;
    }

    private void UpdateCustomControls()
    {
        bool custom = string.Equals(_cmbPreset.SelectedItem as string, GraphicsPreset.Custom, StringComparison.OrdinalIgnoreCase);
        foreach (var c in _customControls) c.Enabled = custom;
    }

    private static void SetupCheck(CheckBox c, bool value, int x, int y)
    {
        c.Location = new Point(x, y);
        c.Checked = value;
    }

    private TabPage BuildRejoinTab()
    {
        var tab = new TabPage("Auto-rejoin");

        _chkAutoRejoin.Location = new Point(18, 20);
        _chkAutoRejoin.Checked = _s.AutoRejoin;

        tab.Controls.Add(MakeLabel("Delay before rejoining (seconds)", 18, 66));
        SetupNumeric(_numDelay, 18, 90, 80, 1, 120, _s.RejoinDelaySeconds);
        tab.Controls.Add(MakeLabel("Max rejoin attempts", 250, 66));
        SetupNumeric(_numAttempts, 250, 90, 80, 0, 50, _s.MaxRejoinAttempts);

        _chkRename.Location = new Point(18, 140);
        _chkRename.Checked = _s.RenameWindowTitles;

        tab.Controls.Add(MakeNote(
            "When auto-rejoin is on, the app watches each instance's log for disconnect lines and error codes, and also reacts " +
            "when the Roblox process exits on its own. After the delay it relaunches the same account into the same place, " +
            "job or private server. Non-retryable errors (moderation, auth, update required) stop auto-rejoin.",
            18, 178, 670, 92));

        tab.Controls.Add(MakeLabel("Scheduled auto-stop (minutes, 0 = off)", 18, 286));
        SetupNumeric(_numAutoStop, 18, 310, 80, 0, 1440, _s.AutoStopMinutes);
        tab.Controls.Add(MakeLabel("Rolling restart interval (minutes, 0 = off)", 250, 286));
        SetupNumeric(_numRolling, 250, 310, 80, 0, 1440, _s.RollingRestartMinutes);
        tab.Controls.Add(MakeNote(
            "Auto-stop kills all instances once the configured minutes elapse after the first launch. " +
            "Rolling restart recycles the oldest running instance once per interval (one at a time).",
            18, 348, 670, 54));

        tab.Controls.AddRange(new Control[] { _chkAutoRejoin, _numDelay, _numAttempts, _chkRename, _numAutoStop, _numRolling });
        return tab;
    }

    private TabPage BuildGuardTab()
    {
        var tab = new TabPage("Guard & automation");

        _chkRejoinOnKick.Location = new Point(18, 12);
        _chkRejoinOnKick.Checked = _s.RejoinOnKick;

        tab.Controls.Add(MakeLabel("Max rejoins per account per hour (0 = unlimited)", 18, 42));
        SetupNumeric(_numMaxPerHour, 18, 64, 80, 0, 200, _s.MaxRejoinsPerHour);
        tab.Controls.Add(MakeLabel("Cooldown between rejoins (seconds)", 250, 42));
        SetupNumeric(_numCooldown, 250, 64, 80, 1, 600, _s.RejoinCooldownSeconds);

        var grpAfk = new GroupBox
        {
            Text = "Anti-AFK pulse (app-side key press to each in-game window)",
            Location = new Point(18, 100),
            Size = new Size(670, 128),
        };
        _chkAntiAfk.Location = new Point(14, 24);
        _chkAntiAfk.Checked = _s.AntiAfkEnabled;
        grpAfk.Controls.Add(_chkAntiAfk);
        grpAfk.Controls.Add(MakeLabel("Interval (seconds)", 14, 56));
        SetupNumeric(_numAntiAfkInterval, 14, 78, 80, 5, 3600, _s.AntiAfkIntervalSeconds);
        grpAfk.Controls.Add(MakeLabel("Action", 220, 56));
        SetupCombo(_cmbAntiAfkAction, 220, 76, 130);
        _cmbAntiAfkAction.Items.AddRange(new object[] { "Space", "MicroClick" });
        _cmbAntiAfkAction.SelectedItem = _s.AntiAfkAction.Equals("MicroClick", StringComparison.OrdinalIgnoreCase) ? "MicroClick" : "Space";
        grpAfk.Controls.Add(MakeNote(
            "Posts Space (or a small center click) to the window; no injection. Roblox may change behavior or flag automation — use at your own risk.",
            370, 54, 286, 60));
        grpAfk.Controls.AddRange(new Control[] { _numAntiAfkInterval, _cmbAntiAfkAction });

        var grpWatch = new GroupBox
        {
            Text = "Watchdogs",
            Location = new Point(18, 236),
            Size = new Size(670, 124),
        };
        _chkPresence.Location = new Point(14, 22);
        _chkPresence.Checked = _s.PresenceWatchdogEnabled;
        grpWatch.Controls.Add(_chkPresence);
        grpWatch.Controls.Add(MakeNote(
            "Every ~45s checks Roblox presence for accounts with a user ID. Offline for 3 checks = ghosted; auto-rejoin if enabled.",
            30, 44, 620, 32));
        _chkFreeze.Location = new Point(14, 76);
        _chkFreeze.Checked = _s.FreezeWatchdogEnabled;
        grpWatch.Controls.Add(_chkFreeze);
        grpWatch.Controls.Add(MakeLabel("Hung checks before restart", 420, 78));
        SetupNumeric(_numFreezeChecks, 610, 74, 44, 2, 20, _s.FreezeThresholdChecks);
        grpWatch.Controls.Add(_numFreezeChecks);

        var grpTap = new GroupBox
        {
            Text = "Auto Tap configuration (P2 — high ban risk, toggle with F6)",
            Location = new Point(18, 368),
            Size = new Size(670, 184),
        };
        grpTap.Controls.Add(MakeLabel("Button", 14, 28));
        SetupCombo(_cmbTapButton, 70, 24, 90);
        _cmbTapButton.Items.AddRange(new object[] { "Left", "Right" });
        _cmbTapButton.SelectedItem = _s.AutoTapButton.Equals("Right", StringComparison.OrdinalIgnoreCase) ? "Right" : "Left";
        grpTap.Controls.Add(MakeLabel("Interval (ms)", 190, 28));
        SetupNumeric(_numTapInterval, 290, 24, 70, 10, 60000, _s.AutoTapIntervalMs);
        grpTap.Controls.Add(MakeLabel("Jitter %", 390, 28));
        SetupNumeric(_numTapJitter, 458, 24, 60, 0, 90, _s.AutoTapJitterPercent);
        grpTap.Controls.Add(MakeLabel("Hold (ms)", 548, 28));
        SetupNumeric(_numTapHold, 610, 24, 48, 0, 5000, _s.AutoTapHoldMs);
        grpTap.Controls.Add(MakeLabel("X % of client", 14, 66));
        SetupNumeric(_numTapX, 110, 62, 70, 0, 100, _s.AutoTapXPercent);
        grpTap.Controls.Add(MakeLabel("Y % of client", 210, 66));
        SetupNumeric(_numTapY, 310, 62, 70, 0, 100, _s.AutoTapYPercent);
        grpTap.Controls.Add(MakeNote(
            "F6 toggles Auto Tap on every in-game window using posted mouse clicks at the configured position. " +
            "Macros/Input Clone/Anti-AFK may violate Roblox rules; keep off for valuable accounts.",
            14, 104, 640, 60));
        grpTap.Controls.AddRange(new Control[]
        {
            _cmbTapButton, _numTapInterval, _numTapJitter, _numTapHold, _numTapX, _numTapY,
        });

        tab.Controls.AddRange(new Control[] { _chkRejoinOnKick, _numMaxPerHour, _numCooldown, grpAfk, grpWatch, grpTap });
        return tab;
    }

    private TabPage BuildIntegrationsTab()
    {
        var tab = new TabPage("Integrations");

        _chkDiscord.Location = new Point(18, 18);
        _chkDiscord.Checked = _s.DiscordEnabled;
        tab.Controls.Add(MakeLabel("Discord webhook URL", 18, 50));
        _txtDiscord.Location = new Point(18, 72);
        _txtDiscord.Size = new Size(620, 26);
        _txtDiscord.Text = SafeUnprotect(_s.DiscordWebhookProtected);

        _chkTelegram.Location = new Point(18, 122);
        _chkTelegram.Checked = _s.TelegramEnabled;
        tab.Controls.Add(MakeLabel("Telegram bot token", 18, 154));
        _txtTelegramToken.Location = new Point(18, 176);
        _txtTelegramToken.Size = new Size(400, 26);
        _txtTelegramToken.Text = SafeUnprotect(_s.TelegramTokenProtected);
        tab.Controls.Add(MakeLabel("Chat ID", 440, 154));
        _txtTelegramChat.Location = new Point(440, 176);
        _txtTelegramChat.Size = new Size(180, 26);
        _txtTelegramChat.Text = _s.TelegramChatId;

        _chkNotifyDisconnect.Location = new Point(18, 226);
        _chkNotifyDisconnect.Checked = _s.NotifyOnDisconnect;
        _chkNotifyRejoin.Location = new Point(220, 226);
        _chkNotifyRejoin.Checked = _s.NotifyOnRejoin;
        _chkNotifyExit.Location = new Point(400, 226);
        _chkNotifyExit.Checked = _s.NotifyOnExit;

        var btnTest = new Button { Text = "Send test notification", Location = new Point(18, 270), Size = new Size(180, 30), Tag = Roles.AccentButton };
        btnTest.Click += async (_, _) =>
        {
            var tmp = _s.Clone();
            tmp.DiscordEnabled = _chkDiscord.Checked;
            tmp.DiscordWebhookProtected = ProtectOrEmpty(_txtDiscord.Text);
            tmp.TelegramEnabled = _chkTelegram.Checked;
            tmp.TelegramTokenProtected = ProtectOrEmpty(_txtTelegramToken.Text);
            tmp.TelegramChatId = _txtTelegramChat.Text.Trim();
            if (!tmp.DiscordEnabled && !tmp.TelegramEnabled)
            {
                SetNotifyInfo("Enable Discord and/or Telegram first.", Roles.Warn);
                return;
            }
            SetNotifyInfo("Sending test notification…", Roles.Muted);
            try
            {
                var errors = await Notifier.NotifyAsync(tmp, "GLua Multi test notification.");
                SetNotifyInfo(errors.Count == 0 ? "Test notification sent." : string.Join(" | ", errors),
                    errors.Count == 0 ? Roles.Ok : Roles.Error);
            }
            catch (Exception ex)
            {
                SetNotifyInfo(ex.Message, Roles.Error);
            }
        };
        _lblNotifyInfo.Location = new Point(210, 270);

        tab.Controls.Add(MakeNote(
            "Opt-in integrations. Webhook URL and bot token are stored DPAPI-encrypted in settings.json. Notifications are " +
            "sanitized: they contain slot, account label and reason only — never cookies or private server links. " +
            "Discord requires a discord.com/discordapp.com webhook URL.",
            18, 342, 660, 96));

        tab.Controls.AddRange(new Control[]
        {
            _chkDiscord, _txtDiscord, _chkTelegram, _txtTelegramToken, _txtTelegramChat,
            _chkNotifyDisconnect, _chkNotifyRejoin, _chkNotifyExit, btnTest, _lblNotifyInfo,
        });
        return tab;
    }

    private TabPage BuildPerformanceTab()
    {
        var tab = new TabPage("Performance & OS") { AutoScroll = true, AutoScrollMinSize = new Size(0, 1062) };

        // ---------------- Boost profiles / unified performance mode
        tab.Controls.Add(MakeLabel("Performance profile (Boost — one-click unified performance mode)", 18, 10));
        SetupCombo(_cmbProfile, 18, 32, 220);
        _cmbProfile.Items.AddRange(PerformanceProfiles.Names.Cast<object>().ToArray());
        _cmbProfile.SelectedItem = PerformanceProfiles.Normalize(_s.PerformanceProfile);
        var btnLoadProfile = new Button { Text = "Load profile fields", Location = new Point(246, 31), Size = new Size(136, 30), Tag = Roles.AccentButton };
        btnLoadProfile.Click += (_, _) =>
        {
            var name = _cmbProfile.SelectedItem as string ?? PerformanceProfiles.DefaultVisuals;
            ApplyProfileToControls(PerformanceProfiles.Get(name));
            _lblPerfInfo.Text = $"Loaded '{name}'. Press Save to persist and apply. {PerformanceProfiles.Capabilities(name)}";
        };
        tab.Controls.Add(btnLoadProfile);
        _lblProfile.Location = new Point(18, 66);
        _lblProfile.Size = new Size(672, 44);
        _lblProfile.Text = PerformanceProfiles.Describe(_cmbProfile.SelectedItem as string) + " — " +
                           PerformanceProfiles.Capabilities(_cmbProfile.SelectedItem as string);
        _cmbProfile.SelectedIndexChanged += (_, _) =>
        {
            var name = _cmbProfile.SelectedItem as string;
            _lblProfile.Text = PerformanceProfiles.Describe(name) + " — " + PerformanceProfiles.Capabilities(name);
        };

        // ---------------- CPU & thermal
        var grpCpu = new GroupBox
        {
            Text = "CPU ceiling, E-core pinning, Thermal Guard & launch waves",
            Location = new Point(18, 116),
            Size = new Size(672, 158),
        };
        grpCpu.Controls.Add(MakeLabel("CPU ceiling mode", 14, 24));
        SetupCombo(_cmbCpuMode, 132, 22, 110);
        _cmbCpuMode.Items.AddRange(new object[] { "Off", "PerAccount", "Total" });
        _cmbCpuMode.SelectedItem = new[] { "Off", "PerAccount", "Total" }.FirstOrDefault(m => m.Equals(_s.CpuLimitMode, StringComparison.OrdinalIgnoreCase)) ?? "Off";
        grpCpu.Controls.Add(MakeLabel("CPU % (3–100)", 256, 24));
        SetupNumeric(_numCpuPercent, 356, 22, 56, 1, 100, _s.CpuLimitPercent);
        SetupCheck(_chkECore, _s.ECorePin, 430, 25);
        SetupCheck(_chkBackgroundCore, _s.BackgroundCorePin, 430, 49);
        grpCpu.Controls.Add(_chkECore);
        grpCpu.Controls.Add(_chkBackgroundCore);

        SetupCheck(_chkThermalGuard, _s.ThermalGuardEnabled, 14, 58);
        grpCpu.Controls.Add(MakeLabel("CPU load ≥ %", 160, 59));
        SetupNumeric(_numThermalCpu, 246, 56, 54, 10, 100, _s.ThermalCpuThresholdPercent);
        grpCpu.Controls.Add(MakeLabel("Temp ≥ °C", 314, 59));
        SetupNumeric(_numThermalTemp, 384, 56, 54, 30, 110, _s.ThermalTempThresholdC);
        SetupCheck(_chkCoolMode, _s.CoolModeEnabled, 458, 57);

        SetupCheck(_chkStaggered, _s.StaggeredLaunchEnabled, 14, 88);
        grpCpu.Controls.Add(MakeLabel("Delay ms", 190, 89));
        SetupNumeric(_numStaggerMs, 252, 86, 60, 0, 60000, _s.StaggerDelayMs);
        SetupCheck(_chkScreenOffLaunch, _s.ScreenOffOnLaunch, 342, 88);
        grpCpu.Controls.Add(MakeNote(
            "Job Object caps are hard ceilings (best effort). E-Core pinning only applies when a hybrid P/E CPU is detected. " +
            "Thermal Guard applies EcoQoS + Idle priority and caps CPU at 30% while hot. Screen-off hides windows; it is not a render kill switch.",
            14, 112, 640, 42));
        grpCpu.Controls.AddRange(new Control[]
        {
            _cmbCpuMode, _numCpuPercent, _chkThermalGuard, _numThermalCpu, _numThermalTemp, _chkCoolMode,
            _chkStaggered, _numStaggerMs, _chkScreenOffLaunch,
        });

        // ---------------- Memory & priority
        var grpMem = new GroupBox
        {
            Text = "Memory sweep, Memory Safety Brake & memory priority",
            Location = new Point(18, 286),
            Size = new Size(672, 154),
        };
        SetupCheck(_chkMemorySweep, _s.MemorySweepEnabled, 14, 25);
        SetupNumeric(_numSweepSeconds, 220, 22, 60, 5, 3600, _s.MemorySweepIntervalSeconds);
        grpMem.Controls.Add(MakeLabel("seconds", 286, 25));
        SetupCheck(_chkMemoryBrake, _s.MemorySafetyBrakeEnabled, 14, 57);
        grpMem.Controls.Add(MakeLabel("Free RAM < MB", 226, 58));
        SetupNumeric(_numBrakeFree, 328, 55, 64, 128, 65536, _s.MemoryBrakeFreeMb);
        grpMem.Controls.Add(MakeLabel("Process > MB", 404, 58));
        SetupNumeric(_numBrakeProcess, 500, 55, 64, 256, 65536, _s.MemoryBrakeProcessMb);

        grpMem.Controls.Add(MakeLabel("Memory priority", 14, 90));
        SetupCombo(_cmbMemoryPriority, 132, 88, 110);
        _cmbMemoryPriority.Items.AddRange(new object[] { "Normal", "Low", "VeryLow" });
        _cmbMemoryPriority.SelectedItem = new[] { "Normal", "Low", "VeryLow" }.FirstOrDefault(m => m.Equals(_s.MemoryPriority, StringComparison.OrdinalIgnoreCase)) ?? "Normal";
        SetupCheck(_chkKernelStandby, _s.KernelStandbySweepEnabled, 264, 89);
        grpMem.Controls.Add(MakeNote(
            "Memory sweep trims working sets every N seconds. The safety brake trims, applies EcoQoS and VeryLow memory priority when free RAM drops below " +
            "the threshold or a process exceeds the per-process ceiling, restoring the chosen priority after 30s.",
            14, 112, 644, 36));
        grpMem.Controls.AddRange(new Control[]
        {
            _chkMemorySweep, _numSweepSeconds, _chkMemoryBrake, _numBrakeFree, _numBrakeProcess,
            _cmbMemoryPriority, _chkKernelStandby,
        });

        // ---------------- Legacy auto-trim / EcoQoS
        _chkAutoTrim.Location = new Point(18, 448);
        _chkAutoTrim.Checked = _s.AutoTrimRam;
        var lblEvery = MakeLabel("seconds", 330, 449);
        SetupNumeric(_numTrimInterval, 250, 445, 70, 15, 3600, _s.AutoTrimIntervalSeconds);
        _chkEfficiency.Location = new Point(390, 448);
        _chkEfficiency.Checked = _s.EfficiencyMode;

        // ---------------- Action buttons
        var btnHardware = new Button { Text = "Scan hardware", Location = new Point(18, 482), Size = new Size(112, 30), Tag = Roles.AccentButton };
        var btnTrim = new Button { Text = "Trim all now", Location = new Point(136, 482), Size = new Size(92, 30) };
        var btnDeep = new Button { Text = "Deep RAM sweep", Location = new Point(234, 482), Size = new Size(120, 30) };
        var btnCache = new Button { Text = "Flush cache", Location = new Point(360, 482), Size = new Size(100, 30) };
        var btnClean = new Button { Text = "Clean old logs (7d)", Location = new Point(466, 482), Size = new Size(118, 30) };
        var btnEco = new Button { Text = "EcoQoS now", Location = new Point(590, 482), Size = new Size(98, 30) };

        btnHardware.Click += (_, _) => { _lblHardware.Text = MemoryTools.Scan().Summary; };
        btnTrim.Click += (_, _) =>
        {
            int n = _manager.TrimAll();
            _lblPerfInfo.Text = n == 0 ? "No running instances to trim." : $"Trimmed {n} process working set(s).";
        };
        btnDeep.Click += (_, _) =>
        {
            var (trimmed, detail) = _manager.DeepRamSweep();
            _lblPerfInfo.Text = $"Deep sweep: {trimmed} trimmed. {detail}";
        };
        btnCache.Click += (_, _) =>
        {
            var (files, bytes) = MemoryTools.FlushRobloxCache(60);
            _lblPerfInfo.Text = $"Flushed {files} stale cache file(s), {bytes / 1024.0:0.0} KB freed.";
        };
        btnClean.Click += (_, _) =>
        {
            var (files, bytes) = MemoryTools.CleanOldLogs(7);
            _lblPerfInfo.Text = $"Deleted {files} old log file(s), {bytes / 1024.0:0.0} KB freed.";
        };
        btnEco.Click += (_, _) =>
        {
            int n = _manager.ApplyEfficiencyToAll();
            _lblPerfInfo.Text = $"EcoQoS applied to {n} running instance(s) (best effort).";
        };

        _lblHardware.Location = new Point(18, 518);
        _lblHardware.Size = new Size(680, 126);
        _lblHardware.Text = "Run a hardware scan for CPU/GPU/VRAM/DXGI details, bottleneck and per-profile safe-slot estimates.";

        // ---------------- Default proxy
        tab.Controls.Add(MakeLabel("Default proxy (optional; per-account overrides win)", 18, 654));
        _txtProxy.Location = new Point(18, 676);
        _txtProxy.Size = new Size(440, 26);
        _txtProxy.Text = SafeUnprotect(_s.DefaultProxyProtected);
        _chkShowProxy.Location = new Point(470, 678);
        _chkShowProxy.CheckedChanged += (_, _) => _txtProxy.UseSystemPasswordChar = !_chkShowProxy.Checked;
        tab.Controls.Add(MakeNote(
            "ip:port, ip:port:user:pass or http://user:pass@host:port. Stored DPAPI-encrypted. Used for Roblox API calls " +
            "(cookie check, private-server resolution, Server Radar, presence watchdog). Roblox game traffic does not read " +
            "this setting — use a Windows/VPN proxy if you need per-game proxying.",
            18, 710, 672, 52));

        // ---------------- OS tweaks & pagefile
        var grpOs = new GroupBox
        {
            Text = "GPU preference, pagefile & Windows admin helpers",
            Location = new Point(18, 772),
            Size = new Size(672, 190),
        };
        grpOs.Controls.Add(MakeLabel("GPU preference (HKCU)", 14, 26));
        SetupCombo(_cmbGpuPref, 164, 22, 168);
        _cmbGpuPref.Items.AddRange(new object[] { OsTweaks.GpuPrefAutoLabel, OsTweaks.GpuPrefDgpuLabel, OsTweaks.GpuPrefIgpuLabel });
        _cmbGpuPref.SelectedIndex = OsTweaks.NormalizeGpuPreference(_s.GpuPreference) switch
        {
            "HighPerformance" => 1,
            "PowerSaving" => 2,
            _ => 0,
        };
        var btnGpu = new Button { Text = "Apply GPU pref", Location = new Point(342, 21), Size = new Size(120, 30) };
        btnGpu.Click += (_, _) =>
        {
            var folder = _txtFolder.Text.Trim();
            var exe = Path.Combine(folder.Length > 0 ? folder : _s.ClientFolder, "RobloxPlayerBeta.exe");
            var pref = _cmbGpuPref.SelectedIndex == 1 ? "HighPerformance" : _cmbGpuPref.SelectedIndex == 2 ? "PowerSaving" : "Auto";
            var (ok, detail) = OsTweaks.SetGpuPreference(exe, pref);
            _lblPerfInfo.Text = detail;
        };
        var btnPageExpand = new Button { Text = "Expand pagefile", Location = new Point(14, 60), Size = new Size(120, 30) };
        var btnPageRestore = new Button { Text = "Restore pagefile", Location = new Point(142, 60), Size = new Size(120, 30) };
        var btnStandby = new Button { Text = "Kernel standby sweep", Location = new Point(270, 60), Size = new Size(150, 30) };
        var btnCombine = new Button { Text = "Toggle page combining", Location = new Point(428, 60), Size = new Size(150, 30) };
        btnPageExpand.Click += (_, _) =>
        {
            if (MessageBox.Show(this,
                    "Expand the Windows pagefile to a recommended size (initial = half RAM, max = 1.5× RAM, clamped 4–64 GB)? " +
                    "The original PagingFiles value is backed up and can be restored. Requires administrator elevation and a restart. Continue?",
                    "Pagefile", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfo.Text = "Applying pagefile change (elevation may prompt)…";
            Application.DoEvents();
            var (_, detail) = PagefileTools.ApplyExpanded();
            _lblPerfInfo.Text = detail;
        };
        btnPageRestore.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Restore the original Windows pagefile configuration from backup (or Windows system-managed)? " +
                                      "Requires administrator elevation and a restart. Continue?",
                    "Pagefile", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfo.Text = "Restoring pagefile (elevation may prompt)…";
            Application.DoEvents();
            var (_, detail) = PagefileTools.Restore();
            _lblPerfInfo.Text = detail;
        };
        btnStandby.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Purge the Windows standby/modified memory lists now? Requires administrator elevation. Continue?",
                    "Kernel standby sweep", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfo.Text = "Running kernel standby sweep (elevation may prompt)…";
            Application.DoEvents();
            var (_, detail) = OsTweaks.IsAdministrator()
                ? MemoryTools.PurgeStandbyList(alsoEmptyWorkingSets: true)
                : OsTweaks.RunElevatedHelper(PagefileTools.StandbySweepArg);
            _lblPerfInfo.Text = detail;
        };
        btnCombine.Click += (_, _) =>
        {
            bool? current = PagefileTools.GetPageCombining();
            bool enable = current != true;
            if (MessageBox.Show(this, $"{(enable ? "Enable" : "Disable")} kernel page combining (EnablePageCombining in HKLM)? " +
                                      "Requires administrator elevation and a restart. Continue?",
                    "Page combining", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfo.Text = "Updating page combining (elevation may prompt)…";
            Application.DoEvents();
            var (_, detail) = PagefileTools.EnablePageCombining(enable);
            _lblPerfInfo.Text = detail;
        };
        var btnPerf = new Button { Text = "Windows performance options…", Location = new Point(14, 98), Size = new Size(180, 30) };
        var btnAdv = new Button { Text = "Advanced system (pagefile)…", Location = new Point(202, 98), Size = new Size(186, 30) };
        btnPerf.Click += (_, _) =>
        {
            bool ok = OsTweaks.OpenPerformanceOptions();
            _lblPerfInfo.Text = ok
                ? "Opened Windows Performance Options (visual effects / advanced)."
                : "Could not open Windows Performance Options.";
        };
        btnAdv.Click += (_, _) =>
        {
            bool admin = OsTweaks.IsAdministrator();
            bool ok = OsTweaks.OpenAdvancedSystemProperties();
            _lblPerfInfo.Text = (ok
                ? "Opened System Properties (Advanced). Pagefile changes require administrator rights."
                : "Could not open System Properties.") + (admin ? " Running as administrator." : " Not running as administrator.");
        };
        _lblPerfInfo.Location = new Point(14, 132);
        _lblPerfInfo.Size = new Size(644, 50);
        _lblPerfInfo.Text = "OS tweaks are optional and best effort. EcoQoS/GPU preference are per-user; pagefile, standby sweep and page combining require admin (UAC prompt).";
        grpOs.Controls.AddRange(new Control[]
        {
            _cmbGpuPref, btnGpu, btnPageExpand, btnPageRestore, btnStandby, btnCombine, btnPerf, btnAdv, _lblPerfInfo,
        });

        tab.Controls.Add(MakeNote(
            "No FPS unlockers, no unlisted Fast Flags, no injection. Lowered FPS caps, game quality and mute are written to " +
            "GlobalBasicSettings_13.xml with a one-time backup. RAM trim calls EmptyWorkingSet (composition can re-fault pages). " +
            "Job Objects enforce CPU ceilings; pagefile / standby / page-combining changes need administrator rights and a restart.",
            18, 976, 672, 76));

        tab.Controls.AddRange(new Control[]
        {
            _cmbProfile, _lblProfile, grpCpu, grpMem, _chkAutoTrim, _numTrimInterval, lblEvery, _chkEfficiency,
            btnHardware, btnTrim, btnDeep, btnCache, btnClean, btnEco, _lblHardware,
            _txtProxy, _chkShowProxy, grpOs,
        });
        return tab;
    }

    private void ApplyProfileToControls(PerformanceProfile p)
    {
        _cmbPreset.SelectedItem = LaunchPolicy.NormalizePreset(p.GraphicsPreset);
        _cmbFpsCap.SelectedIndex = Math.Max(0, Array.IndexOf(FpsCapMenu, GraphicsPreset.NormalizeFpsCap(p.FpsCap)));
        _numGlobalQuality.Value = Math.Clamp(p.GlobalQualityLevel, 0, 10);
        _chkSmoothPlastic.Checked = p.SmoothPlastic;
        _chkAudioMute.Checked = p.AudioMute;
        _chkFullMute.Checked = p.FullMute;
        _numCustomQuality.Value = 1;
        _chkCustomTexture.Checked = p.CustomTextureLowest;
        _chkCustomMsaa.Checked = p.CustomDisableMsaa;
        _chkCustomGrass.Checked = p.CustomDisableGrass;
        _chkCustomVoxelizer.Checked = p.CustomPauseVoxelizer;
        _chkCustomSky.Checked = p.CustomGraySky;
        _chkCustomCsg.Checked = p.CustomReduceCsgDetail;
        _chkCustomSkipMips.Checked = p.CustomSkipMips;
        _chkCustomPostFx.Checked = p.CustomDisablePostFx;
        _chkCustomHighResMips.Checked = p.CustomSkipHighResMips;
        _chkCustomShadows.Checked = p.CustomDisableShadows;
        _chkCustomWind.Checked = p.CustomDisableWind;
        UpdateCustomControls();

        _cmbCpuMode.SelectedItem = p.CpuLimitMode;
        _numCpuPercent.Value = Math.Clamp(p.CpuLimitPercent, 1, 100);
        _chkEfficiency.Checked = p.EfficiencyMode;
        _chkECore.Checked = p.ECorePin;
        _chkBackgroundCore.Checked = p.BackgroundCorePin;
        _chkThermalGuard.Checked = p.ThermalGuardEnabled;
        _chkCoolMode.Checked = p.CoolModeEnabled;
        _numThermalCpu.Value = Math.Clamp(p.ThermalCpuThresholdPercent, 10, 100);
        _numThermalTemp.Value = Math.Clamp(p.ThermalTempThresholdC, 30, 110);
        _chkAutoTrim.Checked = p.AutoTrimRam;
        _numTrimInterval.Value = Math.Clamp(p.AutoTrimIntervalSeconds, 15, 3600);
        _chkMemorySweep.Checked = p.MemorySweepEnabled;
        _numSweepSeconds.Value = Math.Clamp(p.MemorySweepIntervalSeconds, 5, 3600);
        _chkMemoryBrake.Checked = p.MemorySafetyBrakeEnabled;
        _numBrakeFree.Value = Math.Clamp(p.MemoryBrakeFreeMb, 128, 65536);
        _numBrakeProcess.Value = Math.Clamp(p.MemoryBrakeProcessMb, 256, 65536);
        _cmbMemoryPriority.SelectedItem = p.MemoryPriority;
        _chkKernelStandby.Checked = p.KernelStandbySweepEnabled;
        _chkStaggered.Checked = p.StaggeredLaunchEnabled;
        _numStaggerMs.Value = Math.Clamp(p.StaggerDelayMs, 0, 60000);
        _chkScreenOffLaunch.Checked = p.ScreenOffOnLaunch;
        _s.PerformanceProfile = p.Name;
    }

    private void SyncPerformanceFields()
    {
        _s.PerformanceProfile = PerformanceProfiles.Normalize(_cmbProfile.SelectedItem as string);
        _s.CpuLimitMode = _cmbCpuMode.SelectedItem as string ?? "Off";
        _s.CpuLimitPercent = (int)_numCpuPercent.Value;
        _s.EfficiencyMode = _chkEfficiency.Checked;
        _s.ECorePin = _chkECore.Checked;
        _s.BackgroundCorePin = _chkBackgroundCore.Checked;
        _s.ThermalGuardEnabled = _chkThermalGuard.Checked;
        _s.CoolModeEnabled = _chkCoolMode.Checked;
        _s.ThermalCpuThresholdPercent = (int)_numThermalCpu.Value;
        _s.ThermalTempThresholdC = (int)_numThermalTemp.Value;
        _s.AutoTrimRam = _chkAutoTrim.Checked;
        _s.AutoTrimIntervalSeconds = (int)_numTrimInterval.Value;
        _s.MemorySweepEnabled = _chkMemorySweep.Checked;
        _s.MemorySweepIntervalSeconds = (int)_numSweepSeconds.Value;
        _s.MemorySafetyBrakeEnabled = _chkMemoryBrake.Checked;
        _s.MemoryBrakeFreeMb = (int)_numBrakeFree.Value;
        _s.MemoryBrakeProcessMb = (int)_numBrakeProcess.Value;
        _s.MemoryPriority = _cmbMemoryPriority.SelectedItem as string ?? "Normal";
        _s.KernelStandbySweepEnabled = _chkKernelStandby.Checked;
        _s.StaggeredLaunchEnabled = _chkStaggered.Checked;
        _s.StaggerDelayMs = (int)_numStaggerMs.Value;
        _s.ScreenOffOnLaunch = _chkScreenOffLaunch.Checked;
        _s.GpuPreference = _cmbGpuPref.SelectedIndex == 1 ? "HighPerformance"
            : _cmbGpuPref.SelectedIndex == 2 ? "PowerSaving" : "Auto";
    }

    private TabPage BuildPlayHubTab()
    {
        var tab = new TabPage("Play Hub");

        tab.Controls.Add(MakeLabel("Custom client launcher executable (optional)", 18, 16));
        _txtClientExe.Location = new Point(18, 40);
        _txtClientExe.Size = new Size(500, 26);
        _txtClientExe.Text = _s.ClientExecutable;
        var browse = new Button { Text = "Browse exe…", Location = new Point(526, 38), Size = new Size(104, 30) };
        var reset = new Button { Text = "Standard", Location = new Point(638, 38), Size = new Size(50, 30) };
        browse.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Filter = "Executable (*.exe)|*.exe", Title = "Pick a launcher executable" };
            if (ofd.ShowDialog(this) == DialogResult.OK) _txtClientExe.Text = ofd.FileName;
        };
        reset.Click += (_, _) => _txtClientExe.Text = "";

        tab.Controls.Add(MakeNote(
            "Leave empty to use the slot junction of RobloxPlayerBeta.exe in the client folder (recommended, keeps the client " +
            "folder untouched). A custom launcher (Bloxstrap / Fishstrap / Voidstrap / your own exe) is user-supplied and started " +
            "as <exe> -app <launch URI>; the app does not download, bundle or verify third-party launchers.",
            18, 78, 672, 64));

        tab.Controls.Add(MakeLabel("Wave size (instances per batch)", 18, 166));
        SetupNumeric(_numWaveSize, 18, 190, 80, 1, 50, _s.WaveSize);
        tab.Controls.Add(MakeLabel("Wave delay / launch cooldown (seconds)", 250, 166));
        SetupNumeric(_numWaveDelay, 250, 190, 80, 0, 120, _s.WaveDelaySeconds);

        tab.Controls.Add(MakeNote(
            "Wave launching splits accounts into batches of Wave size; accounts in a batch are started one after another, " +
            "then the app waits Wave delay before the next batch. Play Hub adds Place/URL, Job ID, Join Friend, multi-link " +
            "private-server splitting (Balanced round-robin, Max per server, One per line), favorites and URL resolution. " +
            "Bulk cookie import reads one cookie per line (.txt); tags/notes/squads are edited in the account dialog. " +
            "Refreshing accounts re-validates cookies; Clean expired removes accounts whose last check failed.",
            18, 242, 672, 150));

        tab.Controls.AddRange(new Control[] { _txtClientExe, browse, reset, _numWaveSize, _numWaveDelay });
        return tab;
    }

    private void SetNotifyInfo(string text, string role)
    {
        _lblNotifyInfo.Text = text;
        _lblNotifyInfo.ForeColor = role == Roles.Ok ? Theme.Current.Ok
            : role == Roles.Error ? Theme.Current.Error
            : role == Roles.Warn ? Theme.Current.Warn
            : Theme.Current.Muted;
    }

    private static string SafeUnprotect(string? value)
    {
        try { return Dpapi.Unprotect(value ?? ""); } catch { return ""; }
    }

    private static string ProtectOrEmpty(string? raw)
    {
        var s = (raw ?? "").Trim();
        return s.Length == 0 ? "" : Dpapi.Protect(s);
    }

    // ------------------------------------------------------------------ helpers

    private static Label MakeLabel(string text, int x, int y) =>
        new() { Text = text, Location = new Point(x, y), AutoSize = true };

    private static Label MakeNote(string text, int x, int y, int width, int height) =>
        new() { Text = text, Location = new Point(x, y), Size = new Size(width, height), Tag = Roles.Muted };

    private static void SetupNumeric(NumericUpDown n, int x, int y, int width, int min, int max, int value)
    {
        n.Location = new Point(x, y);
        n.Width = width;
        n.Minimum = min;
        n.Maximum = max;
        n.Value = Math.Clamp(value, min, max);
    }

    private static void SetupCombo(ComboBox c, int x, int y, int width)
    {
        c.Location = new Point(x, y);
        c.Width = width;
        c.DropDownStyle = ComboBoxStyle.DropDownList;
    }

    private void SyncLayoutFields()
    {
        _s.LayoutMode = _cmbLayout.SelectedIndex switch
        {
            1 => "Grid",
            2 => "Cascade",
            3 => "Custom",
            _ => "Auto",
        };
        _s.LayoutColumns = (int)_numCols.Value;
        _s.LayoutRows = (int)_numRows.Value;
        _s.WindowWidth = (int)_numW.Value;
        _s.WindowHeight = (int)_numH.Value;
        _s.LayoutGap = (int)_numGap.Value;
        _s.AutoArrangeOnLaunch = _chkAutoArrange.Checked;
    }

    private void SyncGraphicsFields()
    {
        _s.GraphicsPreset = _cmbPreset.SelectedItem as string ?? GraphicsPreset.Default;
        _s.GraphicsRenderer = _cmbRenderer.SelectedItem as string ?? "Auto";
        _s.GraphicsDisableDpiScale = _chkDpi.Checked;
        _s.ApplyGraphicsOnLaunch = _chkApplyLaunch.Checked;
        _s.FpsCap = FpsCapMenu[Math.Clamp(_cmbFpsCap.SelectedIndex, 0, FpsCapMenu.Length - 1)];
        _s.GlobalQualityLevel = (int)_numGlobalQuality.Value;
        _s.AudioMute = _chkAudioMute.Checked;
        _s.FullMute = _chkFullMute.Checked;
        _s.SmoothPlastic = _chkSmoothPlastic.Checked;
        _s.CustomRenderQuality = (int)_numCustomQuality.Value;
        _s.CustomTextureLowest = _chkCustomTexture.Checked;
        _s.CustomDisableMsaa = _chkCustomMsaa.Checked;
        _s.CustomDisableGrass = _chkCustomGrass.Checked;
        _s.CustomPauseVoxelizer = _chkCustomVoxelizer.Checked;
        _s.CustomGraySky = _chkCustomSky.Checked;
        _s.CustomReduceCsgDetail = _chkCustomCsg.Checked;
        _s.CustomSkipMips = _chkCustomSkipMips.Checked;
        _s.CustomDisablePostFx = _chkCustomPostFx.Checked;
        _s.CustomSkipHighResMips = _chkCustomHighResMips.Checked;
        _s.CustomDisableShadows = _chkCustomShadows.Checked;
        _s.CustomDisableWind = _chkCustomWind.Checked;
    }

    private void SaveAndClose()
    {
        var folder = _txtFolder.Text.Trim();
        if (folder.Length > 0 && !File.Exists(Path.Combine(folder, "RobloxPlayerBeta.exe")))
        {
            MessageBox.Show(this, "That folder does not contain RobloxPlayerBeta.exe.", "GLua Multi",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var place = _txtPlace.Text.Trim();
        if (place.Length > 0 && (!long.TryParse(place, out var pid) || pid <= 0))
        {
            MessageBox.Show(this, "Default place ID must be a positive number.", "GLua Multi",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var proxyRaw = _txtProxy.Text.Trim();
        if (proxyRaw.Length > 0)
        {
            try { proxyRaw = ProxyConfig.Normalize(proxyRaw); }
            catch (FormatException ex)
            {
                MessageBox.Show(this, ex.Message, "Proxy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }
        var clientExe = _txtClientExe.Text.Trim();
        if (clientExe.Length > 0 && !File.Exists(clientExe))
        {
            MessageBox.Show(this, "Custom client executable was not found. Clear the field to use the standard client.",
                "GLua Multi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _s.ClientFolder = folder;
        _s.MaxSlots = (int)_numSlots.Value;
        _s.DefaultPlaceId = place;
        _s.DefaultPrivateServerLink = _txtLink.Text.Trim();
        _s.Theme = _cmbTheme.SelectedItem as string ?? "Dark";
        _s.Language = _cmbLanguage.SelectedItem as string ?? "en";
        _s.ProcessPriority = _cmbPriority.SelectedItem as string ?? "Normal";
        _s.AutoFocusOnLaunch = _chkAutoFocus.Checked;
        _s.PauseUiWhenMinimized = _chkPauseMinimized.Checked;
        _s.StartMinimized = _chkStartMinimized.Checked;
        _s.ConfirmKillAll = _chkConfirmKill.Checked;
        _s.ConfirmOnExit = _chkConfirmExit.Checked;
        _s.MinimizeToTray = _chkMinimizeTray.Checked;
        _s.EnableHotkeys = _chkHotkeys.Checked;
        var titleTemplate = _txtTitle.Text.Trim();
        _s.WindowTitleTemplate = titleTemplate.Length == 0 ? AppInfo.DefaultWindowTitleTemplate : titleTemplate;

        SyncLayoutFields();
        SyncGraphicsFields();

        _s.AutoRejoin = _chkAutoRejoin.Checked;
        _s.RejoinDelaySeconds = (int)_numDelay.Value;
        _s.MaxRejoinAttempts = (int)_numAttempts.Value;
        _s.RenameWindowTitles = _chkRename.Checked;
        _s.AutoStopMinutes = (int)_numAutoStop.Value;
        _s.RollingRestartMinutes = (int)_numRolling.Value;

        _s.RejoinOnKick = _chkRejoinOnKick.Checked;
        _s.MaxRejoinsPerHour = (int)_numMaxPerHour.Value;
        _s.RejoinCooldownSeconds = (int)_numCooldown.Value;
        _s.AntiAfkEnabled = _chkAntiAfk.Checked;
        _s.AntiAfkIntervalSeconds = (int)_numAntiAfkInterval.Value;
        _s.AntiAfkAction = _cmbAntiAfkAction.SelectedItem as string ?? "Space";
        _s.PresenceWatchdogEnabled = _chkPresence.Checked;
        _s.FreezeWatchdogEnabled = _chkFreeze.Checked;
        _s.FreezeThresholdChecks = (int)_numFreezeChecks.Value;
        _s.AutoTapButton = _cmbTapButton.SelectedItem as string ?? "Left";
        _s.AutoTapIntervalMs = (int)_numTapInterval.Value;
        _s.AutoTapJitterPercent = (int)_numTapJitter.Value;
        _s.AutoTapHoldMs = (int)_numTapHold.Value;
        _s.AutoTapXPercent = (int)_numTapX.Value;
        _s.AutoTapYPercent = (int)_numTapY.Value;

        _s.DiscordEnabled = _chkDiscord.Checked;
        _s.DiscordWebhookProtected = ProtectOrEmpty(_txtDiscord.Text);
        _s.TelegramEnabled = _chkTelegram.Checked;
        _s.TelegramTokenProtected = ProtectOrEmpty(_txtTelegramToken.Text);
        _s.TelegramChatId = _txtTelegramChat.Text.Trim();
        _s.NotifyOnDisconnect = _chkNotifyDisconnect.Checked;
        _s.NotifyOnRejoin = _chkNotifyRejoin.Checked;
        _s.NotifyOnExit = _chkNotifyExit.Checked;

        _s.AutoTrimRam = _chkAutoTrim.Checked;
        _s.AutoTrimIntervalSeconds = (int)_numTrimInterval.Value;
        _s.EfficiencyMode = _chkEfficiency.Checked;
        SyncPerformanceFields();
        _s.DefaultProxyProtected = proxyRaw.Length == 0 ? "" : Dpapi.Protect(proxyRaw);

        _s.ClientExecutable = clientExe;
        _s.WaveSize = (int)_numWaveSize.Value;
        _s.WaveDelaySeconds = (int)_numWaveDelay.Value;

        SettingsMigration.Migrate(_s);

        var ctx = new ClientContext(_s.ClientFolder);
        var details = new List<string>();
        if (ctx.IsValid && (_s.ApplyGraphicsOnLaunch || _s.GraphicsPreset != GraphicsPreset.Default || _s.FpsCap > 0))
        {
            var (ok, detail) = GraphicsPreset.Apply(_s, ctx);
            details.Add(ok ? detail : "Graphics settings failed: " + detail);
        }
        var (_, globalDetail) = RobloxGlobalSettings.Apply(_s);
        if (ctx.IsValid || SmoothPlasticMode.IsApplied(_s.ClientFolder) ||
            (!string.IsNullOrWhiteSpace(_s.ClientFolder) && _s.SmoothPlastic))
        {
            var (_, smoothDetail) = SmoothPlasticMode.Apply(_s.ClientFolder, _s.SmoothPlastic);
            details.Add(smoothDetail);
        }
        var exeForGpu = string.IsNullOrWhiteSpace(_s.ClientFolder)
            ? ""
            : Path.Combine(_s.ClientFolder, "RobloxPlayerBeta.exe");
        var gpuPref = OsTweaks.NormalizeGpuPreference(_s.GpuPreference);
        if (exeForGpu.Length > 0 && File.Exists(exeForGpu) &&
            (gpuPref != "Auto" || OsTweaks.GetGpuPreference(exeForGpu) != "Auto"))
        {
            var (_, gpuDetail) = OsTweaks.SetGpuPreference(exeForGpu, gpuPref);
            details.Add(gpuDetail);
        }
        details.Add(globalDetail);
        if (details.Count > 0) ApplyDetail = string.Join("\n", details);

        DialogResult = DialogResult.OK;
        Close();
    }
}
