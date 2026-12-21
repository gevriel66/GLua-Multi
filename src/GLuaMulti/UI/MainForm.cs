using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using GLuaMulti.Core;
using GLuaMulti.Models;

namespace GLuaMulti.UI;

public sealed class MainForm : Form
{
    private const int WM_HOTKEY = 0x0312;
    private const int HotkeyAutoTap = 1;
    private const int HotkeyClone = 2;
    private const int HotkeyRecord = 3;
    private const int HotkeyPlay = 4;
    private const int HotkeyQuickZoom = 5;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly AppSettings _settings;
    private readonly List<Account> _accounts;
    private readonly List<MacroDefinition> _macros;
    private ClientContext _client;
    private readonly InstanceManager _manager;
    private readonly System.Windows.Forms.Timer _uiTimer;

    // header
    private readonly Label _lblTitle = new();
    private readonly Label _lblSubtitle = new();
    private readonly Button _btnBrowse = new();
    private readonly Button _btnTheme = new();
    private readonly Button _btnSettings = new();
    private readonly Button _btnPlayHub = new();
    private readonly Button _btnBoost = new();
    private readonly Button _btnTools = new();

    // accounts
    private readonly ListView _lvAccounts = new();
    private readonly Label _lblAccountsHead = new();
    private readonly Button _btnAddAccount = new();
    private readonly Button _btnEditAccount = new();
    private readonly Button _btnRemoveAccount = new();
    private readonly Button _btnCheckAccount = new();
    private readonly Button _btnRefreshAll = new();
    private readonly Button _btnCleanExpired = new();
    private readonly Button _btnImportCookies = new();
    private readonly Button _btnLaunchAccount = new();
    private readonly Button _btnLaunchAll = new();
    private readonly Button _btnLaunchManual = new();

    // instances
    private readonly ListView _lvInstances = new();
    private readonly Label _lblInstancesHead = new();
    private readonly SplitContainer _split = new();
    private readonly Button _btnArrange = new();
    private readonly Button _btnMultiView = new();
    private readonly Button _btnFocus = new();
    private readonly Button _btnRejoin = new();
    private readonly Button _btnKill = new();
    private readonly Button _btnKillAll = new();
    private readonly CheckBox _chkAutoRejoin = new();
    private readonly CheckBox _chkRename = new();

    // status bar
    private readonly Label _lblStatus = new();
    private readonly Label _lblLock = new();
    private readonly Label _lblCount = new();

    // tray / automation
    private readonly NotifyIcon _tray = new();
    private Icon? _trayIcon;
    private readonly System.Windows.Forms.Timer _tapTimer = new();
    private InputClone? _inputClone;
    private MacroRecorder? _recorder;
    private MacroDefinition? _lastMacro;
    private CancellationTokenSource? _macroCts;
    private MultiViewForm? _multiView;
    private bool _autoTap;
    private bool _trayTipShown;

    private string _instSig = "";
    private int _minimizedSkip;
    private string _lastNotice = "";

    private static string OnboardingMarker => Path.Combine(Storage.Dir, "onboarding.done");

