using System.Diagnostics;
using System.Drawing.Drawing2D;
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
    private readonly Label _lblClientPath = new();
    private readonly CardBox _clientChip = new() { CornerRadius = 4, SurfaceRole = Roles.Surface, Padding = new Padding(6, 2, 4, 2) };
    private readonly Button _btnBrowse = new();
    private readonly IconGlyphButton _btnTheme = new();
    private readonly GlyphButton _btnSettings = Ui.GlyphButton(IconGlyph.Settings, "Settings", ghost: true, height: 32);

    // action bar
    private readonly GlyphButton _btnPlayHub = Ui.GlyphButton(IconGlyph.Play, "Play Hub", primary: true, height: 32);
    private readonly GlyphButton _btnBoost = Ui.GlyphButton(IconGlyph.Zap, "Boost", height: 32);
    private readonly GlyphButton _btnTools = Ui.GlyphButton(IconGlyph.Wrench, "Tools", height: 32);
    private readonly Button _btnLaunchAccount = Ui.Button("Launch selected", height: 32);
    private readonly Button _btnLaunchAll = Ui.Button("Launch all", height: 32);
    private readonly GlyphButton _btnGuide = Ui.GlyphButton(IconGlyph.BookOpen, "Guide & safety", ghost: true, height: 32);

    // accounts
    private readonly ListView _lvAccounts = new();
    private readonly Label _lblAccountsHead = new();
    private readonly Badge _badgeAccounts = new() { Kind = BadgeKind.Neutral };
    private readonly GlyphButton _btnAddAccount = Ui.GlyphButton(IconGlyph.Plus, "Add account", primary: true, small: true);
    private readonly Button _btnEditAccount = Ui.Button("Edit", ghost: true, height: 28);
    private readonly Button _btnRemoveAccount = Ui.Button("Remove", ghost: true, height: 28);
    private readonly Button _btnCheckAccount = Ui.Button("Check cookie", height: 28);
    private readonly Button _btnRefreshAll = Ui.Button("Refresh all", ghost: true, height: 28);
    private readonly Button _btnCleanExpired = Ui.Button("Clean expired", ghost: true, height: 28);
    private readonly Button _btnImportCookies = Ui.Button("Import cookies...", height: 28);
    private readonly Label _lblAccountsNote = new();

    // instances
    private readonly ListView _lvInstances = new();
    private readonly Label _lblInstancesHead = new();
    private readonly Badge _badgeInstances = new() { Kind = BadgeKind.Neutral };
    private readonly GlyphButton _btnArrange = Ui.GlyphButton(IconGlyph.ChevronDown, "Arrange", small: true);
    private readonly Button _btnMultiView = Ui.Button("Multi-View", height: 28);
    private readonly Button _btnKillAll = Ui.Button("Kill all", danger: true, height: 28);
    private readonly Button _btnFocus = Ui.Button("Focus", primary: true, height: 28);
    private readonly Button _btnRejoin = Ui.Button("Rejoin now", height: 28);
    private readonly Button _btnTrim = Ui.Button("Trim RAM", ghost: true, height: 28);
    private readonly Button _btnScreensOff = Ui.Button("Turn off screens", ghost: true, height: 28);
    private readonly Button _btnScreensOn = Ui.Button("Restore screens", ghost: true, height: 28);
    private readonly Button _btnKill = Ui.Button("Kill", danger: true, height: 28);
    private readonly CheckBox _chkAutoRejoin = new();
    private readonly CheckBox _chkRename = new();

    // status bar
    private readonly Label _lblStatus = new();
    private readonly Label _lblLock = new();
    private readonly Label _lblCount = new();
    private readonly Label _lblBoost = new();
    private readonly Label _lblVersion = new();

    // body / onboarding
    private readonly Panel _bodyHost = new() { Dock = DockStyle.Fill, Tag = Roles.Window };
    private readonly Panel _mainHost = new() { Dock = DockStyle.Fill, Tag = Roles.Window, Padding = new Padding(18, 4, 18, 10) };
    private Control _onboardHost = null!;
    private StackPanel _onboardContent = null!;
    private readonly Label _lblClientTag = new();
    private readonly GlyphBox _lblClientIcon = new(IconGlyph.Folder, 9.5f);
    private readonly ToolTip _tipTheme = new();
    private readonly ImageList _acctRowImages = new() { ImageSize = new Size(1, 44) };
    private readonly ImageList _instRowImages = new() { ImageSize = new Size(1, 36) };
    private readonly WrapLabel _obTitle = new();
    private readonly WrapLabel _obDesc = new();
    private readonly WrapLabel _obSafety = new();
    private readonly WrapLabel _obT1 = new();
    private readonly WrapLabel _obD1 = new();
    private readonly WrapLabel _obT2 = new();
    private readonly WrapLabel _obD2 = new();
    private readonly WrapLabel _obT3 = new();
    private readonly WrapLabel _obD3 = new();
    private readonly Badge _obClientBadge = new() { Kind = BadgeKind.Neutral };
    private readonly Badge _obAccountBadge = new() { Kind = BadgeKind.Neutral };
    private readonly Badge _obLaunchBadge = new() { Kind = BadgeKind.Neutral };
    private readonly Button _obChoose = Ui.Button("Choose folder...", height: 30);
    private readonly Button _obAdd = Ui.Button("Add account", primary: true, height: 30);
    private readonly Button _obLaunch = Ui.Button("Launch", height: 30);
    private readonly Button _obHelp = Ui.Button("How to get my cookie", height: 32);
    private readonly Button _obGuide = Ui.Button("Open Guide & safety", ghost: true, height: 32);
    private readonly Button _obSkip = Ui.Button("Skip for now", ghost: true, height: 32);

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
            UpdateOnboarding();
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
        Text = "GLua Multi";
        Branding.Apply(this);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1100, 680);
        Size = new Size(1360, 860);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        KeyPreview = true;

        _acctRowImages.Images.Add(new Bitmap(1, 44));
        _instRowImages.Images.Add(new Bitmap(1, 36));

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Tag = Roles.Window,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildActionBar(), 0, 1);
        BuildBody();
        root.Controls.Add(_bodyHost, 0, 2);
        root.Controls.Add(BuildStatusBar(), 0, 3);
        Controls.Add(root);

        Shown += (_, _) =>
        {
            if (_settings.StartMinimized) WindowState = FormWindowState.Minimized;
        };
    }

    private void BuildBody()
    {
        var cards = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 44f));
        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 56f));

        var accountsCard = BuildAccountsCard();
        accountsCard.Margin = new Padding(0, 0, 0, 10);
        var instancesCard = BuildInstancesCard();
        instancesCard.Margin = Padding.Empty;
        cards.Controls.Add(accountsCard, 0, 0);
        cards.Controls.Add(instancesCard, 0, 1);
        _mainHost.Controls.Add(cards);

        _onboardHost = BuildOnboarding();
        _onboardHost.Visible = false;
        _bodyHost.Controls.Add(_mainHost);
        _bodyHost.Controls.Add(_onboardHost);
    }

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Fill, Tag = Roles.Header, Padding = new Padding(18, 8, 18, 8) };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // brand mark
        var brand = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var logo = Branding.CreateLogo(38);
        var pic = new PictureBox
        {
            Image = logo,
            Size = new Size(38, 38),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Tag = Roles.Transparent,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 10, 0),
        };
        pic.Disposed += (_, _) => logo?.Dispose();

        _lblTitle.Text = Branding.AppName;
        _lblTitle.AutoSize = true;
        _lblTitle.Font = Theme.UI(14f, bold: true);
        _lblTitle.Tag = Roles.OnHeader;
        _lblTitle.Margin = new Padding(0, 0, 0, 1);
        _lblTitle.TextAlign = ContentAlignment.MiddleLeft;

        _lblSubtitle.AutoSize = true;
        _lblSubtitle.Font = Theme.UI(8.5f);
        _lblSubtitle.Tag = Roles.OnHeaderMuted;
        _lblSubtitle.Margin = Padding.Empty;
        _lblSubtitle.TextAlign = ContentAlignment.MiddleLeft;

        var brandText = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Anchor = AnchorStyles.Left,
        };
        brandText.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        brandText.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brandText.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brandText.Controls.Add(_lblTitle, 0, 0);
        brandText.Controls.Add(_lblSubtitle, 0, 1);

        brand.Controls.Add(pic, 0, 0);
        brand.Controls.Add(brandText, 1, 0);

        // header actions: folder chip, theme toggle, settings
        var actions = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 1,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Anchor = AnchorStyles.Right,
        };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actions.RowStyles.Add(new RowStyle(SizeType.Absolute, 36f));

        _clientChip.Dock = DockStyle.None;
        _clientChip.Size = new Size(430, 34);
        _clientChip.CornerRadius = 4;
        _clientChip.SurfaceRole = Roles.Surface;
        _clientChip.Padding = new Padding(9, 2, 4, 2);
        _clientChip.Anchor = AnchorStyles.Left;
        _clientChip.Margin = Padding.Empty;
        _clientChip.Cursor = Cursors.Hand;

        var chip = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        chip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        chip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        chip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        chip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        chip.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _lblClientIcon.Tag = Roles.Secondary;
        _lblClientIcon.Anchor = AnchorStyles.Left;
        _lblClientIcon.Margin = new Padding(0, 0, 6, 0);

        _lblClientTag.AutoSize = true;
        _lblClientTag.Font = Theme.UI(8f, semibold: true);
        _lblClientTag.Tag = Roles.Secondary;
        _lblClientTag.Anchor = AnchorStyles.Left;
        _lblClientTag.Margin = new Padding(0, 0, 8, 0);

        _lblClientPath.AutoSize = false;
        _lblClientPath.Dock = DockStyle.Fill;
        _lblClientPath.AutoEllipsis = true;
        _lblClientPath.Font = Theme.Mono(8f);
        _lblClientPath.Tag = Roles.Secondary;
        _lblClientPath.TextAlign = ContentAlignment.MiddleLeft;
        _lblClientPath.Margin = new Padding(0, 0, 6, 0);

        _btnBrowse.Text = "Change";
        _btnBrowse.AutoSize = true;
        _btnBrowse.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _btnBrowse.MinimumSize = new Size(0, 24);
        _btnBrowse.Padding = new Padding(8, 0, 8, 0);
        _btnBrowse.FlatStyle = FlatStyle.Flat;
        _btnBrowse.UseVisualStyleBackColor = false;
        _btnBrowse.Cursor = Cursors.Hand;
        _btnBrowse.Margin = Padding.Empty;
        _btnBrowse.Anchor = AnchorStyles.Right;
        _btnBrowse.Tag = Roles.GhostButton;
        _btnBrowse.Click += (_, _) => BrowseClientFolder();

        chip.Controls.Add(_lblClientIcon, 0, 0);
        chip.Controls.Add(_lblClientTag, 1, 0);
        chip.Controls.Add(_lblClientPath, 2, 0);
        chip.Controls.Add(_btnBrowse, 3, 0);
        _clientChip.Controls.Add(chip);

        foreach (var clickable in new Control[] { _clientChip, chip, _lblClientIcon, _lblClientTag, _lblClientPath })
        {
            clickable.Cursor = Cursors.Hand;
            clickable.Click += (_, _) => BrowseClientFolder();
        }

        _btnTheme.Text = IconGlyph.Moon;
        _btnTheme.AutoSize = false;
        _btnTheme.Size = new Size(32, 32);
        _btnTheme.MinimumSize = new Size(32, 32);
        _btnTheme.FlatStyle = FlatStyle.Flat;
        _btnTheme.Font = Theme.IconFont(10.5f);
        _btnTheme.Tag = Roles.IconButton;
        _btnTheme.Cursor = Cursors.Hand;
        _btnTheme.UseVisualStyleBackColor = false;
        _btnTheme.Margin = new Padding(10, 0, 0, 0);
        _btnTheme.Anchor = AnchorStyles.Left;
        _btnTheme.Click += (_, _) => ToggleTheme();

        _btnSettings.Margin = new Padding(6, 0, 0, 0);
        _btnSettings.Anchor = AnchorStyles.Left;
        _btnSettings.Click += (_, _) => OpenSettings();

        actions.Controls.Add(_clientChip, 0, 0);
        actions.Controls.Add(_btnTheme, 1, 0);
        actions.Controls.Add(_btnSettings, 2, 0);

        grid.Controls.Add(brand, 0, 0);
        grid.Controls.Add(actions, 1, 0);
        header.Controls.Add(grid);
        return header;
    }

    private Control BuildActionBar()
    {
        var bar = new Panel { Dock = DockStyle.Fill, Tag = Roles.Window, Padding = new Padding(18, 2, 18, 8) };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var left = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Anchor = AnchorStyles.Left,
        };

        _btnPlayHub.Margin = Padding.Empty;
        _btnPlayHub.Click += (_, _) => OpenPlayHub();
        _btnBoost.Margin = new Padding(6, 0, 0, 0);
        _btnBoost.Click += (_, _) => ShowBoostMenu();
        _btnTools.Margin = new Padding(6, 0, 0, 0);
        _btnTools.Click += (_, _) => ShowToolsMenu();

        var sep = new Panel { Size = new Size(1, 20), Tag = Roles.Line, Margin = new Padding(12, 6, 8, 0) };

        _btnLaunchAccount.Margin = new Padding(0, 0, 0, 0);
        _btnLaunchAccount.Click += (_, _) => LaunchSelectedAccount();
        _btnLaunchAll.Margin = new Padding(6, 0, 0, 0);
        _btnLaunchAll.Click += (_, _) => _ = LaunchAllAccountsAsync();

        _btnGuide.Anchor = AnchorStyles.Right;
        _btnGuide.Click += (_, _) =>
        {
            using var guide = new GuideDialog();
            guide.ShowDialog(this);
        };

        left.Controls.Add(_btnPlayHub);
        left.Controls.Add(_btnBoost);
        left.Controls.Add(_btnTools);
        left.Controls.Add(sep);
        left.Controls.Add(_btnLaunchAccount);
        left.Controls.Add(_btnLaunchAll);

        grid.Controls.Add(left, 0, 0);
        grid.Controls.Add(_btnGuide, 2, 0);
        bar.Controls.Add(grid);
        return bar;
    }

    private static Control BuildCardHeader(Label title, Badge badge, params Control[] tools)
    {
        title.AutoSize = true;
        title.UseMnemonic = false;
        title.Font = Theme.UI(11f, semibold: true);
        title.Tag = Roles.Title;
        title.Anchor = AnchorStyles.Left;
        title.Margin = Padding.Empty;

        badge.Anchor = AnchorStyles.Left;
        badge.Margin = new Padding(8, 0, 0, 0);

        var host = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            ColumnCount = 4,
            RowCount = 1,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        host.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        host.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        host.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        host.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        host.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var bar = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        bool first = true;
        foreach (var tool in tools)
        {
            tool.Margin = new Padding(first ? 0 : 6, 0, 0, 0);
            first = false;
            bar.Controls.Add(tool);
        }

        host.Controls.Add(title, 0, 0);
        host.Controls.Add(badge, 1, 0);
        host.Controls.Add(bar, 3, 0);
        return host;
    }

    private CardBox BuildAccountsCard()
    {
        var card = new CardBox
        {
            Dock = DockStyle.Fill,
            SurfaceRole = Roles.Surface,
            CornerRadius = 5,
            Padding = new Padding(12, 10, 12, 10),
        };

        _lvAccounts.Dock = DockStyle.Fill;
        _lvAccounts.View = View.Details;
        _lvAccounts.FullRowSelect = true;
        _lvAccounts.HideSelection = false;
        _lvAccounts.GridLines = false;
        _lvAccounts.MultiSelect = false;
        _lvAccounts.OwnerDraw = true;
        _lvAccounts.SmallImageList = _acctRowImages;
        _lvAccounts.ShowItemToolTips = true;
        _lvAccounts.Columns.Add("Account", 240);
        _lvAccounts.Columns.Add("Squad", 95);
        _lvAccounts.Columns.Add("Tag", 95);
        _lvAccounts.Columns.Add("Default place", 130);
        _lvAccounts.Columns.Add("Cookie", 120);
        _lvAccounts.Columns.Add("Last checked", 145);
        _lvAccounts.Columns.Add("Last used", 140);
        _lvAccounts.DrawColumnHeader += DrawListHeader;
        _lvAccounts.DrawItem += DrawListRow;
        _lvAccounts.DrawSubItem += DrawAccountSubItem;
        _lvAccounts.Resize += (_, _) => FitLastColumn(_lvAccounts, 6, 120);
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

        _btnAddAccount.Click += (_, _) => AddAccount();
        _btnImportCookies.Click += async (_, _) => await ImportCookiesAsync();
        _btnCheckAccount.Click += async (_, _) => await RecheckSelectedAccountAsync();
        _btnEditAccount.Click += (_, _) => EditSelectedAccount();
        _btnRemoveAccount.Click += (_, _) => RemoveSelectedAccount();
        _btnRefreshAll.Click += async (_, _) => await RefreshAllAsync();
        _btnCleanExpired.Click += (_, _) => CleanExpired();

        _lblAccountsNote.AutoSize = false;
        _lblAccountsNote.UseMnemonic = false;
        _lblAccountsNote.Font = Theme.UI(8.5f);
        _lblAccountsNote.Tag = Roles.Muted;
        _lblAccountsNote.Padding = new Padding(0, 6, 0, 0);

        var footer = Ui.Row(8);
        footer.Dock = DockStyle.Bottom;
        footer.Add(_lblAccountsNote, 1f);
        footer.AddAuto(_btnRefreshAll);
        footer.AddAuto(_btnCleanExpired);

        card.Controls.Add(_lvAccounts);
        card.Controls.Add(BuildCardHeader(_lblAccountsHead, _badgeAccounts,
            _btnAddAccount, _btnImportCookies, _btnCheckAccount, _btnEditAccount, _btnRemoveAccount));
        card.Controls.Add(footer);
        return card;
    }

    private CardBox BuildInstancesCard()
    {
        var card = new CardBox
        {
            Dock = DockStyle.Fill,
            SurfaceRole = Roles.Surface,
            CornerRadius = 5,
            Padding = new Padding(12, 10, 12, 10),
        };

        _lvInstances.Dock = DockStyle.Fill;
        _lvInstances.View = View.Details;
        _lvInstances.FullRowSelect = true;
        _lvInstances.HideSelection = false;
        _lvInstances.GridLines = false;
        _lvInstances.MultiSelect = false;
        _lvInstances.OwnerDraw = true;
        _lvInstances.SmallImageList = _instRowImages;
        _lvInstances.ShowItemToolTips = true;
        _lvInstances.Columns.Add("Slot", 60);
        _lvInstances.Columns.Add("Account", 190);
        _lvInstances.Columns.Add("Place", 130);
        _lvInstances.Columns.Add("PID", 90);
        _lvInstances.Columns.Add("Status", 130);
        _lvInstances.Columns.Add("Uptime", 100);
        _lvInstances.Columns.Add("Rejoins", 90);
        _lvInstances.Columns.Add("Window", 140);
        _lvInstances.DrawColumnHeader += DrawListHeader;
        _lvInstances.DrawItem += DrawListRow;
        _lvInstances.DrawSubItem += DrawInstanceSubItem;
        _lvInstances.Resize += (_, _) => FitLastColumn(_lvInstances, 7, 120);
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

        _btnArrange.Click += (_, _) => ShowArrangeMenu();
        _btnMultiView.Click += (_, _) => OpenMultiView();
        _btnKillAll.Click += (_, _) => KillAllConfirmed();

        var arrangeMenu = new ContextMenuStrip();
        _btnArrange.ContextMenuStrip = arrangeMenu;
        arrangeMenu.Items.Add("Auto: fit screen", null, (_, _) => SetLayoutPreset("Auto", 0, 0));
        arrangeMenu.Items.Add(new ToolStripSeparator());
        arrangeMenu.Items.Add("Grid: 2 columns", null, (_, _) => SetLayoutPreset("Grid", 2, 0));
        arrangeMenu.Items.Add("Grid: 3 columns", null, (_, _) => SetLayoutPreset("Grid", 3, 0));
        arrangeMenu.Items.Add("Grid: 2 × 2", null, (_, _) => SetLayoutPreset("Grid", 2, 2));
        arrangeMenu.Items.Add("Grid: 3 × 3", null, (_, _) => SetLayoutPreset("Grid", 3, 3));
        arrangeMenu.Items.Add("Cascade", null, (_, _) => SetLayoutPreset("Cascade", 0, 0));
        arrangeMenu.Items.Add(new ToolStripSeparator());
        arrangeMenu.Items.Add("Save current positions", null, (_, _) => SaveCurrentPositions());
        arrangeMenu.Items.Add("Apply saved layout", null, (_, _) => ApplySavedPositions());

        _chkAutoRejoin.AutoSize = true;
        _chkAutoRejoin.UseMnemonic = false;
        _chkAutoRejoin.Font = Theme.UI(8.5f);
        _chkAutoRejoin.Padding = new Padding(0, 5, 0, 0);
        _chkRename.AutoSize = true;
        _chkRename.UseMnemonic = false;
        _chkRename.Font = Theme.UI(8.5f);
        _chkRename.Padding = new Padding(0, 5, 0, 0);

        _btnFocus.Click += (_, _) => FocusSelectedInstance();
        _btnRejoin.Click += (_, _) => RejoinSelectedInstance();
        _btnTrim.Click += (_, _) => TrimSelected();
        _btnScreensOff.Click += (_, _) => TurnOffAllScreens(true);
        _btnScreensOn.Click += (_, _) => TurnOffAllScreens(false);
        _btnKill.Click += (_, _) => KillSelectedInstance();

        var footer = Ui.Row(8);
        footer.Dock = DockStyle.Bottom;
        footer.AddAuto(_btnFocus);
        footer.AddAuto(_btnRejoin);
        footer.AddAuto(_btnTrim);
        footer.AddAuto(_btnScreensOff);
        footer.AddAuto(_btnScreensOn);
        footer.AddAuto(_chkAutoRejoin);
        footer.AddAuto(_chkRename);
        footer.Add(new Panel { Tag = Roles.Transparent, BackColor = Color.Transparent, Height = 1 }, 1f);
        footer.AddAuto(_btnKill);

        card.Controls.Add(_lvInstances);
        card.Controls.Add(BuildCardHeader(_lblInstancesHead, _badgeInstances,
            _btnArrange, _btnMultiView, _btnKillAll));
        card.Controls.Add(footer);
        return card;
    }

    private Control BuildStatusBar()
    {
        var bar = new Panel { Dock = DockStyle.Fill, Tag = Roles.StatusBar };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = new Padding(18, 0, 18, 0),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _lblStatus.Dock = DockStyle.Fill;
        _lblStatus.AutoSize = false;
        _lblStatus.UseMnemonic = false;
        _lblStatus.AutoEllipsis = true;
        _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        _lblStatus.Font = Theme.Mono(8.25f, semibold: true);
        _lblStatus.Tag = Roles.OnHeader;
        _lblStatus.Margin = Padding.Empty;

        ConfigureStatusLabel(_lblCount, 12);
        ConfigureStatusLabel(_lblBoost, 16);
        ConfigureStatusLabel(_lblLock, 16);
        ConfigureStatusLabel(_lblVersion, 16);

        grid.Controls.Add(_lblStatus, 0, 0);
        grid.Controls.Add(_lblCount, 1, 0);
        grid.Controls.Add(_lblBoost, 2, 0);
        grid.Controls.Add(_lblLock, 3, 0);
        grid.Controls.Add(_lblVersion, 4, 0);
        bar.Controls.Add(grid);
        return bar;
    }

    private static void ConfigureStatusLabel(Label label, int leftMargin)
    {
        label.AutoSize = true;
        label.UseMnemonic = false;
        label.Font = Theme.Mono(8f);
        label.Tag = Roles.OnHeaderMuted;
        label.Anchor = AnchorStyles.Right;
        label.Margin = new Padding(leftMargin, 0, 0, 0);
    }

    // ------------------------------------------------------------------ onboarding

    private Control BuildOnboarding()
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Tag = Roles.Window,
            BackColor = Theme.Current.Window,
        };

        _onboardContent = Ui.Stack(18);
        _onboardContent.Dock = DockStyle.Top;
        _onboardContent.Width = 960;
        _onboardContent.Padding = Padding.Empty;

        // hero
        var hero = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 3,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        hero.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        hero.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        hero.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var logo = Branding.CreateLogo(58);
        var pic = new PictureBox
        {
            Image = logo,
            Size = new Size(58, 58),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Tag = Roles.Transparent,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 0, 8),
        };
        pic.Disposed += (_, _) => logo?.Dispose();

        _obTitle.AutoSize = true;
        _obTitle.MaximumSize = new Size(760, 0);
        _obTitle.TextAlign = ContentAlignment.MiddleCenter;
        _obTitle.Font = Theme.UI(17f, bold: true);
        _obTitle.Tag = Roles.Title;
        _obTitle.Anchor = AnchorStyles.None;
        _obTitle.Margin = new Padding(0, 0, 0, 6);

        _obDesc.AutoSize = true;
        _obDesc.MaximumSize = new Size(700, 0);
        _obDesc.TextAlign = ContentAlignment.MiddleCenter;
        _obDesc.Font = Theme.UI(9.5f);
        _obDesc.Tag = Roles.Secondary;
        _obDesc.Anchor = AnchorStyles.None;
        _obDesc.Margin = Padding.Empty;

        hero.Controls.Add(pic, 0, 0);
        hero.Controls.Add(_obTitle, 0, 1);
        hero.Controls.Add(_obDesc, 0, 2);
        _onboardContent.Controls.Add(hero);

        // step cards
        _obT1.Tag = Roles.Title;
        _obT1.Font = Theme.UI(10f, semibold: true);
        _obT2.Tag = Roles.Title;
        _obT2.Font = Theme.UI(10f, semibold: true);
        _obT3.Tag = Roles.Title;
        _obT3.Font = Theme.UI(10f, semibold: true);
        foreach (var d in new[] { _obD1, _obD2, _obD3 })
        {
            d.Tag = Roles.Secondary;
            d.Font = Theme.UI(8.75f);
        }

        _obChoose.Click += (_, _) => BrowseClientFolder();
        _obAdd.Click += (_, _) => AddAccount();
        _obLaunch.Click += (_, _) =>
        {
            var first = _accounts.OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            if (first != null) _ = LaunchAccountFlowAsync(first);
        };
        _obHelp.Click += (_, _) => AddAccount();
        _obGuide.Click += (_, _) =>
        {
            using var guide = new GuideDialog();
            guide.ShowDialog(this);
        };
        _obSkip.Click += (_, _) =>
        {
            MarkOnboardingDone();
            UpdateOnboarding();
            SetStatus("Onboarding skipped. Add an account any time from the Accounts card.");
        };

        var steps = Ui.Row(12);
        steps.Add(BuildOnboardStep(1, _obT1, _obD1, _obClientBadge, _obChoose), 1f);
        steps.Add(BuildOnboardStep(2, _obT2, _obD2, _obAccountBadge, _obAdd), 1f);
        steps.Add(BuildOnboardStep(3, _obT3, _obD3, _obLaunchBadge, _obLaunch), 1f);
        _onboardContent.Controls.Add(steps);

        // footer actions
        _obHelp.Margin = new Padding(0, 0, 8, 0);
        _obGuide.Margin = new Padding(0, 0, 8, 0);
        var footFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Anchor = AnchorStyles.None,
        };
        footFlow.Controls.Add(_obHelp);
        footFlow.Controls.Add(_obGuide);
        footFlow.Controls.Add(_obSkip);

        var footHost = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 1,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        footHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        footHost.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        footHost.Controls.Add(footFlow, 0, 0);
        _onboardContent.Controls.Add(footHost);

        _obSafety.AutoSize = true;
        _obSafety.MaximumSize = new Size(820, 0);
        _obSafety.TextAlign = ContentAlignment.MiddleCenter;
        _obSafety.Font = Theme.UI(8.5f);
        _obSafety.Tag = Roles.Muted;
        _obSafety.Anchor = AnchorStyles.None;
        _obSafety.Margin = Padding.Empty;
        _onboardContent.Controls.Add(_obSafety);

        host.Controls.Add(_onboardContent);
        host.Resize += (_, _) => CenterOnboarding();
        _onboardContent.SizeChanged += (_, _) => CenterOnboarding();
        return host;
    }

    private static CardPanel BuildOnboardStep(int number, WrapLabel title, WrapLabel desc, Badge badge, Button action)
    {
        var card = Ui.Card(8);
        card.Dock = DockStyle.None;
        card.CornerRadius = 5;
        card.Margin = Padding.Empty;

        var head = Ui.Row(8);
        head.AddFixed(new StepNumber { Number = number }, 24);
        head.Add(title, 1f);
        card.Content.Controls.Add(head);
        card.Content.Controls.Add(desc);
        card.Content.Controls.Add(badge);
        action.Margin = new Padding(0, 2, 0, 0);
        card.Content.Controls.Add(action);
        return card;
    }

    private void CenterOnboarding()
    {
        if (_onboardHost == null || _onboardContent == null) return;
        int w = _onboardHost.ClientSize.Width;
        int side = w > 1000 ? Math.Max(16, (w - 960) / 2) : 16;
        int top = Math.Max(16, (_onboardHost.ClientSize.Height - _onboardContent.Height) / 2);
        var pad = new Padding(side, top, side, 16);
        if (_onboardHost.Padding != pad) _onboardHost.Padding = pad;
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
            SetStatus($"Auto Tap ON - {_settings.AutoTapButton.ToLowerInvariant()} click every {_tapTimer.Interval} ms on in-game windows. F6 to stop.");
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
            ? "Input Clone ON - keys typed while a Roblox window is focused are posted to the other clients. F8 to stop."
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
            SetStatus("No macro recorded yet - press F9 to record one, or use Tools → Macros.");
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
        UpdateThemeButton();
        UpdateClientInfo();
        RefreshAccounts();
        RebuildInstancesList(_manager.Snapshot());
        RefreshLockLabel();
        UpdateStatusCounts();
        _lvAccounts.Invalidate();
        _lvInstances.Invalidate();
    }

    private void UpdateThemeButton()
    {
        var lang = _settings.Language;
        bool dark = Theme.Mode == ThemeMode.Dark;
        _btnTheme.Text = dark ? IconGlyph.Moon : IconGlyph.Sun;
        _btnTheme.Font = Theme.IconFont(10.5f);
        _tipTheme.SetToolTip(_btnTheme, Localizer.T(lang, dark ? "header.theme_to_light" : "header.theme_to_dark"));
    }

    private void ApplyLanguage()
    {
        var lang = _settings.Language;
        string T(string key) => Localizer.T(lang, key);

        Text = T("app.title");
        _lblTitle.Text = Branding.AppName;
        _lblSubtitle.Text = T("app.tagline");

        _btnPlayHub.SetText(T("header.playhub"));
        _btnBoost.SetText(T("header.boost"));
        _btnTools.SetText(T("header.tools"));
        _btnGuide.SetText(T("header.guide"));
        _btnSettings.SetText(T("header.settings"));
        _btnAddAccount.SetText(T("accounts.add"));
        _btnArrange.SetText(T("instances.arrange"));

        _btnLaunchAccount.Text = T("accounts.launch");
        _btnLaunchAll.Text = T("accounts.launch_all");
        _btnEditAccount.Text = T("accounts.edit");
        _btnRemoveAccount.Text = T("accounts.remove");
        _btnCheckAccount.Text = T("accounts.check");
        _btnImportCookies.Text = T("accounts.import");
        _btnRefreshAll.Text = T("accounts.refresh_all");
        _btnCleanExpired.Text = T("accounts.clean_expired");

        _btnMultiView.Text = T("instances.multiview");
        _btnFocus.Text = T("instances.focus");
        _btnRejoin.Text = T("instances.rejoin");
        _btnKill.Text = T("instances.kill");
        _btnKillAll.Text = T("instances.kill_all");
        _btnTrim.Text = T("instances.trim");
        _btnScreensOff.Text = T("instances.screens_off");
        _btnScreensOn.Text = T("instances.screens_on");
        _chkAutoRejoin.Text = T("instances.auto_rejoin");
        _chkRename.Text = T("instances.rename");

        _lblAccountsHead.Text = T("accounts.title");
        _lblInstancesHead.Text = T("instances.title");
        _lblAccountsNote.Text = _accounts.Count == 0 ? T("accounts.note_empty") : T("accounts.note");

        var accountCols = new[]
        {
            "col.account", "col.squad", "col.tag", "col.place", "col.cookie", "col.checked", "col.used",
        };
        for (int i = 0; i < accountCols.Length && i < _lvAccounts.Columns.Count; i++)
            _lvAccounts.Columns[i].Text = T(accountCols[i]);

        var instCols = new[]
        {
            "col.slot", "col.account", "col.place", "col.pid", "col.status", "col.uptime",
            "col.rejoins", "col.window",
        };
        for (int i = 0; i < instCols.Length && i < _lvInstances.Columns.Count; i++)
            _lvInstances.Columns[i].Text = T(instCols[i]);

        _obTitle.Text = T("onboarding.title");
        _obDesc.Text = T("onboarding.desc");
        _obT1.Text = T("onboarding.step1.title");
        _obD1.Text = T("onboarding.step1.desc");
        _obT2.Text = T("onboarding.step2.title");
        _obD2.Text = T("onboarding.step2.desc");
        _obT3.Text = T("onboarding.step3.title");
        _obD3.Text = T("onboarding.step3.desc");
        _obChoose.Text = T("onboarding.step1.button");
        _obAdd.Text = T("onboarding.step2.button");
        _obLaunch.Text = T("onboarding.step3.button");
        _obHelp.Text = T("onboarding.help_cookie");
        _obGuide.Text = T("onboarding.open_guide");
        _obSkip.Text = T("onboarding.skip");
        _obSafety.Text = T("onboarding.safety");

        UpdateThemeButton();
        UpdateClientInfo();
        UpdateStatusCounts();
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
        var lang = _settings.Language;
        _lblTitle.Text = Branding.AppName;
        _lblSubtitle.Text = Localizer.T(lang, "app.tagline");
        _lblClientTag.Text = Localizer.T(lang, "header.client");
        _lblClientPath.Text = _client.IsValid ? _client.Folder : Localizer.T(lang, "header.client_unset");
        _lblClientPath.ForeColor = _client.IsValid ? Theme.Current.Ok : Theme.Current.Error;
        _btnBrowse.Text = Localizer.T(lang, "header.change");
        UpdateOnboarding();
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

        Theme.StyleMenu(menu);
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

    private void MarkOnboardingDone()
    {
        try
        {
            Directory.CreateDirectory(Storage.Dir);
            File.WriteAllText(OnboardingMarker, DateTime.UtcNow.ToString("o"));
        }
        catch { /* onboarding marker must never block startup */ }
    }

    private void UpdateOnboarding()
    {
        if (_onboardHost == null) return;
        try
        {
            bool folderReady = _client.IsValid;
            int count = _accounts.Count;
            bool ready = folderReady && count > 0;
            bool show = !File.Exists(OnboardingMarker) && !ready;
            _onboardHost.Visible = show;
            _mainHost.Visible = !show;

            var lang = _settings.Language;
            _obClientBadge.Text = Localizer.T(lang, folderReady ? "onboarding.step1.badge_ready" : "onboarding.step1.badge_unset");
            _obClientBadge.Kind = folderReady ? BadgeKind.Ok : BadgeKind.Neutral;
            if (count == 0)
            {
                _obAccountBadge.Text = Localizer.T(lang, "onboarding.step2.badge_none");
                _obAccountBadge.Kind = BadgeKind.Neutral;
            }
            else
            {
                _obAccountBadge.Text = string.Format(Localizer.T(lang, "onboarding.step2.badge_some"), count);
                _obAccountBadge.Kind = BadgeKind.Ok;
            }
            _obLaunchBadge.Text = Localizer.T(lang, ready ? "onboarding.step3.badge_ready" : "onboarding.step3.badge_waiting");
            _obLaunchBadge.Kind = ready ? BadgeKind.Ok : BadgeKind.Neutral;
            _obLaunch.Enabled = ready;
            if (show) CenterOnboarding();
        }
        catch { /* onboarding must never block startup */ }
    }

    private void UpdateStatusCounts(IReadOnlyList<LiveInstance>? list = null)
    {
        if (_lblCount == null) return;
        var lang = _settings.Language;
        int running = list != null
            ? list.Count(i => i.State != InstanceState.Exited)
            : _manager.Snapshot().Count(i => i.State != InstanceState.Exited);
        _lblCount.Text = $"{_accounts.Count} {Localizer.T(lang, "status.accounts")} · {running} {Localizer.T(lang, "status.running")}";
        _lblBoost.Text = $"{Localizer.T(lang, "status.boost")}: {PerformanceProfiles.Get(_settings.PerformanceProfile).Name}";
        _lblVersion.Text = $"v{AppInfo.Version}";
    }

    private void ShowToolsMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Multi-View…", null, (_, _) => OpenMultiView());
        menu.Items.Add("Server Radar…", null, (_, _) => OpenServerRadar());
        menu.Items.Add("Macros…", null, (_, _) => OpenMacros());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Launch manual client", null, (_, _) => _ = LaunchCoreAsync(null, null, null));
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

        Theme.StyleMenu(menu);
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
            SetStatus("No saved layout yet - arrange the windows and use \"Save current positions\".");
            return;
        }
        _settings.LayoutMode = "Custom";
        Storage.SaveSettings(_settings);
        SetStatus(_manager.ArrangeAll());
    }

    // ------------------------------------------------------------------ accounts

    private void RefreshAccounts(Guid? selectId = null)
    {
        if (selectId == null && _lvAccounts.SelectedItems.Count > 0 && _lvAccounts.SelectedItems[0].Tag is Guid sid)
            selectId = sid;

        _lvAccounts.BeginUpdate();
        _lvAccounts.Items.Clear();
        foreach (var a in _accounts.OrderBy(a => a.Username, StringComparer.OrdinalIgnoreCase))
        {
            var it = new ListViewItem(a.Label) { Tag = a.Id };
            it.SubItems.Add(a.Squad ?? "");
            it.SubItems.Add(a.Tag ?? "");
            it.SubItems.Add(a.DefaultPlaceId ?? "");
            it.SubItems.Add(AccountStatusText(a.LastStatus));
            it.SubItems.Add(FormatStamp(a.LastCheckedUtc));
            it.SubItems.Add(FormatStamp(a.LastUsedUtc));
            it.ToolTipText = BuildAccountTooltip(a);
            _lvAccounts.Items.Add(it);
            if (selectId.HasValue && a.Id == selectId.Value) it.Selected = true;
        }
        _lvAccounts.EndUpdate();
        FitLastColumn(_lvAccounts, 6, 120);

        var lang = _settings.Language;
        _badgeAccounts.Text = _accounts.Count.ToString();
        _lblAccountsNote.Text = _accounts.Count == 0
            ? Localizer.T(lang, "accounts.note_empty")
            : Localizer.T(lang, "accounts.note");
        UpdateStatusCounts();
        UpdateOnboarding();
    }

    private static string FormatStamp(DateTime? utc) =>
        utc.HasValue ? utc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "";

    private string AccountStatusText(string? status)
    {
        var lang = _settings.Language;
        if (string.IsNullOrEmpty(status)) return Localizer.T(lang, "accounts.status_not_checked");
        if (string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase)) return Localizer.T(lang, "accounts.status_valid");
        if (string.Equals(status, "Imported", StringComparison.OrdinalIgnoreCase)) return Localizer.T(lang, "accounts.status_unchecked");
        if (status.StartsWith("Invalid", StringComparison.OrdinalIgnoreCase)) return Localizer.T(lang, "accounts.status_invalid");
        return status;
    }

    private static string RawStatusDetail(string? status)
    {
        if (string.IsNullOrEmpty(status)) return "";
        var idx = status.IndexOf(':');
        return idx >= 0 ? status[(idx + 1)..].Trim() : status;
    }

    private static string BuildAccountTooltip(Account a)
    {
        var lines = new List<string>();
        if (a.UserId > 0) lines.Add("User ID: " + a.UserId);
        if (!string.IsNullOrWhiteSpace(a.Note)) lines.Add("Note: " + a.Note);
        var raw = a.LastStatus;
        if (!string.IsNullOrWhiteSpace(raw) &&
            !raw.Equals("OK", StringComparison.OrdinalIgnoreCase) &&
            !raw.Equals("Imported", StringComparison.OrdinalIgnoreCase))
            lines.Add(raw.StartsWith("Invalid", StringComparison.OrdinalIgnoreCase)
                ? "Cookie: " + RawStatusDetail(raw)
                : "Status: " + raw);
        return lines.Count == 0 ? a.Label : string.Join("\n", lines);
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

        using var dlg = new AccountDialog($"Edit account - {acc.Label}", acc.Cookie, acc.DefaultPlaceId,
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
        UpdateStatusCounts(list);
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

    private sealed class InstRow
    {
        public int Slot;
        public InstanceState State;
        public string Text = "";
    }

    private void RebuildInstancesList(List<LiveInstance> list)
    {
        int? selectedSlot = _lvInstances.SelectedItems.Count > 0 && _lvInstances.SelectedItems[0].Tag is InstRow sel
            ? sel.Slot
            : null;

        _lvInstances.BeginUpdate();
        _lvInstances.Items.Clear();
        foreach (var i in list.OrderBy(i => i.Slot))
        {
            var stateText = StateText(i.State);
            var row = new InstRow { Slot = i.Slot, State = i.State, Text = stateText };
            var it = new ListViewItem(i.Slot.ToString("00")) { Tag = row };
            it.SubItems.Add(i.Label);
            it.SubItems.Add(i.PlaceId.HasValue ? i.PlaceId.Value.ToString() : "");
            it.SubItems.Add(i.Pid.ToString());
            it.SubItems.Add(stateText);
            it.SubItems.Add(i.State == InstanceState.Exited ? "" : FormatUptime(DateTime.UtcNow - i.StartedUtc));
            it.SubItems.Add(i.RejoinAttempts.ToString());
            it.SubItems.Add(i.WindowTitle);
            var tip = new List<string>();
            if (!string.IsNullOrWhiteSpace(i.StatusNote)) tip.Add(i.StatusNote);
            if (!string.IsNullOrWhiteSpace(i.LastErrorLabel)) tip.Add(i.LastErrorLabel);
            it.ToolTipText = string.Join("\n", tip);
            _lvInstances.Items.Add(it);
            if (selectedSlot.HasValue && i.Slot == selectedSlot.Value) it.Selected = true;
        }
        _lvInstances.EndUpdate();
        FitLastColumn(_lvInstances, 7, 120);
        _badgeInstances.Text = list.Count(i => i.State != InstanceState.Exited).ToString();
    }

    private string StateText(InstanceState s)
    {
        var key = "state." + s;
        var text = Localizer.T(_settings.Language, key);
        return text == key ? s.ToString() : text;
    }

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
        return _lvInstances.SelectedItems[0].Tag is InstRow row ? row.Slot : null;
    }

    // ------------------------------------------------------------------ table owner draw

    private static void FitLastColumn(ListView lv, int lastIndex, int minWidth)
    {
        if (lv.Columns.Count <= lastIndex) return;
        int w = lv.ClientSize.Width;
        if (w <= 0) return;
        int used = 0;
        for (int i = 0; i < lastIndex; i++) used += lv.Columns[i].Width;
        int target = Math.Max(minWidth, w - used - 2);
        if (lv.Columns[lastIndex].Width != target) lv.Columns[lastIndex].Width = target;
    }

    private static void DrawListHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        using (var bg = new SolidBrush(p.Alt)) g.FillRectangle(bg, e.Bounds);
        using (var line = new Pen(p.Border))
            g.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        var text = (e.Header?.Text ?? "").ToUpperInvariant();
        var rect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y,
            Math.Max(1, e.Bounds.Width - 12), Math.Max(1, e.Bounds.Height - 1));
        TextRenderer.DrawText(g, text, Theme.Mono(7.25f, semibold: true), rect, p.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    private static void DrawListRow(object? sender, DrawListViewItemEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        bool selected = (e.State & ListViewItemStates.Selected) != 0;
        var bg = selected ? Theme.Blend(p.Surface, p.Accent, 0.11) : p.Surface;
        using (var b = new SolidBrush(bg)) g.FillRectangle(b, e.Bounds);
        if (selected)
        {
            using var acc = new SolidBrush(p.Accent);
            g.FillRectangle(acc, e.Bounds.Left, e.Bounds.Top, 2, e.Bounds.Height);
        }
        using (var line = new Pen(Theme.Blend(p.Surface, p.Border, 0.55)))
            g.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        e.DrawDefault = false;
    }

    private void DrawAccountSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        var bounds = e.Bounds;
        int col = e.ColumnIndex;
        if (col == 0)
        {
            var acc = FindAccount(e.Item?.Tag);
            var label = acc?.Label ?? e.SubItem?.Text ?? "";
            var sub = BuildAccountSubline(acc);
            DrawAvatar(g, new Rectangle(bounds.X + 8, bounds.Y + (bounds.Height - 26) / 2, 26, 26), label, p, 9f);
            int tx = bounds.X + 8 + 26 + 9;
            int tw = Math.Max(10, bounds.Right - tx - 8);
            TextRenderer.DrawText(g, label, Theme.UI(9.25f, semibold: true),
                new Rectangle(tx, bounds.Y + 5, tw, 18), p.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (!string.IsNullOrEmpty(sub))
                TextRenderer.DrawText(g, sub, Theme.UI(8f),
                    new Rectangle(tx, bounds.Y + 22, tw, 16), p.Muted,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        else if (col == 1 || col == 2)
        {
            DrawTagChipOrMuted(g, bounds, e.SubItem?.Text, Localizer.T(_settings.Language, "header.client_unset"), p);
        }
        else if (col == 3)
        {
            DrawCellText(g, bounds, e.SubItem?.Text, Theme.Mono(8.25f), p.Text, 8);
        }
        else if (col == 4)
        {
            var info = AccountStatusInfo(FindAccount(e.Item?.Tag));
            DrawBadge(g, bounds, info.Text, info.Kind, p);
        }
        else
        {
            DrawCellText(g, bounds, e.SubItem?.Text, Theme.UI(8.5f), p.Muted, 8);
        }
    }

    private void DrawInstanceSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        var bounds = e.Bounds;
        var row = e.Item?.Tag as InstRow;
        switch (e.ColumnIndex)
        {
            case 0:
                DrawCellText(g, bounds, e.SubItem?.Text, Theme.Mono(8.25f), p.Secondary, 8);
                break;
            case 1:
                var label = e.SubItem?.Text ?? "";
                DrawAvatar(g, new Rectangle(bounds.X + 8, bounds.Y + (bounds.Height - 22) / 2, 22, 22), label, p, 8f);
                int tx = bounds.X + 8 + 22 + 8;
                TextRenderer.DrawText(g, label, Theme.UI(9f, semibold: true),
                    new Rectangle(tx, bounds.Y, Math.Max(10, bounds.Right - tx - 8), bounds.Height), p.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                break;
            case 2:
                DrawCellText(g, bounds, e.SubItem?.Text, Theme.Mono(8.25f), p.Secondary, 8);
                break;
            case 3:
                DrawCellText(g, bounds, e.SubItem?.Text, Theme.Mono(8f), p.Muted, 8);
                break;
            case 4:
                DrawBadge(g, bounds, row?.Text ?? e.SubItem?.Text ?? "", StateBadgeKind(row?.State ?? InstanceState.Exited), p);
                break;
            case 5:
                DrawCellText(g, bounds, e.SubItem?.Text, Theme.Mono(8f), p.Secondary, 8);
                break;
            case 6:
                DrawCellText(g, bounds, e.SubItem?.Text, Theme.Mono(8f), p.Muted, 8);
                break;
            default:
                DrawCellText(g, bounds, e.SubItem?.Text, Theme.UI(8.5f), p.Muted, 8);
                break;
        }
    }

    private Account? FindAccount(object? tag) =>
        tag is Guid id ? _accounts.FirstOrDefault(a => a.Id == id) : null;

    private static string BuildAccountSubline(Account? a)
    {
        if (a == null) return "";
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(a.Username)) parts.Add("@" + a.Username);
        if (a.UserId > 0) parts.Add("ID " + a.UserId);
        return string.Join(" · ", parts);
    }

    private (string Text, BadgeKind Kind) AccountStatusInfo(Account? a)
    {
        var raw = a?.LastStatus;
        var lang = _settings.Language;
        if (string.IsNullOrEmpty(raw)) return (Localizer.T(lang, "accounts.status_not_checked"), BadgeKind.Neutral);
        if (string.Equals(raw, "OK", StringComparison.OrdinalIgnoreCase)) return (Localizer.T(lang, "accounts.status_valid"), BadgeKind.Ok);
        if (string.Equals(raw, "Imported", StringComparison.OrdinalIgnoreCase)) return (Localizer.T(lang, "accounts.status_unchecked"), BadgeKind.Warn);
        if (raw.StartsWith("Invalid", StringComparison.OrdinalIgnoreCase)) return (Localizer.T(lang, "accounts.status_invalid"), BadgeKind.Error);
        return (raw, BadgeKind.Neutral);
    }

    private static BadgeKind StateBadgeKind(InstanceState s) => s switch
    {
        InstanceState.InGame => BadgeKind.Ok,
        InstanceState.InApp => BadgeKind.Accent,
        InstanceState.Starting or InstanceState.Joining or InstanceState.Rejoining => BadgeKind.Warn,
        InstanceState.Disconnected => BadgeKind.Error,
        _ => BadgeKind.Neutral,
    };

    private static void DrawAvatar(Graphics g, Rectangle box, string? label, Palette p, float fontSize)
    {
        var letter = "?";
        foreach (var c in (label ?? "").Trim())
        {
            if (char.IsLetterOrDigit(c)) { letter = char.ToUpperInvariant(c).ToString(); break; }
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(box.X + 0.5f, box.Y + 0.5f, box.Width - 1f, box.Height - 1f);
        using (var fill = new SolidBrush(Theme.Blend(p.Surface, p.Accent, 0.16)))
        using (var pen = new Pen(Theme.Blend(p.Surface, p.Accent, 0.45), 1f))
        {
            g.FillEllipse(fill, rect);
            g.DrawEllipse(pen, rect);
        }
        TextRenderer.DrawText(g, letter, Theme.Mono(fontSize, semibold: true), box, p.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        g.SmoothingMode = SmoothingMode.Default;
    }

    private static void DrawBadge(Graphics g, Rectangle cell, string? text, BadgeKind kind, Palette p)
    {
        var label = text ?? "";
        var font = Theme.Mono(7.5f, semibold: true);
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        int tw = TextRenderer.MeasureText(label, font, new Size(int.MaxValue, int.MaxValue), flags).Width;
        int w = Math.Max(22, Math.Min(Math.Max(24, cell.Width - 12), tw + 14));
        const int h = 21;
        int x = cell.X + 8, y = cell.Y + Math.Max(0, (cell.Height - h) / 2);
        var rect = new Rectangle(x, y, w, h);
        var accent = kind switch
        {
            BadgeKind.Ok => p.Ok,
            BadgeKind.Warn => p.Warn,
            BadgeKind.Error => p.Error,
            BadgeKind.Accent => p.Accent,
            _ => p.BorderStrong,
        };
        var fg = kind switch
        {
            BadgeKind.Ok => p.Ok,
            BadgeKind.Warn => p.Warn,
            BadgeKind.Error => p.Error,
            BadgeKind.Accent => p.Accent,
            _ => p.Secondary,
        };
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Ui.RoundRect(new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f), 3f))
        using (var fill = new SolidBrush(kind == BadgeKind.Neutral ? p.Ink : Theme.Blend(p.Ink, accent, 0.10)))
        using (var pen = new Pen(kind == BadgeKind.Neutral ? p.Border : Theme.Blend(p.Ink, accent, 0.55), 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, label, font, rect, fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        g.SmoothingMode = SmoothingMode.Default;
    }

    private static void DrawTagChipOrMuted(Graphics g, Rectangle cell, string? text, string emptyText, Palette p)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            DrawCellText(g, cell, emptyText, Theme.UI(8.5f), p.Muted, 8);
            return;
        }
        var font = Theme.Mono(7.5f, semibold: true);
        int tw = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue),
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        const int h = 21;
        int w = Math.Max(24, Math.Min(Math.Max(24, cell.Width - 12), tw + 14));
        var rect = new Rectangle(cell.X + 8, cell.Y + Math.Max(0, (cell.Height - h) / 2), w, h);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var path = Ui.RoundRect(new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f), 3f))
        using (var fill = new SolidBrush(p.Ink))
        using (var pen = new Pen(p.Border, 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, text, font, rect, p.Secondary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        g.SmoothingMode = SmoothingMode.Default;
    }

    private static void DrawCellText(Graphics g, Rectangle cell, string? text, Font font, Color color, int padLeft)
    {
        if (string.IsNullOrEmpty(text))
        {
            text = "-";
            color = Theme.Current.Muted;
        }
        var rect = new Rectangle(cell.X + padLeft, cell.Y, Math.Max(1, cell.Width - padLeft - 8), cell.Height);
        TextRenderer.DrawText(g, text, font, rect, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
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
            : "Kill requested - " + InstanceManager.LastKillDetail);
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