    public MainForm()
    {
        _settings = Storage.LoadSettings();
        Theme.SetMode(_settings.Theme);
        _accounts = Storage.LoadAccounts();
        _macros = Storage.LoadMacros();

        var resolved = ResolveClientFolder(_settings);
        if (!string.Equals(resolved, _settings.ClientFolder, StringComparison.OrdinalIgnoreCase))
        {
            _settings.ClientFolder = resolved;
            if (!string.IsNullOrEmpty(resolved)) Storage.SaveSettings(_settings);
        }
        _client = new ClientContext(_settings.ClientFolder);
        _manager = new InstanceManager(_client, _settings, id => _accounts.FirstOrDefault(a => a.Id == id));

        BuildUi();
        BuildTray();
        ApplyTheme();
        ApplyLanguage();

        _chkAutoRejoin.Checked = _settings.AutoRejoin;
        _chkRename.Checked = _settings.RenameWindowTitles;
        _chkAutoRejoin.CheckedChanged += (_, _) => { _settings.AutoRejoin = _chkAutoRejoin.Checked; Storage.SaveSettings(_settings); };
        _chkRename.CheckedChanged += (_, _) => { _settings.RenameWindowTitles = _chkRename.Checked; Storage.SaveSettings(_settings); };

        _uiTimer = new System.Windows.Forms.Timer { Interval = 500 };
        _uiTimer.Tick += (_, _) => RefreshInstances();

        _tapTimer.Tick += (_, _) => AutoTapTick();

        Load += (_, _) =>
        {
            UpdateClientInfo();
            RefreshAccounts();
            RefreshInstances();
            _uiTimer.Start();
            RegisterHotkeys();
            ShowOnboardingOnce();
        };

        Resize += (_, _) =>
        {
            if (WindowState == FormWindowState.Minimized && _settings.MinimizeToTray)
            {
                Hide();
                ShowInTaskbar = false;
                if (!_trayTipShown)
                {
                    _trayTipShown = true;
                    _tray.ShowBalloonTip(2500, "GLua Multi", "Still running in the tray. Double-click the icon to restore.", ToolTipIcon.Info);
                }
            }
        };

        FormClosing += (_, e) =>
        {
            // External WM_CLOSE (e.g. Task Manager / Process.CloseMainWindow) arrives as TaskManagerClosing.
            bool interactive = e.CloseReason is CloseReason.UserClosing or CloseReason.TaskManagerClosing;
            if (interactive && _settings.ConfirmOnExit && _manager.ActiveCount > 0)
            {
                var answer = MessageBox.Show(this,
                    $"{_manager.ActiveCount} Roblox instance(s) are still running.\nClose GLua Multi and kill them?",
                    "GLua Multi", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                _manager.KillAll();
            }

            _uiTimer.Stop();
            _tapTimer.Stop();
            UnregisterHotkeys();
            try { _recorder?.Dispose(); } catch { /* ignore */ }
            try { _inputClone?.Dispose(); } catch { /* ignore */ }
            try { WindowTools.RestoreAll(); } catch { /* best effort */ }
            try
            {
                _multiView?.Close();
                _multiView?.Dispose();
                _multiView = null;
            }
            catch { /* ignore */ }
            _tray.Visible = false;
            _tray.Dispose();
            try { _trayIcon?.Dispose(); } catch { /* ignore */ }
            _manager.Dispose();
        };
    }

    // ------------------------------------------------------------------ UI construction

    private void BuildUi()
    {
        Text = "GLua Multi — Instance Manager";
        Branding.Apply(this);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1100, 680);
        Size = new Size(1360, 860);
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        KeyPreview = true;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));

        root.Controls.Add(BuildHeader(), 0, 0);

        _split.Dock = DockStyle.Fill;
        _split.Orientation = Orientation.Horizontal;
        _split.Size = new Size(1200, 600);
        _split.FixedPanel = FixedPanel.Panel1;
        _split.SplitterWidth = 6;
        _split.Panel1MinSize = 180;
        _split.Panel2MinSize = 240;
        BuildAccountsPanel(_split.Panel1);
        BuildInstancesPanel(_split.Panel2);
        root.Controls.Add(_split, 0, 1);

        root.Controls.Add(BuildStatusBar(), 0, 2);
        Controls.Add(root);

        Shown += (_, _) =>
        {
            try { _split.SplitterDistance = 320; } catch { /* window too small */ }
            if (_settings.StartMinimized) WindowState = FormWindowState.Minimized;
        };
    }

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Fill, Tag = Roles.Header };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _lblTitle.Text = "GLua Multi";
        _lblTitle.Font = new Font("Segoe UI Semibold", 14.5f, FontStyle.Bold);
        _lblTitle.Tag = Roles.OnHeader;
        _lblTitle.AutoSize = true;
        _lblTitle.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
        _lblTitle.Margin = new Padding(18, 10, 0, 0);

        _lblSubtitle.AutoEllipsis = true;
        _lblSubtitle.Dock = DockStyle.Fill;
        _lblSubtitle.TextAlign = ContentAlignment.MiddleLeft;
        _lblSubtitle.Padding = new Padding(20, 0, 8, 8);
        _lblSubtitle.Tag = Roles.OnHeaderMuted;

        var actions = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Tag = Roles.Transparent,
            Margin = new Padding(0, 18, 14, 0),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };

        Configure(_btnSettings, "Settings", 96, (_, _) => OpenSettings(), accent: true);
        Configure(_btnBoost, "Boost ▾", 88, (_, _) => ShowBoostMenu(), accent: true);
        Configure(_btnTools, "Tools ▾", 92, (_, _) => ShowToolsMenu());
        Configure(_btnPlayHub, "Play Hub", 92, (_, _) => OpenPlayHub(), accent: true);
        Configure(_btnTheme, "Theme: Dark", 112, (_, _) => ToggleTheme());
        Configure(_btnBrowse, "Change folder…", 128, (_, _) => BrowseClientFolder());

        foreach (var b in new[] { _btnSettings, _btnBoost, _btnTools, _btnPlayHub, _btnTheme, _btnBrowse })
        {
            b.Margin = new Padding(6, 0, 0, 0);
            b.UseVisualStyleBackColor = false;
        }
        actions.Controls.AddRange(new Control[] { _btnSettings, _btnBoost, _btnTools, _btnPlayHub, _btnTheme, _btnBrowse });

        grid.Controls.Add(_lblTitle, 0, 0);
        grid.Controls.Add(_lblSubtitle, 0, 1);
        grid.Controls.Add(actions, 1, 0);
        grid.SetRowSpan(actions, 2);

        header.Controls.Add(grid);
        return header;
    }

    private void BuildAccountsPanel(Control host)
    {
        var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 6) };

        _lvAccounts.Dock = DockStyle.Fill;
        _lvAccounts.View = View.Details;
        _lvAccounts.FullRowSelect = true;
        _lvAccounts.HideSelection = false;
        _lvAccounts.GridLines = false;
        _lvAccounts.MultiSelect = false;
        _lvAccounts.Columns.Add("Account", 160);
        _lvAccounts.Columns.Add("User ID", 82);
        _lvAccounts.Columns.Add("Squad", 90);
        _lvAccounts.Columns.Add("Tag", 80);
        _lvAccounts.Columns.Add("Default place", 100);
        _lvAccounts.Columns.Add("Private", 62);
        _lvAccounts.Columns.Add("Cookie status", 200);
        _lvAccounts.Columns.Add("Last checked", 120);
        _lvAccounts.Columns.Add("Last used", 120);
        _lvAccounts.Columns.Add("Note", 170);
        _lvAccounts.DoubleClick += (_, _) => LaunchSelectedAccount();

        var accountMenu = new ContextMenuStrip();
        accountMenu.Items.Add("Launch", null, (_, _) => LaunchSelectedAccount());
        accountMenu.Items.Add("Check cookie", null, async (_, _) => await RecheckSelectedAccountAsync());
        accountMenu.Items.Add("Edit", null, (_, _) => EditSelectedAccount());
        accountMenu.Items.Add(new ToolStripSeparator());
        accountMenu.Items.Add("Remove", null, (_, _) => RemoveSelectedAccount());
        _lvAccounts.ContextMenuStrip = accountMenu;
        _lvAccounts.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var hit = _lvAccounts.HitTest(e.Location);
            if (hit.Item != null) hit.Item.Selected = true;
        };

        _lblAccountsHead.Dock = DockStyle.Top;
        _lblAccountsHead.Height = 28;
        _lblAccountsHead.Text = "Accounts";
        _lblAccountsHead.Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
        _lblAccountsHead.Tag = Roles.Title;
        _lblAccountsHead.TextAlign = ContentAlignment.MiddleLeft;

        Configure(_btnAddAccount, "+ Add account", 110, (_, _) => AddAccount(), accent: true);
        Configure(_btnEditAccount, "Edit", 60, (_, _) => EditSelectedAccount());
        Configure(_btnRemoveAccount, "Remove", 76, (_, _) => RemoveSelectedAccount());
        Configure(_btnCheckAccount, "Check cookie", 108, async (_, _) => await RecheckSelectedAccountAsync());
        Configure(_btnRefreshAll, "Refresh all", 96, async (_, _) => await RefreshAllAsync());
        Configure(_btnCleanExpired, "Clean expired", 108, (_, _) => CleanExpired());
        Configure(_btnImportCookies, "Import cookies…", 126, async (_, _) => await ImportCookiesAsync());
        Configure(_btnLaunchAccount, "Launch", 80, (_, _) => LaunchSelectedAccount());
        Configure(_btnLaunchAll, "Launch all", 92, (_, _) => _ = LaunchAllAccountsAsync());
        Configure(_btnLaunchManual, "Launch manual client", 150, (_, _) => _ = LaunchCoreAsync(null, null, null));

        var bar = new Panel { Dock = DockStyle.Bottom, Height = 76 };
        var row1 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, WrapContents = false, Padding = new Padding(0, 4, 0, 0) };
        var row2 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, WrapContents = false, Padding = new Padding(0, 2, 0, 0) };
        row1.Controls.AddRange(new Control[]
        {
            _btnAddAccount, _btnEditAccount, _btnRemoveAccount, _btnCheckAccount, _btnRefreshAll, _btnCleanExpired,
        });
        row2.Controls.AddRange(new Control[]
        {
            _btnImportCookies, _btnLaunchAccount, _btnLaunchAll, _btnLaunchManual,
        });
        bar.Controls.Add(row1);
        bar.Controls.Add(row2);

        wrap.Controls.Add(_lvAccounts);
        wrap.Controls.Add(bar);
        wrap.Controls.Add(_lblAccountsHead);
        host.Controls.Add(wrap);
    }

    private void BuildInstancesPanel(Control host)
    {
        var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 6) };

        _lvInstances.Dock = DockStyle.Fill;
        _lvInstances.View = View.Details;
        _lvInstances.FullRowSelect = true;
        _lvInstances.HideSelection = false;
        _lvInstances.GridLines = false;
        _lvInstances.MultiSelect = false;
        _lvInstances.Columns.Add("Slot", 48);
        _lvInstances.Columns.Add("Account", 120);
        _lvInstances.Columns.Add("Place", 90);
        _lvInstances.Columns.Add("PID", 66);
        _lvInstances.Columns.Add("Status", 112);
        _lvInstances.Columns.Add("Uptime", 72);
        _lvInstances.Columns.Add("Rejoins", 62);
        _lvInstances.Columns.Add("Window title", 190);
        _lvInstances.Columns.Add("Note", 320);
        _lvInstances.DoubleClick += (_, _) => FocusSelectedInstance();

        var instMenu = new ContextMenuStrip();
        instMenu.Items.Add("Focus", null, (_, _) => FocusSelectedInstance());
        instMenu.Items.Add("Rejoin now", null, (_, _) => RejoinSelectedInstance());
        instMenu.Items.Add(new ToolStripSeparator());
        instMenu.Items.Add("Toggle borderless", null, (_, _) => ToggleBorderlessSelected());
        instMenu.Items.Add("Toggle ghost / turn off screen (hide window)", null, (_, _) => ToggleGhostSelected());
        instMenu.Items.Add("Turn off ALL screens", null, (_, _) => TurnOffAllScreens(true));
        instMenu.Items.Add("Restore all screens", null, (_, _) => TurnOffAllScreens(false));
        instMenu.Items.Add("Quick zoom (compact corner, F7)", null, (_, _) => ToggleCompactSelected());
        instMenu.Items.Add("Turbo compact (320×180)", null, (_, _) => ToggleTurboSelected());
        instMenu.Items.Add("Micro Stamp (240×150)", null, (_, _) => ToggleMicroStampSelected());
        instMenu.Items.Add("Move to next monitor", null, (_, _) => MoveToNextMonitorSelected());
        instMenu.Items.Add("Hide/show Windows taskbar", null, (_, _) => ToggleTaskbar());
        instMenu.Items.Add("Trim RAM", null, (_, _) => TrimSelected());
        instMenu.Items.Add(new ToolStripSeparator());
        instMenu.Items.Add("Open log folder", null, (_, _) => OpenLogFolderForSelected());
        instMenu.Items.Add("Copy log path", null, (_, _) => CopyLogPathForSelected());
        instMenu.Items.Add(new ToolStripSeparator());
        instMenu.Items.Add("Kill", null, (_, _) => KillSelectedInstance());
        _lvInstances.ContextMenuStrip = instMenu;
        _lvInstances.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var hit = _lvInstances.HitTest(e.Location);
            if (hit.Item != null) hit.Item.Selected = true;
        };

        _lblInstancesHead.Dock = DockStyle.Top;
        _lblInstancesHead.Height = 28;
        _lblInstancesHead.Text = "Running instances";
        _lblInstancesHead.Font = new Font("Segoe UI Semibold", 10.5f, FontStyle.Bold);
        _lblInstancesHead.Tag = Roles.Title;
        _lblInstancesHead.TextAlign = ContentAlignment.MiddleLeft;

        Configure(_btnArrange, "Arrange ▾", 104, (_, _) => ShowArrangeMenu());
        _btnArrange.FlatStyle = FlatStyle.Flat;
        Configure(_btnMultiView, "Multi-View", 92, (_, _) => OpenMultiView());
        Configure(_btnFocus, "Focus", 66, (_, _) => FocusSelectedInstance());
        Configure(_btnRejoin, "Rejoin now", 96, (_, _) => RejoinSelectedInstance());
        Configure(_btnKill, "Kill", 58, (_, _) => KillSelectedInstance());
        Configure(_btnKillAll, "Kill all", 76, (_, _) => KillAllConfirmed());

        var menu = new ContextMenuStrip();
        _btnArrange.ContextMenuStrip = menu;
        menu.Items.Add("Auto — fit screen", null, (_, _) => SetLayoutPreset("Auto", 0, 0));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Grid — 2 columns", null, (_, _) => SetLayoutPreset("Grid", 2, 0));
        menu.Items.Add("Grid — 3 columns", null, (_, _) => SetLayoutPreset("Grid", 3, 0));
        menu.Items.Add("Grid — 2 × 2", null, (_, _) => SetLayoutPreset("Grid", 2, 2));
        menu.Items.Add("Grid — 3 × 3", null, (_, _) => SetLayoutPreset("Grid", 3, 3));
        menu.Items.Add("Cascade", null, (_, _) => SetLayoutPreset("Cascade", 0, 0));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Save current positions", null, (_, _) => SaveCurrentPositions());
        menu.Items.Add("Apply saved layout", null, (_, _) => ApplySavedPositions());

        _chkAutoRejoin.Text = "Auto-rejoin on disconnect";
        _chkAutoRejoin.AutoSize = true;
        _chkAutoRejoin.Margin = new Padding(14, 6, 6, 0);
        _chkRename.Text = "Rename window titles";
        _chkRename.AutoSize = true;
        _chkRename.Margin = new Padding(6, 6, 6, 0);

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0),
        };
        bar.Controls.AddRange(new Control[]
        {
            _btnArrange, _btnMultiView, _btnFocus, _btnRejoin, _btnKill, _btnKillAll, _chkAutoRejoin, _chkRename,
        });

        wrap.Controls.Add(_lvInstances);
        wrap.Controls.Add(bar);
        wrap.Controls.Add(_lblInstancesHead);
        host.Controls.Add(wrap);
    }

    private Control BuildStatusBar()
    {
        var bar = new Panel { Dock = DockStyle.Fill, Tag = Roles.Header };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Tag = Roles.Transparent,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _lblStatus.Dock = DockStyle.Fill;
        _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        _lblStatus.Padding = new Padding(14, 0, 0, 0);
        _lblStatus.AutoEllipsis = true;
        _lblStatus.Text = "Ready.";
        _lblStatus.Tag = Roles.OnHeader;

        _lblLock.AutoSize = true;
        _lblLock.Anchor = AnchorStyles.Right;
        _lblLock.Margin = new Padding(0, 0, 16, 0);
        _lblLock.Tag = Roles.OnHeaderMuted;
        _lblLock.Text = "Singleton event: –";

        _lblCount.AutoSize = true;
        _lblCount.Anchor = AnchorStyles.Right;
        _lblCount.Margin = new Padding(0, 0, 14, 0);
        _lblCount.Tag = Roles.OnHeaderMuted;
        _lblCount.Text = "Instances: 0";

        grid.Controls.Add(_lblStatus, 0, 0);
        grid.Controls.Add(_lblLock, 1, 0);
        grid.Controls.Add(_lblCount, 2, 0);
        bar.Controls.Add(grid);
        return bar;
    }

    private static void Configure(Button button, string text, int minWidth, EventHandler onClick, bool accent = false)
    {
        button.Text = text;
        button.AutoSize = true;
        button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        button.MinimumSize = new Size(minWidth, 28);
        button.Margin = new Padding(0, 0, 6, 0);
        button.Padding = new Padding(4, 0, 4, 0);
        button.Tag = accent ? Roles.AccentButton : null;
        button.Click += onClick;
    }

    // ------------------------------------------------------------------ tray

    private void BuildTray()
    {
        _trayIcon = Branding.CreateIcon(16) ?? Branding.CreateIcon(32);
        _tray.Icon = _trayIcon ?? SystemIcons.Application;
        _tray.Text = "GLua Multi";
        _tray.Visible = true;
        _tray.DoubleClick += (_, _) => RestoreFromTray();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Show GLua Multi", null, (_, _) => RestoreFromTray());
        menu.Items.Add("Turn off all screens", null, (_, _) => TurnOffAllScreens(true));
        menu.Items.Add("Restore all screens", null, (_, _) => TurnOffAllScreens(false));
        menu.Items.Add("Restore all window tweaks", null, (_, _) =>
        {
            WindowTools.RestoreAll();
            SetStatus("Restored borderless styles, un-ghosted windows and the Windows taskbar.");
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Kill all instances", null, (_, _) => KillAllConfirmed());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Close());
        _tray.ContextMenuStrip = menu;
    }

    private void RestoreFromTray()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    // ------------------------------------------------------------------ hotkeys & automation

    private void RegisterHotkeys()
    {
        UnregisterHotkeys();
        if (!_settings.EnableHotkeys || !IsHandleCreated) return;
        _ = RegisterHotKey(Handle, HotkeyAutoTap, 0, 0x75) &
            RegisterHotKey(Handle, HotkeyQuickZoom, 0, 0x76) &
            RegisterHotKey(Handle, HotkeyClone, 0, 0x77) &
            RegisterHotKey(Handle, HotkeyRecord, 0, 0x78) &
            RegisterHotKey(Handle, HotkeyPlay, 0, 0x79);
    }

    private void UnregisterHotkeys()
    {
        if (!IsHandleCreated) return;
        foreach (var id in new[] { HotkeyAutoTap, HotkeyQuickZoom, HotkeyClone, HotkeyRecord, HotkeyPlay })
        {
            try { UnregisterHotKey(Handle, id); } catch { /* ignore */ }
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            switch (m.WParam.ToInt32())
            {
                case HotkeyAutoTap: ToggleAutoTap(); return;
                case HotkeyQuickZoom: ToggleQuickZoomHotkey(); return;
                case HotkeyClone: ToggleInputClone(); return;
                case HotkeyRecord: ToggleRecording(); return;
                case HotkeyPlay: PlayOrStopMacro(); return;
            }
        }
        base.WndProc(ref m);
    }

    private void ToggleAutoTap()
    {
        _autoTap = !_autoTap;
        if (_autoTap)
        {
            _tapTimer.Interval = Math.Clamp(_settings.AutoTapIntervalMs, 10, 60_000);
            _tapTimer.Start();
            SetStatus($"Auto Tap ON — {_settings.AutoTapButton.ToLowerInvariant()} click every {_tapTimer.Interval} ms on in-game windows. F6 to stop.");
        }
        else
        {
            _tapTimer.Stop();
            SetStatus("Auto Tap OFF.");
        }
    }

    private void AutoTapTick()
    {
        if (!_autoTap) return;
        var targets = _manager.Snapshot()
            .Where(i => i.State == InstanceState.InGame && i.Hwnd != IntPtr.Zero)
            .Select(i => i.Hwnd)
            .ToList();
        if (targets.Count == 0) return;
        var button = _settings.AutoTapButton;
        int x = _settings.AutoTapXPercent, y = _settings.AutoTapYPercent;
        int jitter = _settings.AutoTapJitterPercent, hold = _settings.AutoTapHoldMs;
        _ = Task.Run(() =>
        {
            foreach (var h in targets)
            {
                try { Automation.AutoTap(h, x, y, button, jitter, hold); } catch { /* best effort */ }
            }
        });
    }

    private void ToggleInputClone()
    {
        if (_inputClone is { Active: true })
        {
            _inputClone.Stop();
            SetStatus("Input Clone OFF.");
            return;
        }
        _inputClone ??= new InputClone(CloneTargets);
        _inputClone.Start();
        SetStatus(_inputClone.Active
            ? "Input Clone ON — keys typed while a Roblox window is focused are posted to the other clients. F8 to stop."
            : "Input Clone could not install the keyboard hook.");
    }

    private IReadOnlyList<IntPtr> CloneTargets()
    {
        var snap = _manager.Snapshot();
        var fg = Native.GetForegroundWindow();
        if (!snap.Any(i => i.Hwnd == fg && i.State != InstanceState.Exited)) return Array.Empty<IntPtr>();
        return snap.Where(i => i.State is InstanceState.InGame or InstanceState.InApp or InstanceState.Joining &&
                               i.Hwnd != IntPtr.Zero && i.Hwnd != fg)
            .Select(i => i.Hwnd)
            .ToList();
    }

    private IntPtr FocusedRobloxHwnd()
    {
        var fg = Native.GetForegroundWindow();
        var snap = _manager.Snapshot();
        var focused = snap.FirstOrDefault(i => i.Hwnd == fg && i.State != InstanceState.Exited);
        if (focused != null) return focused.Hwnd;
        var slot = SelectedSlot();
        if (slot.HasValue) return snap.FirstOrDefault(i => i.Slot == slot.Value && i.State != InstanceState.Exited)?.Hwnd ?? IntPtr.Zero;
        return IntPtr.Zero;
    }

    private void ToggleRecording()
    {
        if (_recorder is { Active: true })
        {
            var macro = _recorder.Stop("Macro " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            _recorder.Dispose();
            _recorder = null;
            _macros.Add(macro);
            Storage.SaveMacros(_macros);
            _lastMacro = macro;
            SetStatus($"Recorded '{macro.Name}' ({macro.Steps.Count} steps). F10 plays it on in-game windows.");
            return;
        }

        var hwnd = FocusedRobloxHwnd();
        if (hwnd == IntPtr.Zero)
        {
            SetStatus("Focus a Roblox window (or select an instance row) first, then press F9.");
            return;
        }
        _recorder = new MacroRecorder(hwnd);
        _recorder.Start();
        SetStatus(_recorder.Active
            ? "Recording macro… press F9 again to stop. Clicks are stored relative to the Roblox window."
            : "Could not install the input hooks for recording.");
    }

    private void PlayOrStopMacro()
    {
        if (_macroCts != null)
        {
            _macroCts.Cancel();
            _macroCts = null;
            SetStatus("Macro playback stopped.");
            return;
        }
        var macro = _lastMacro ?? _macros.LastOrDefault();
        if (macro == null)
        {
            SetStatus("No macro recorded yet — press F9 to record one, or use Tools → Macros.");
            return;
        }
        _ = PlayMacroAsync(macro);
    }

    private async Task PlayMacroAsync(MacroDefinition macro)
    {
        var snap = _manager.Snapshot();
        var slot = SelectedSlot();
        var targets = slot.HasValue
            ? snap.Where(i => i.Slot == slot.Value && i.Hwnd != IntPtr.Zero).Select(i => i.Hwnd).ToList()
            : snap.Where(i => i.State == InstanceState.InGame && i.Hwnd != IntPtr.Zero).Select(i => i.Hwnd).ToList();
        if (targets.Count == 0)
        {
            SetStatus("No in-game windows to play the macro on.");
            return;
        }

        _macroCts = new CancellationTokenSource();
        var cts = _macroCts;
        SetStatus($"Playing '{macro.Name}' ({macro.Steps.Count} steps) on {targets.Count} window(s)…");
        try
        {
            await Automation.PlayMacroAsync(macro, targets, cts.Token);
            SetStatus($"Macro '{macro.Name}' finished.");
        }
        catch (OperationCanceledException)
        {
            SetStatus("Macro playback stopped.");
        }
        catch (Exception ex)
        {
            SetStatus("Macro failed: " + ex.Message);
        }
        finally
        {
            if (ReferenceEquals(_macroCts, cts)) _macroCts = null;
            cts.Dispose();
        }
    }

    // ------------------------------------------------------------------ theme / language

    private void ToggleTheme()
    {
        _settings.Theme = Theme.Mode == ThemeMode.Dark ? "Light" : "Dark";
        Theme.SetMode(_settings.Theme);
        Storage.SaveSettings(_settings);
        ApplyTheme();
        SetStatus($"Theme switched to {_settings.Theme}.");
    }

    private void ApplyTheme()
    {
        Theme.Apply(this);
        _btnTheme.Text = Theme.Mode == ThemeMode.Dark
            ? Localizer.T(_settings.Language, "header.theme_dark")
            : Localizer.T(_settings.Language, "header.theme_light");
        UpdateClientInfo();
        _lblStatus.ForeColor = Theme.Current.OnHeader;
        _lblLock.ForeColor = Theme.Current.OnHeaderMuted;
        _lblCount.ForeColor = Theme.Current.OnHeaderMuted;
        RefreshAccounts();
        RebuildInstancesList(_manager.Snapshot());
        RefreshLockLabel();
    }

    private void ApplyLanguage()
    {
        var lang = _settings.Language;
        Text = Localizer.T(lang, "app.title");
        _btnPlayHub.Text = Localizer.T(lang, "header.playhub");
        _btnBoost.Text = "Boost ▾";
        _btnTools.Text = Localizer.T(lang, "header.tools");
        _btnSettings.Text = Localizer.T(lang, "header.settings");
        _btnTheme.Text = Theme.Mode == ThemeMode.Dark
            ? Localizer.T(lang, "header.theme_dark")
            : Localizer.T(lang, "header.theme_light");
        _btnBrowse.Text = Localizer.T(lang, "header.change_folder");

        _lblAccountsHead.Text = Localizer.T(lang, "accounts.title");
        _lblInstancesHead.Text = Localizer.T(lang, "instances.title");
        _btnAddAccount.Text = Localizer.T(lang, "accounts.add");
        _btnEditAccount.Text = Localizer.T(lang, "accounts.edit");
        _btnRemoveAccount.Text = Localizer.T(lang, "accounts.remove");
        _btnCheckAccount.Text = Localizer.T(lang, "accounts.check");
        _btnRefreshAll.Text = Localizer.T(lang, "accounts.refresh_all");
        _btnCleanExpired.Text = Localizer.T(lang, "accounts.clean_expired");
        _btnImportCookies.Text = Localizer.T(lang, "accounts.import");
        _btnLaunchAccount.Text = Localizer.T(lang, "accounts.launch");
        _btnLaunchAll.Text = Localizer.T(lang, "accounts.launch_all");
        _btnLaunchManual.Text = Localizer.T(lang, "accounts.launch_manual");

        _btnArrange.Text = Localizer.T(lang, "instances.arrange");
        _btnMultiView.Text = Localizer.T(lang, "instances.multiview");
        _btnFocus.Text = Localizer.T(lang, "instances.focus");
        _btnRejoin.Text = Localizer.T(lang, "instances.rejoin");
        _btnKill.Text = Localizer.T(lang, "instances.kill");
        _btnKillAll.Text = Localizer.T(lang, "instances.kill_all");
        _chkAutoRejoin.Text = Localizer.T(lang, "instances.auto_rejoin");
        _chkRename.Text = Localizer.T(lang, "instances.rename");

        var accountCols = new[]
        {
            "col.account", "col.userid", "col.squad", "col.tag", "col.place", "col.private",
            "col.cookie", "col.checked", "col.used", "col.note",
        };
        for (int i = 0; i < accountCols.Length && i < _lvAccounts.Columns.Count; i++)
            _lvAccounts.Columns[i].Text = Localizer.T(lang, accountCols[i]);

        var instCols = new[]
        {
            "col.slot", "col.account", "col.place", "col.pid", "col.status", "col.uptime",
            "col.rejoins", "col.window", "col.note",
        };
        for (int i = 0; i < instCols.Length && i < _lvInstances.Columns.Count; i++)
            _lvInstances.Columns[i].Text = Localizer.T(lang, instCols[i]);

        UpdateClientInfo();
    }

    // ------------------------------------------------------------------ client folder

    private static string ResolveClientFolder(AppSettings s)
    {
        if (!string.IsNullOrWhiteSpace(s.ClientFolder) &&
            File.Exists(Path.Combine(s.ClientFolder, "RobloxPlayerBeta.exe")))
            return s.ClientFolder;

        try
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int depth = 0; depth < 4 && dir != null; depth++, dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "RobloxPlayerBeta.exe"))) return dir.FullName;
                foreach (var sub in Directory.EnumerateDirectories(dir.FullName))
                {
                    if (File.Exists(Path.Combine(sub, "RobloxPlayerBeta.exe"))) return sub;
                }
            }
        }
        catch { /* ignore */ }

        try
        {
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
        catch { /* ignore */ }

        return s.ClientFolder ?? "";
    }

    private void UpdateClientInfo()
    {
        if (_client.IsValid)
        {
            _lblSubtitle.Text = $"v{AppInfo.Version}  ·  Client v{_client.ClientVersion}  ·  {_client.Folder}";
            _lblSubtitle.ForeColor = Theme.Current.Ok;
        }
        else
        {
            _lblSubtitle.Text = $"v{AppInfo.Version}  ·  Client folder not set — click \"Change folder…\" and pick the folder containing RobloxPlayerBeta.exe";
            _lblSubtitle.ForeColor = Theme.Current.Error;
        }
    }

    private void BrowseClientFolder()
    {
        using var fbd = new FolderBrowserDialog
        {
            Description = "Pick the folder that contains RobloxPlayerBeta.exe",
            SelectedPath = _client.Folder,
            ShowNewFolderButton = false,
        };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;
        if (!File.Exists(Path.Combine(fbd.SelectedPath, "RobloxPlayerBeta.exe")))
        {
            MessageBox.Show(this, "That folder does not contain RobloxPlayerBeta.exe.", "GLua Multi",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _settings.ClientFolder = fbd.SelectedPath;
        Storage.SaveSettings(_settings);
        _client = new ClientContext(fbd.SelectedPath);
        _manager.UpdateContext(_client, _settings);
        UpdateClientInfo();
        SetStatus("Client folder updated.");
    }

    // ------------------------------------------------------------------ settings

    private void OpenSettings(int startTab = 0)
    {
        var previousFolder = _settings.ClientFolder;
        using var dlg = new SettingsDialog(_settings, _client, _manager, _accounts, startTab);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        _settings.CopyFrom(dlg.Result);
        Storage.SaveSettings(_settings);
        Theme.SetMode(_settings.Theme);

        if (!string.Equals(previousFolder, _settings.ClientFolder, StringComparison.OrdinalIgnoreCase))
        {
            _client = new ClientContext(_settings.ClientFolder);
            _manager.UpdateContext(_client, _settings);
        }
        var tuning = _manager.ActiveCount > 0 ? _manager.ApplyPerformanceTuningToAll() : "";

        _chkAutoRejoin.Checked = _settings.AutoRejoin;
        _chkRename.Checked = _settings.RenameWindowTitles;
        ApplyTheme();
        ApplyLanguage();
        RegisterHotkeys();
        _tapTimer.Interval = Math.Clamp(_settings.AutoTapIntervalMs, 10, 60_000);

        var msg = "Settings saved.";
        if (!string.IsNullOrEmpty(dlg.ApplyDetail)) msg += " Graphics: " + dlg.ApplyDetail.Replace('\n', ' ');
        if (tuning.Length > 0) msg += " " + tuning;
        SetStatus(msg);
    }

    private void ShowBoostMenu()
    {
        var menu = new ContextMenuStrip();
        var current = PerformanceProfiles.Normalize(_settings.PerformanceProfile);
        foreach (var name in PerformanceProfiles.Names)
        {
            var chosen = name;
            var item = new ToolStripMenuItem(name)
            {
                Checked = chosen.Equals(current, StringComparison.OrdinalIgnoreCase),
            };
            item.ToolTipText = PerformanceProfiles.Capabilities(chosen);
            item.Click += (_, _) => ActivateBoostProfile(chosen);
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Retune running instances", null, (_, _) => SetStatus(_manager.ApplyPerformanceTuningToAll()));
        menu.Items.Add("Turn off all screens", null, (_, _) => TurnOffAllScreens(true));
        menu.Items.Add("Restore all screens", null, (_, _) => TurnOffAllScreens(false));
        var deep = new ToolStripMenuItem("Deep RAM sweep (trim + kernel standby)");
        deep.Click += (_, _) =>
        {
            var (trimmed, detail) = _manager.DeepRamSweep();
            SetStatus($"Deep RAM sweep: {trimmed} trimmed. {detail}");
        };
        menu.Items.Add(deep);
        var cache = new ToolStripMenuItem("Flush Roblox temp cache");
        cache.Click += (_, _) =>
        {
            var (files, bytes) = MemoryTools.FlushRobloxCache(60);
            SetStatus($"Flushed {files} stale Roblox cache file(s), {bytes / 1024.0:0.0} KB freed.");
        };
        menu.Items.Add(cache);
        menu.Items.Add(new ToolStripSeparator());
        var perf = new ToolStripMenuItem("Performance & OS settings…");
        perf.Click += (_, _) => OpenSettings(6);
        menu.Items.Add(perf);

        menu.Show(_btnBoost, new Point(0, _btnBoost.Height));
    }

    private void ActivateBoostProfile(string name)
    {
        var (ok, detail) = _manager.ActivatePerformanceProfile(name);
        Storage.SaveSettings(_settings);
        SetStatus((ok ? "Boost profile active: " : "Boost profile applied with warnings: ") + detail);
    }

    private void TurnOffAllScreens(bool off)
    {
        int n = _manager.SetAllScreensOff(off);
        if (n == 0) { SetStatus("No open Roblox windows."); return; }
        SetStatus(off
            ? $"Turned off {n} window(s) (hidden; restore from the Boost menu or Restore all screens)."
            : $"Restored {n} window(s).");
    }

    private void ToggleQuickZoomHotkey()
    {
        var hwnd = FocusedRobloxHwnd();
        if (hwnd == IntPtr.Zero) { SetStatus("Focus a Roblox window (or select an instance row) first, then press F7."); return; }
        bool compact = WindowTools.ToggleCompact(hwnd, Screen.FromHandle(hwnd).WorkingArea);
        SetStatus($"Quick zoom {(compact ? "ON (compact corner)" : "OFF")} (F7).");
    }

    // ------------------------------------------------------------------ onboarding / tools

    private void ShowOnboardingOnce()
    {
        try
        {
            if (File.Exists(OnboardingMarker)) return;
            using var guide = new GuideDialog();
            guide.ShowDialog(this);
            Directory.CreateDirectory(Storage.Dir);
            File.WriteAllText(OnboardingMarker, DateTime.UtcNow.ToString("o"));
        }
        catch { /* onboarding must never block startup */ }
    }

    private void ShowToolsMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Multi-View…", null, (_, _) => OpenMultiView());
        menu.Items.Add("Server Radar…", null, (_, _) => OpenServerRadar());
        menu.Items.Add("Macros…", null, (_, _) => OpenMacros());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Export encrypted vault…", null, async (_, _) => await ExportVaultAsync());
        menu.Items.Add("Import encrypted vault…", null, async (_, _) => await ImportVaultAsync());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Copy diagnostics", null, (_, _) => CopyDiagnostics());
        menu.Items.Add("Open app data folder", null, (_, _) => OpenPath(Storage.Dir));
        menu.Items.Add(new ToolStripSeparator());

        var langMenu = new ToolStripMenuItem("Language");
        foreach (var code in Localizer.Languages)
        {
            var item = new ToolStripMenuItem(code.ToUpperInvariant())
            {
                Checked = code.Equals(_settings.Language, StringComparison.OrdinalIgnoreCase),
            };
            var chosen = code;
            item.Click += (_, _) =>
            {
                _settings.Language = chosen;
                Storage.SaveSettings(_settings);
                ApplyLanguage();
                SetStatus($"Language: {chosen}.");
            };
            langMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(langMenu);

        menu.Items.Add("Hide/show Windows taskbar", null, (_, _) => ToggleTaskbar());
        menu.Items.Add("Turn off all screens", null, (_, _) => TurnOffAllScreens(true));
        menu.Items.Add("Restore all screens", null, (_, _) => TurnOffAllScreens(false));
        menu.Items.Add("Restore all window tweaks", null, (_, _) =>
        {
            WindowTools.RestoreAll();
            SetStatus("Restored borderless styles, un-ghosted windows and the Windows taskbar.");
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Localizer.T(_settings.Language, "guide.title") + "…", null, (_, _) =>
        {
            using var guide = new GuideDialog();
            guide.ShowDialog(this);
        });

        menu.Show(_btnTools, new Point(0, _btnTools.Height));
    }

    private void OpenMultiView()
    {
        if (_multiView is { IsDisposed: false })
        {
            _multiView.Show();
            _multiView.BringToFront();
            return;
        }
        _multiView = new MultiViewForm(_manager);
        _multiView.FormClosed += (_, _) => _multiView = null;
        _multiView.Show(this);
    }

    private void OpenServerRadar()
    {
        using var dlg = new ServerRadarDialog(_accounts, _manager, _settings);
        dlg.ShowDialog(this);
        RefreshInstances();
    }

    private void OpenMacros()
    {
        using var dlg = new MacrosDialog(_macros, macro => _ = PlayMacroAsync(macro));
        dlg.ShowDialog(this);
        RefreshInstances();
    }

    private void CopyDiagnostics()
    {
        try
        {
            var report = Diagnostics.BuildReport(_settings, _client, _accounts.Count, _manager.Snapshot());
            Clipboard.SetText(report);
            SetStatus("Diagnostics copied to the clipboard (no cookies or private server links).");
        }
        catch (Exception ex)
        {
            SetStatus("Copy diagnostics failed: " + ex.Message);
        }
    }

    private void OpenPath(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SetStatus("Could not open folder: " + ex.Message);
        }
    }

    // ------------------------------------------------------------------ vault

    private async Task ExportVaultAsync()
    {
        if (_accounts.Count == 0)
        {
            SetStatus("No accounts to export.");
            return;
        }
        var password = PromptDialog.AskPassword(this, "Export encrypted vault",
            "Password for the vault (min 8 characters). It cannot be recovered if lost:");
        if (password == null) return;
        if (password.Length < 8)
        {
            MessageBox.Show(this, "Use at least 8 characters for the vault password.", "Export vault",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var confirm = PromptDialog.AskPassword(this, "Export encrypted vault", "Repeat the password:");
        if (confirm != password)
        {
            MessageBox.Show(this, "The passwords do not match.", "Export vault",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Filter = "GLua Multi vault (*.gluavault)|*.gluavault|All files (*.*)|*.*",
            FileName = $"gluamulti-vault-{DateTime.Now:yyyyMMdd-HHmm}.gluavault",
            Title = "Export encrypted vault",
        };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            await Task.Run(() => VaultBackup.Export(sfd.FileName, password, _accounts, _settings, _macros));
            SetStatus($"Vault exported: {Path.GetFileName(sfd.FileName)} ({_accounts.Count} account(s), encrypted).");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Export vault", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ImportVaultAsync()
    {
        using var ofd = new OpenFileDialog
        {
            Filter = "GLua Multi vault (*.gluavault)|*.gluavault|All files (*.*)|*.*",
            Title = "Import encrypted vault",
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        var password = PromptDialog.AskPassword(this, "Import encrypted vault", "Vault password:");
        if (password == null) return;

        VaultPayload payload;
        try
        {
            payload = await Task.Run(() => VaultBackup.Import(ofd.FileName, password));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Import vault", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        int added = 0, updated = 0;
        foreach (var imported in payload.Accounts)
        {
            var existing = (imported.UserId > 0
                    ? _accounts.FirstOrDefault(a => a.UserId == imported.UserId)
                    : null)
                ?? _accounts.FirstOrDefault(a => a.Id == imported.Id)
                ?? _accounts.FirstOrDefault(a => a.Username.Equals(imported.Username, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                _accounts.Add(imported);
                added++;
            }
            else
            {
                existing.CookieProtected = imported.CookieProtected;
                if (imported.UserId > 0) existing.UserId = imported.UserId;
                if (imported.Username.Length > 0) existing.Username = imported.Username;
                if (imported.DisplayName.Length > 0) existing.DisplayName = imported.DisplayName;
                if (imported.DefaultPlaceId.Length > 0) existing.DefaultPlaceId = imported.DefaultPlaceId;
                if (imported.PrivateServerLink.Length > 0) existing.PrivateServerLink = imported.PrivateServerLink;
                if (imported.Squad.Length > 0) existing.Squad = imported.Squad;
                if (imported.Tag.Length > 0) existing.Tag = imported.Tag;
                if (imported.Note.Length > 0) existing.Note = imported.Note;
                if (imported.ProxyProtected.Length > 0) existing.ProxyProtected = imported.ProxyProtected;
                existing.LastStatus = "Imported";
                existing.LastCheckedUtc = DateTime.UtcNow;
                updated++;
            }
        }

        foreach (var fav in payload.Favorites)
        {
            if (fav.PlaceId <= 0) continue;
            var existing = _settings.FavoritePlaces.FirstOrDefault(f => f.PlaceId == fav.PlaceId);
            if (existing == null) _settings.FavoritePlaces.Add(fav);
            else
            {
                if (fav.Name.Length > 0) existing.Name = fav.Name;
                if (fav.Creator.Length > 0) existing.Creator = fav.Creator;
            }
        }

        int macroCount = 0;
        foreach (var macro in payload.Macros)
        {
            if (_macros.Any(m => m.Id == macro.Id)) continue;
            _macros.Add(macro);
            macroCount++;
        }

        Storage.SaveAccounts(_accounts);
        Storage.SaveMacros(_macros);
        Storage.SaveSettings(_settings);
        RefreshAccounts();
        SetStatus($"Vault imported: {added} new, {updated} updated account(s), {payload.Favorites.Count} favorite(s), {macroCount} macro(s).");
    }

    // ------------------------------------------------------------------ layout actions

    private void ShowArrangeMenu()
    {
        var menu = _btnArrange.ContextMenuStrip;
        if (menu != null) menu.Show(_btnArrange, new Point(0, _btnArrange.Height));
    }

    private void SetLayoutPreset(string mode, int columns, int rows)
    {
        _settings.LayoutMode = mode;
        _settings.LayoutColumns = columns;
        _settings.LayoutRows = rows;
        Storage.SaveSettings(_settings);
        SetStatus(_manager.ArrangeAll());
    }

    private void SaveCurrentPositions()
    {
        int count = _manager.CaptureLayout();
        if (count == 0)
        {
            SetStatus("No open windows to save.");
            return;
        }
        _settings.LayoutMode = "Custom";
        Storage.SaveSettings(_settings);
        SetStatus($"Saved positions of {count} window(s) as the Custom layout.");
    }

    private void ApplySavedPositions()
    {
        if (_settings.SavedLayout.Count == 0)
        {
            SetStatus("No saved layout yet — arrange the windows and use \"Save current positions\".");
            return;
        }
        _settings.LayoutMode = "Custom";
        Storage.SaveSettings(_settings);
        SetStatus(_manager.ArrangeAll());
    }

    // ------------------------------------------------------------------ accounts

    private void RefreshAccounts(Guid? selectId = null)
    {
        if (selectId == null && _lvAccounts.SelectedItems.Count > 0)
            selectId = (Guid)_lvAccounts.SelectedItems[0].Tag!;

        _lvAccounts.BeginUpdate();
        _lvAccounts.Items.Clear();
        foreach (var a in _accounts.OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase))
        {
            var it = new ListViewItem(a.Label) { Tag = a.Id };
            it.SubItems.Add(a.UserId > 0 ? a.UserId.ToString() : "-");
            it.SubItems.Add(string.IsNullOrWhiteSpace(a.Squad) ? "-" : a.Squad);
            it.SubItems.Add(string.IsNullOrWhiteSpace(a.Tag) ? "-" : a.Tag);
            it.SubItems.Add(string.IsNullOrWhiteSpace(a.DefaultPlaceId) ? "-" : a.DefaultPlaceId);
            it.SubItems.Add(string.IsNullOrWhiteSpace(a.PrivateServerLink) ? "-" : "linked");
            it.SubItems.Add(FormatStatus(a.LastStatus));
            it.SubItems.Add(a.LastCheckedUtc.HasValue ? a.LastCheckedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "-");
            it.SubItems.Add(a.LastUsedUtc.HasValue ? a.LastUsedUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "-");
            it.SubItems.Add(string.IsNullOrWhiteSpace(a.Note) ? "-" : a.Note);
            if (!string.IsNullOrEmpty(a.LastStatus) &&
                !string.Equals(a.LastStatus, "OK", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(a.LastStatus, "Imported", StringComparison.OrdinalIgnoreCase))
                it.ForeColor = Theme.Current.Error;
            _lvAccounts.Items.Add(it);
            if (selectId.HasValue && a.Id == selectId.Value) it.Selected = true;
        }
        _lvAccounts.EndUpdate();
    }

    private static string FormatStatus(string? status)
    {
        if (string.IsNullOrEmpty(status)) return "Not checked";
        if (string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase)) return "✓ valid";
        if (string.Equals(status, "Imported", StringComparison.OrdinalIgnoreCase)) return "imported (unchecked)";
        if (status.StartsWith("Invalid", StringComparison.OrdinalIgnoreCase))
        {
            var idx = status.IndexOf(':');
            return "✗ " + (idx >= 0 ? status[(idx + 1)..].Trim() : status);
        }
        return status;
    }

    private Account? SelectedAccount()
    {
        if (_lvAccounts.SelectedItems.Count == 0) return null;
        var id = (Guid)_lvAccounts.SelectedItems[0].Tag!;
        return _accounts.FirstOrDefault(a => a.Id == id);
    }

    private void AddAccount()
    {
        using var dlg = new AccountDialog("Add account", "", _settings.DefaultPlaceId,
            _settings.DefaultPrivateServerLink, "", "", 0, hasSavedCookie: false);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var acc = new Account
        {
            Username = dlg.Username,
            DisplayName = dlg.DisplayName,
            UserId = dlg.UserId,
            CookieProtected = Dpapi.Protect(dlg.Cookie),
            DefaultPlaceId = dlg.PlaceId,
            PrivateServerLink = dlg.PrivateServerLink,
            PreferredSlot = dlg.PreferredSlot,
            PriorityOverride = dlg.PriorityOverride,
            GraphicsPresetOverride = dlg.GraphicsPresetOverride,
            Squad = dlg.Squad,
            Tag = dlg.AccountTag,
            Note = dlg.Note,
            ProxyProtected = dlg.Proxy.Length > 0 ? Dpapi.Protect(dlg.Proxy) : "",
            LastStatus = dlg.StatusText,
            LastCheckedUtc = DateTime.UtcNow,
        };
        _accounts.Add(acc);
        Storage.SaveAccounts(_accounts);
        RefreshAccounts(acc.Id);
        SetStatus($"Account {acc.Label} added.");
    }

    private void EditSelectedAccount()
    {
        var acc = SelectedAccount();
        if (acc == null) { SetStatus("Select an account in the table first."); return; }

        using var dlg = new AccountDialog($"Edit account — {acc.Label}", acc.Cookie, acc.DefaultPlaceId,
            acc.PrivateServerLink, acc.Username, acc.DisplayName, acc.UserId, hasSavedCookie: true,
            acc.PreferredSlot, acc.PriorityOverride, acc.GraphicsPresetOverride,
            acc.Squad, acc.Tag, acc.Note, acc.Proxy);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        acc.CookieProtected = Dpapi.Protect(dlg.Cookie);
        acc.DefaultPlaceId = dlg.PlaceId;
        acc.PrivateServerLink = dlg.PrivateServerLink;
        acc.PreferredSlot = dlg.PreferredSlot;
        acc.PriorityOverride = dlg.PriorityOverride;
        acc.GraphicsPresetOverride = dlg.GraphicsPresetOverride;
        acc.Squad = dlg.Squad;
        acc.Tag = dlg.AccountTag;
        acc.Note = dlg.Note;
        acc.ProxyProtected = dlg.Proxy.Length > 0 ? Dpapi.Protect(dlg.Proxy) : "";
        acc.Username = dlg.Username;
        acc.DisplayName = dlg.DisplayName;
        acc.UserId = dlg.UserId;
        acc.LastStatus = dlg.StatusText;
        acc.LastCheckedUtc = DateTime.UtcNow;
        Storage.SaveAccounts(_accounts);
        RefreshAccounts(acc.Id);
        SetStatus($"Account {acc.Label} updated.");
    }

    private void RemoveSelectedAccount()
    {
        var acc = SelectedAccount();
        if (acc == null) { SetStatus("Select an account in the table first."); return; }
        if (MessageBox.Show(this, $"Remove account {acc.Label} from the list?", "GLua Multi",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        _accounts.Remove(acc);
        Storage.SaveAccounts(_accounts);
        RefreshAccounts();
        SetStatus($"Account {acc.Label} removed.");
    }

    private async Task RecheckSelectedAccountAsync()
    {
        var acc = SelectedAccount();
        if (acc == null) { SetStatus("Select an account in the table first."); return; }

        SetStatus($"Checking cookie for {acc.Label}…");
        try
        {
            var u = await RobloxAuth.GetUserInfoAsync(acc.Cookie, default, _manager.EffectiveProxy(acc));
            acc.Username = u.Name;
            acc.DisplayName = u.DisplayName;
            acc.UserId = u.Id;
            acc.LastStatus = "OK";
            acc.LastCheckedUtc = DateTime.UtcNow;
            SetStatus($"{acc.Label}: cookie is valid (id {u.Id}).");
        }
        catch (Exception ex)
        {
            acc.LastStatus = "Invalid: " + ex.Message;
            acc.LastCheckedUtc = DateTime.UtcNow;
            SetStatus($"{acc.Label}: {ex.Message}");
        }
        Storage.SaveAccounts(_accounts);
        RefreshAccounts(acc.Id);
    }

    private async Task RefreshAllAsync()
    {
        if (_accounts.Count == 0) { SetStatus("No saved accounts."); return; }
        int ok = 0, bad = 0;
        for (int i = 0; i < _accounts.Count; i++)
        {
            var acc = _accounts[i];
            SetStatus($"Refreshing cookies… {i + 1}/{_accounts.Count} ({acc.Label})");
            try
            {
                var u = await RobloxAuth.GetUserInfoAsync(acc.Cookie, default, _manager.EffectiveProxy(acc));
                acc.Username = u.Name;
                acc.DisplayName = u.DisplayName;
                acc.UserId = u.Id;
                acc.LastStatus = "OK";
                ok++;
            }
            catch (Exception ex)
            {
                acc.LastStatus = "Invalid: " + ex.Message;
                bad++;
            }
            acc.LastCheckedUtc = DateTime.UtcNow;
            RefreshAccounts(acc.Id);
        }
        Storage.SaveAccounts(_accounts);
        SetStatus($"Refresh all done: {ok} valid, {bad} invalid.");
    }

    private void CleanExpired()
    {
        var expired = _accounts
            .Where(a => a.LastStatus != null && a.LastStatus.StartsWith("Invalid", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (expired.Count == 0)
        {
            SetStatus("No accounts with an invalid/expired cookie.");
            return;
        }
        if (MessageBox.Show(this, $"Remove {expired.Count} account(s) whose last cookie check failed?\n\n" +
                                  string.Join(", ", expired.Take(10).Select(a => a.Label)) +
                                  (expired.Count > 10 ? ", …" : ""),
                "Clean expired", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        foreach (var acc in expired) _accounts.Remove(acc);
        Storage.SaveAccounts(_accounts);
        RefreshAccounts();
        SetStatus($"{expired.Count} expired account(s) removed.");
    }

    private async Task ImportCookiesAsync()
    {
        using var ofd = new OpenFileDialog
        {
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*",
            Title = "Import cookies (one per line)",
        };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        string[] lines;
        try { lines = File.ReadAllLines(ofd.FileName); }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Import cookies", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        int added = 0, updated = 0, invalid = 0, skipped = 0, processed = 0;
        var proxy = _manager.EffectiveProxy(null);
        foreach (var rawLine in lines)
        {
            if (!TryExtractCookie(rawLine, out var cookie)) { skipped++; continue; }
            processed++;
            SetStatus($"Importing cookies… {processed} checked, {added} added, {updated} updated");

            AuthUser user;
            try { user = await RobloxAuth.GetUserInfoAsync(cookie, default, proxy); }
            catch { invalid++; continue; }

            var existing = _accounts.FirstOrDefault(a => a.UserId == user.Id && user.Id > 0)
                           ?? _accounts.FirstOrDefault(a => a.Username.Equals(user.Name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                _accounts.Add(new Account
                {
                    Username = user.Name,
                    DisplayName = user.DisplayName,
                    UserId = user.Id,
                    CookieProtected = Dpapi.Protect(cookie),
                    DefaultPlaceId = _settings.DefaultPlaceId,
                    LastStatus = "OK",
                    LastCheckedUtc = DateTime.UtcNow,
                });
                added++;
            }
            else
            {
                existing.CookieProtected = Dpapi.Protect(cookie);
                existing.Username = user.Name;
                existing.DisplayName = user.DisplayName;
                existing.UserId = user.Id;
                existing.LastStatus = "OK";
                existing.LastCheckedUtc = DateTime.UtcNow;
                updated++;
            }
        }

        Storage.SaveAccounts(_accounts);
        RefreshAccounts();
        SetStatus($"Import done: {added} added, {updated} updated, {invalid} invalid cookie(s), {skipped} line(s) skipped.");
    }

    /// <summary>Accepts "cookie", "username----cookie", tab/space separated lines, and "cookie=..." prefixes.</summary>
    private static bool TryExtractCookie(string rawLine, out string cookie)
    {
        cookie = "";
        var line = (rawLine ?? "").Trim().Trim('"');
        if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) return false;

        string candidate = line;
        var dash = line.IndexOf("----", StringComparison.Ordinal);
        if (dash >= 0)
        {
            candidate = line[(dash + 4)..];
        }
        else
        {
            var tokens = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 1) candidate = tokens[^1];
        }

        candidate = RobloxAuth.NormalizeCookie(candidate);
        if (candidate.Length < 20) return false;
        cookie = candidate;
        return true;
    }

    // ------------------------------------------------------------------ launching

    private void LaunchSelectedAccount()
    {
        var acc = SelectedAccount();
        if (acc == null)
        {
            MessageBox.Show(this, "Select an account in the table first (or use \"Launch manual client\" to open the app without an account).",
                "GLua Multi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _ = LaunchAccountFlowAsync(acc);
    }

    private async Task<bool> LaunchAccountFlowAsync(Account acc, bool askIfMissing = true)
    {
        var runningSlot = _manager.ActiveSlotForAccount(acc.Id);
        if (runningSlot.HasValue)
        {
            SetStatus($"{acc.Label} is already running in slot {runningSlot}.");
            return false;
        }

        var link = string.IsNullOrWhiteSpace(acc.PrivateServerLink) ? _settings.DefaultPrivateServerLink : acc.PrivateServerLink;
        PrivateServerTarget? server = null;
        long? placeId = null;

        try
        {
            if (!string.IsNullOrWhiteSpace(link))
            {
                SetStatus($"{acc.Label}: resolving private server link…");
                server = await RobloxAuth.ResolvePrivateServerAsync(link, acc.Cookie, default, _manager.EffectiveProxy(acc));
                placeId = server.PlaceId;
            }
            else
            {
                var placeStr = (string.IsNullOrWhiteSpace(acc.DefaultPlaceId) ? _settings.DefaultPlaceId : acc.DefaultPlaceId).Trim();
                if (placeStr.Length == 0)
                {
                    if (!askIfMissing)
                    {
                        SetStatus($"{acc.Label}: skipped (no place ID or private server link).");
                        return false;
                    }
                    var answer = PromptDialog.Ask(this, "Place ID",
                        $"Place ID to join for {acc.Label}.\nLeave empty to open the app home without auto-login.", "");
                    if (answer == null) return false;
                    placeStr = answer.Trim();
                }
                if (placeStr.Length > 0)
                {
                    if (!long.TryParse(placeStr, out var pid) || pid <= 0)
                    {
                        SetStatus("Place ID is not valid (must be a positive number).");
                        return false;
                    }
                    placeId = pid;
                }
            }
        }
        catch (Exception ex)
        {
            SetStatus($"{acc.Label}: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Launch failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        return await LaunchCoreAsync(acc, placeId, server);
    }

    private async Task<bool> LaunchCoreAsync(Account? acc, long? placeId, PrivateServerTarget? server,
        string? jobId = null, string? followUserId = null)
    {
        try
        {
            SetStatus(acc == null ? "Launching manual client…" : $"Preparing launch for {acc.Label}…");
            var inst = await _manager.LaunchAsync(acc, placeId, jobId, privateServer: server, followUserId: followUserId);
            if (acc != null)
            {
                acc.LastUsedUtc = DateTime.UtcNow;
                Storage.SaveAccounts(_accounts);
                RefreshAccounts(acc.Id);
            }
            if (inst != null)
            {
                var target = followUserId != null
                    ? $"friend {followUserId}"
                    : placeId.HasValue
                        ? (server != null ? $"private server of place {placeId}" : $"place {placeId}")
                        : "the app home";
                SetStatus($"{inst.Label} launched into {target} (slot {inst.Slot}).");
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            SetStatus("Launch failed: " + ex.Message);
            MessageBox.Show(this, ex.Message, "Launch failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    private async Task LaunchAllAccountsAsync()
    {
        if (_accounts.Count == 0) { SetStatus("No saved accounts."); return; }

        var eligible = _accounts.OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase)
            .Where(a => !_manager.ActiveSlotForAccount(a.Id).HasValue)
            .ToList();
        int already = _accounts.Count - eligible.Count;
        int launched = 0, skipped = 0;

        var waves = LaunchPlanner.BuildWaves(eligible, Math.Max(1, _settings.WaveSize));
        for (int w = 0; w < waves.Count; w++)
        {
            foreach (var acc in waves[w])
            {
                var hasServer = !string.IsNullOrWhiteSpace(acc.PrivateServerLink) || !string.IsNullOrWhiteSpace(_settings.DefaultPrivateServerLink);
                var hasPlace = !string.IsNullOrWhiteSpace(acc.DefaultPlaceId) || !string.IsNullOrWhiteSpace(_settings.DefaultPlaceId);
                if (!hasServer && !hasPlace)
                {
                    skipped++;
                    continue;
                }
                if (await LaunchAccountFlowAsync(acc, askIfMissing: false)) launched++;
            }
            if (w < waves.Count - 1 && _settings.WaveDelaySeconds > 0)
                await Task.Delay(_settings.WaveDelaySeconds * 1000);
        }

        var parts = new List<string> { $"{launched} launched" };
        if (already > 0) parts.Add($"{already} already running");
        if (skipped > 0) parts.Add($"{skipped} skipped (no place ID or private server link)");
        SetStatus(string.Join(", ", parts) + ".");
    }

    private void OpenPlayHub()
    {
        using var dlg = new PlayHubDialog(_accounts, _settings.FavoritePlaces,
            acc => _manager.EffectiveProxy(acc), _settings);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        _settings.FavoritePlaces = dlg.Favorites;
        _settings.WaveSize = dlg.WaveSize;
        _settings.WaveDelaySeconds = dlg.WaveDelaySeconds;
        Storage.SaveSettings(_settings);
        _ = LaunchFromPlayHubAsync(dlg);
    }

    private async Task LaunchFromPlayHubAsync(PlayHubDialog dlg)
    {
        var selected = dlg.SelectedAccounts
            .Where(a => !_manager.ActiveSlotForAccount(a.Id).HasValue)
            .ToList();
        int already = dlg.SelectedAccounts.Count - selected.Count;
        if (selected.Count == 0)
        {
            SetStatus("All selected accounts are already running.");
            return;
        }

        var requests = new List<(Account Acc, long? PlaceId, string? JobId, string? Link, string? Follow)>();
        int unassigned = 0;
        var lines = dlg.TargetText.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

        try
        {
            switch (dlg.Mode)
            {
                case PlayHubMode.JobId:
                {
                    var parsed = LaunchPlanner.ParseTargetInput(lines.FirstOrDefault() ?? "");
                    var job = !string.IsNullOrEmpty(parsed.JobId) ? parsed.JobId : dlg.JobId;
                    if (!parsed.PlaceId.HasValue)
                    {
                        SetStatus("Play Hub: Job ID mode needs a place ID or place URL as the target.");
                        return;
                    }
                    foreach (var acc in selected) requests.Add((acc, parsed.PlaceId, job, null, null));
                    break;
                }
                case PlayHubMode.JoinFriend:
                {
                    var parsed = LaunchPlanner.ParseTargetInput(lines.FirstOrDefault() ?? "");
                    var friend = dlg.FriendUserId.Length > 0 ? dlg.FriendUserId : parsed.FollowUserId;
                    if (!long.TryParse(friend, out var uid) || uid <= 0)
                    {
                        SetStatus("Play Hub: enter a valid numeric friend user ID.");
                        return;
                    }
                    long? place = parsed.PlaceId;
                    if (!place.HasValue)
                    {
                        try
                        {
                            var first = selected[0];
                            var map = await RobloxApi.GetPresencesAsync(new[] { uid }, first.Cookie,
                                _manager.EffectiveProxy(first));
                            if (map.TryGetValue(uid, out var presence) && presence.PlaceId.HasValue)
                                place = presence.PlaceId;
                        }
                        catch { /* fall back to a follow request without a place */ }
                    }
                    foreach (var acc in selected) requests.Add((acc, place, null, null, uid.ToString()));
                    break;
                }
                case PlayHubMode.PrivateServers:
                {
                    var map = LaunchPlanner.SplitPrivateLinks(
                        selected.Select(a => a.Id).ToList(), lines, dlg.SplitMode, dlg.MaxPerServer);
                    foreach (var acc in selected)
                    {
                        if (map.TryGetValue(acc.Id, out var link)) requests.Add((acc, null, null, link, null));
                        else unassigned++;
                    }
                    break;
                }
                default:
                {
                    var privateLinks = lines.Where(LaunchPlanner.LooksLikePrivateLink).ToList();
                    if (privateLinks.Count > 0)
                    {
                        var map = LaunchPlanner.SplitPrivateLinks(
                            selected.Select(a => a.Id).ToList(), privateLinks, dlg.SplitMode, dlg.MaxPerServer);
                        foreach (var acc in selected)
                        {
                            if (map.TryGetValue(acc.Id, out var link)) requests.Add((acc, null, null, link, null));
                            else unassigned++;
                        }
                    }
                    else
                    {
                        var parsed = LaunchPlanner.ParseTargetInput(lines.FirstOrDefault() ?? "");
                        if (!parsed.PlaceId.HasValue)
                        {
                            SetStatus("Play Hub: that target could not be parsed as a place ID, URL or share link.");
                            return;
                        }
                        foreach (var acc in selected)
                            requests.Add((acc, parsed.PlaceId, parsed.JobId, null, parsed.FollowUserId));
                    }
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            SetStatus("Play Hub failed: " + ex.Message);
            return;
        }

        if (requests.Count == 0)
        {
            SetStatus("Play Hub: no accounts were assigned to a target (check the split mode and number of links).");
            return;
        }

        int launched = 0, failed = 0;
        string lastError = "";
        var waves = LaunchPlanner.BuildWaves(requests, Math.Max(1, dlg.WaveSize));
        for (int w = 0; w < waves.Count; w++)
        {
            foreach (var req in waves[w])
            {
                try
                {
                    PrivateServerTarget? server = null;
                    long? place = req.PlaceId;
                    if (!string.IsNullOrEmpty(req.Link))
                    {
                        SetStatus($"Resolving private server for {req.Acc.Label}…");
                        server = await RobloxAuth.ResolvePrivateServerAsync(req.Link, req.Acc.Cookie, default,
                            _manager.EffectiveProxy(req.Acc));
                        place = server.PlaceId;
                    }
                    var inst = await _manager.LaunchAsync(req.Acc, place, req.JobId, privateServer: server,
                        followUserId: req.Follow);
                    if (inst != null)
                    {
                        launched++;
                        req.Acc.LastUsedUtc = DateTime.UtcNow;
                    }
                    else failed++;
                }
                catch (Exception ex)
                {
                    failed++;
                    lastError = ex.Message;
                }
            }
            if (w < waves.Count - 1 && dlg.WaveDelaySeconds > 0)
                await Task.Delay(dlg.WaveDelaySeconds * 1000);
        }

        Storage.SaveAccounts(_accounts);
        RefreshAccounts();
        RefreshInstances();
        var extra = new List<string>();
        if (already > 0) extra.Add($"{already} already running");
        if (unassigned > 0) extra.Add($"{unassigned} unassigned by the split");
        if (failed > 0 && lastError.Length > 0) extra.Add("last error: " + lastError);
        SetStatus($"Play Hub: {launched} launched, {failed} failed" +
                  (extra.Count > 0 ? " (" + string.Join(", ", extra) + ")" : "") + ".");
    }

    // ------------------------------------------------------------------ instances

    private void RefreshInstances()
    {
        if (_settings.PauseUiWhenMinimized && WindowState == FormWindowState.Minimized)
        {
            if (++_minimizedSkip < 4) return;
            _minimizedSkip = 0;
        }
        else
        {
            _minimizedSkip = 0;
        }

        var list = _manager.Snapshot();

        var sb = new StringBuilder();
        foreach (var i in list)
            sb.Append(i.Slot).Append('|').Append(i.Pid).Append('|').Append((int)i.State).Append('|')
              .Append(i.RejoinAttempts).Append('|').Append(i.StatusNote).Append('|').Append(i.WindowTitle).Append('|')
              .Append(i.LastErrorLabel).Append('|').Append(i.RejoinBlocked).Append('|').Append(i.Ghosted).Append('|')
              .Append((int)(DateTime.UtcNow - i.StartedUtc).TotalSeconds).Append('\n');
        var sig = sb.ToString();

        if (sig != _instSig)
        {
            _instSig = sig;
            RebuildInstancesList(list);
        }

        var notice = _manager.LastNotice;
        if (!string.IsNullOrEmpty(notice) && !string.Equals(notice, _lastNotice, StringComparison.Ordinal))
        {
            _lastNotice = notice;
            SetStatus(notice);
        }

        RefreshLockLabel();
        _lblCount.Text = $"Instances: {list.Count(i => i.State != InstanceState.Exited)} / {_settings.MaxSlots}";
    }

    private void RefreshLockLabel()
    {
        var state = SingletonLock.TryLock();
        _lblLock.Text = state switch
        {
            LockResult.AlreadyLocked => "Singleton event: locked",
            LockResult.Acquired => "Singleton event: locked now",
            LockResult.NotFound => "Singleton event: free",
            _ => "Singleton event: error",
        };
    }

    private void RebuildInstancesList(List<LiveInstance> list)
    {
        int? selectedSlot = _lvInstances.SelectedItems.Count > 0 ? (int)_lvInstances.SelectedItems[0].Tag! : null;
        var p = Theme.Current;

        _lvInstances.BeginUpdate();
        _lvInstances.Items.Clear();
        foreach (var i in list.OrderBy(i => i.Slot))
        {
            var it = new ListViewItem(i.Slot.ToString()) { Tag = i.Slot };
            it.SubItems.Add(i.Label);
            it.SubItems.Add(i.PlaceId.HasValue ? i.PlaceId.Value.ToString() : "-");
            it.SubItems.Add(i.Pid.ToString());
            it.SubItems.Add(StateText(i.State));
            it.SubItems.Add(i.State == InstanceState.Exited ? "-" : FormatUptime(DateTime.UtcNow - i.StartedUtc));
            it.SubItems.Add(i.RejoinAttempts > 0 ? i.RejoinAttempts.ToString() : "-");
            it.SubItems.Add(i.WindowTitle);
            it.SubItems.Add(i.StatusNote);
            it.ForeColor = StateColor(i.State, p);
            _lvInstances.Items.Add(it);
            if (selectedSlot.HasValue && i.Slot == selectedSlot.Value) it.Selected = true;
        }
        _lvInstances.EndUpdate();
    }

    private static string StateText(InstanceState s) => s switch
    {
        InstanceState.Starting => "Starting…",
        InstanceState.InApp => "In app",
        InstanceState.Joining => "Joining…",
        InstanceState.InGame => "In game",
        InstanceState.Disconnected => "Disconnected",
        InstanceState.Rejoining => "Rejoining…",
        InstanceState.Exited => "Exited",
        _ => s.ToString(),
    };

    private static Color StateColor(InstanceState s, Palette p) => s switch
    {
        InstanceState.InGame => p.Ok,
        InstanceState.InApp => p.Idle,
        InstanceState.Joining => p.Warn,
        InstanceState.Disconnected => p.Error,
        InstanceState.Rejoining => p.Warn,
        InstanceState.Exited => p.Exited,
        _ => p.Text,
    };

    private static string FormatUptime(TimeSpan t)
    {
        if (t.TotalSeconds < 0) t = TimeSpan.Zero;
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{t.Minutes:00}:{t.Seconds:00}";
    }

    private int? SelectedSlot()
    {
        if (_lvInstances.SelectedItems.Count == 0) return null;
        return (int)_lvInstances.SelectedItems[0].Tag!;
    }

    private IntPtr HwndForSlot(int slot) =>
        _manager.Snapshot().FirstOrDefault(i => i.Slot == slot && i.State != InstanceState.Exited)?.Hwnd ?? IntPtr.Zero;

    private void FocusSelectedInstance()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        SetStatus(_manager.Focus(slot.Value) ? $"Focused slot {slot}." : $"Could not focus slot {slot}.");
    }

    private void KillSelectedInstance()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        _manager.Kill(slot.Value);
        SetStatus($"Kill requested for slot {slot}.");
    }

    private void KillAllConfirmed()
    {
        if (_settings.ConfirmKillAll && _manager.ActiveCount > 0)
        {
            var answer = MessageBox.Show(this, $"Kill all {_manager.ActiveCount} running instance(s)?", "GLua Multi",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
        }
        _manager.KillAll();
        SetStatus(InstanceManager.LastKillError.Length > 0
            ? "Kill errors: " + InstanceManager.LastKillError
            : "Kill requested — " + InstanceManager.LastKillDetail);
    }

    private void RejoinSelectedInstance()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        SetStatus(_manager.Rejoin(slot.Value)
            ? $"Rejoin requested for slot {slot}."
            : "This instance cannot rejoin (needs an account plus a place or private server, and must not already be rejoining).");
    }

    private void ToggleBorderlessSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var hwnd = HwndForSlot(slot.Value);
        if (hwnd == IntPtr.Zero) { SetStatus("This instance has no window yet."); return; }
        bool on = WindowTools.ToggleBorderless(hwnd);
        SetStatus($"Slot {slot}: borderless {(on ? "ON" : "OFF")}.");
    }

    private void ToggleGhostSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var hwnd = HwndForSlot(slot.Value);
        if (hwnd == IntPtr.Zero) { SetStatus("This instance has no window yet."); return; }
        bool ghost = WindowTools.SetGhost(hwnd, !WindowTools.IsGhosted(hwnd));
        SetStatus($"Slot {slot}: screen {(ghost ? "off (hidden)" : "restored")}.");
    }

    private void ToggleCompactSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var hwnd = HwndForSlot(slot.Value);
        if (hwnd == IntPtr.Zero) { SetStatus("This instance has no window yet."); return; }
        bool compact = WindowTools.ToggleCompact(hwnd, Screen.FromHandle(hwnd).WorkingArea);
        SetStatus($"Slot {slot}: quick zoom {(compact ? "ON (compact corner)" : "OFF")}.");
    }

    private void ToggleTurboSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var hwnd = HwndForSlot(slot.Value);
        if (hwnd == IntPtr.Zero) { SetStatus("This instance has no window yet."); return; }
        bool on = WindowTools.ToggleTurboCompact(hwnd, Screen.FromHandle(hwnd).WorkingArea);
        SetStatus($"Slot {slot}: turbo compact {(on ? "ON (320×180)" : "OFF")}.");
    }

    private void ToggleMicroStampSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var hwnd = HwndForSlot(slot.Value);
        if (hwnd == IntPtr.Zero) { SetStatus("This instance has no window yet."); return; }
        bool on = WindowTools.ToggleMicroStamp(hwnd, Screen.FromHandle(hwnd).WorkingArea);
        SetStatus($"Slot {slot}: Micro Stamp {(on ? "ON (240×150)" : "OFF")}.");
    }

    private void MoveToNextMonitorSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var hwnd = HwndForSlot(slot.Value);
        if (hwnd == IntPtr.Zero) { SetStatus("This instance has no window yet."); return; }

        var screens = Screen.AllScreens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ToList();
        if (screens.Count < 2) { SetStatus("Only one monitor detected."); return; }
        var current = Screen.FromHandle(hwnd);
        int index = screens.IndexOf(current);
        var next = screens[(index + 1) % screens.Count];

        if (!Native.GetWindowRect(hwnd, out var rect)) { SetStatus("Could not read the window rectangle."); return; }
        int w = Math.Min(rect.Width, next.WorkingArea.Width);
        int h = Math.Min(rect.Height, next.WorkingArea.Height);
        int x = next.WorkingArea.Left + Math.Max(0, (next.WorkingArea.Width - w) / 2);
        int y = next.WorkingArea.Top + Math.Max(0, (next.WorkingArea.Height - h) / 2);
        Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h,
            Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOSENDCHANGING);
        SetStatus($"Slot {slot} moved to monitor {next.DeviceName}.");
    }

    private void ToggleTaskbar()
    {
        bool hide = !WindowTools.TaskbarHidden;
        bool ok = WindowTools.SetTaskbarHidden(hide);
        SetStatus(ok
            ? $"Windows taskbar {(hide ? "hidden" : "restored")}."
            : "Could not change the Windows taskbar visibility.");
    }

    private void TrimSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        SetStatus(_manager.TrimSlot(slot.Value)
            ? $"Slot {slot}: working set trimmed."
            : $"Slot {slot}: could not trim (no running process?).");
    }

    private void OpenLogFolderForSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var log = _manager.LogFileForSlot(slot.Value) ?? RobloxLogs.LogsDir;
        try
        {
            if (File.Exists(log)) Process.Start("explorer.exe", $"/select,\"{log}\"");
            else Process.Start("explorer.exe", $"\"{RobloxLogs.LogsDir}\"");
        }
        catch (Exception ex)
        {
            SetStatus("Could not open the log folder: " + ex.Message);
        }
    }

    private void CopyLogPathForSelected()
    {
        var slot = SelectedSlot();
        if (slot == null) { SetStatus("Select an instance row first."); return; }
        var log = _manager.LogFileForSlot(slot.Value);
        if (string.IsNullOrEmpty(log)) { SetStatus("No log file mapped for this instance yet."); return; }
        try
        {
            Clipboard.SetText(log);
            SetStatus("Log path copied to clipboard.");
        }
        catch
        {
            SetStatus("Could not access the clipboard.");
        }
    }

    private void SetStatus(string text) => _lblStatus.Text = text;
}
