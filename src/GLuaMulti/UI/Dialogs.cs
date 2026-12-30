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
        ClientSize = new Size(480, 188);
        Font = Theme.UI(9.5f);
        ShowInTaskbar = false;
        Branding.Apply(this);

        _txt = Ui.TextBox(initial, password ? "Enter value" : null, mono: !password, minHeight: 30);
        if (password) _txt.UseSystemPasswordChar = true;

        var body = Ui.Stack(8);
        body.Dock = DockStyle.Fill;
        body.Padding = new Padding(20, 18, 20, 4);
        body.Controls.Add(Ui.Wrap(prompt, Roles.Title, 9.75f, semibold: true));
        body.Controls.Add(_txt);

        var ok = Ui.Button("OK", primary: true, height: 32);
        ok.AutoSize = false;
        ok.Size = new Size(88, 32);
        ok.DialogResult = DialogResult.OK;
        var cancel = Ui.Button("Cancel", height: 32);
        cancel.AutoSize = false;
        cancel.Size = new Size(88, 32);
        cancel.DialogResult = DialogResult.Cancel;
        cancel.Margin = new Padding(0, 0, 8, 0);
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(20, 8, 20, 8),
            BackColor = Color.Transparent,
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.Add(body);
        Controls.Add(buttons);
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
    private readonly TextBox _txtCookie = new();
    private readonly TextBox _txtPlace = new();
    private readonly TextBox _txtLink = new();
    private readonly TextBox _txtSquad = new();
    private readonly TextBox _txtTag = new();
    private readonly TextBox _txtNote = new();
    private readonly TextBox _txtProxy = new();
    private readonly NumericUpDown _numSlot = new();
    private readonly ComboBox _cmbPriority = new();
    private readonly ComboBox _cmbPresetOverride = new();
    private readonly Badge _badgeStatus = new() { Text = "Not checked", Kind = BadgeKind.Neutral };
    private readonly WrapLabel _lblResult = new();
    private readonly CheckBox _chkValidate = new() { Text = "Validate cookie with Roblox" };
    private readonly Button _btnSave = new();
    private bool _busy;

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
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1000, 700);
        MinimumSize = new Size(900, 620);
        Font = Theme.UI(9.5f);
        ShowInTaskbar = false;
        Branding.Apply(this);

        Username = username;
        DisplayName = displayName;
        UserId = userId;

        BuildUi(title, cookie, placeId, privateServerLink, username, displayName, userId, hasSavedCookie,
            preferredSlot, priorityOverride, graphicsPresetOverride, squad, tag, note, proxy);
        Theme.Apply(this);
        Shown += (_, _) => Ui.Reflow(this);
    }

    private void BuildUi(string title, string cookie, string placeId, string privateServerLink,
        string username, string displayName, long userId, bool hasSavedCookie,
        int preferredSlot, string priorityOverride, string graphicsPresetOverride,
        string squad, string tag, string note, string proxy)
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Theme.Current.Window,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60f));

        // ------------------------------------------------------------------ header
        var head = new EdgePanel { Dock = DockStyle.Fill, SurfaceRole = Roles.Header, BorderBottom = true };
        var headGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(20, 12, 20, 10),
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        headGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 50f));
        headGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        headGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        var logo = Branding.CreateLogo(34);
        if (logo != null)
        {
            var pic = new PictureBox
            {
                Image = logo,
                Size = new Size(36, 36),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty,
            };
            headGrid.Controls.Add(pic, 0, 0);
        }
        var headText = Ui.Stack(2);
        headText.Dock = DockStyle.Fill;
        headText.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        var lblTitle = Ui.Label(title, Roles.Title, 14.5f, bold: true);
        var lblSub = Ui.Wrap("Cookies stay on this PC and are encrypted with Windows DPAPI.", Roles.Muted, 8.5f);
        headText.Controls.Add(lblTitle);
        headText.Controls.Add(lblSub);
        headGrid.Controls.Add(headText, 1, 0);
        head.Controls.Add(headGrid);
        root.Controls.Add(head, 0, 0);

        // ------------------------------------------------------------------ body
        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(20, 16, 20, 12),
            Margin = Padding.Empty,
            BackColor = Theme.Current.Window,
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57f));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43f));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // ---- left: form blocks
        var formScroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(0, 0, 12, 0),
            Tag = Roles.Transparent,
            BackColor = Theme.Current.Window,
        };
        var form = Ui.Stack(12);
        form.Dock = DockStyle.Top;
        formScroll.Controls.Add(form);

        // Cookie block
        var cookieCard = Ui.Card(8);
        cookieCard.Content.Controls.Add(Ui.Heading("Cookie  ·  .ROBLOSECURITY", 10.5f));
        Ui.ConfigureInput(_txtCookie, multiline: true, mono: true, minHeight: 92);
        _txtCookie.Text = cookie;
        _txtCookie.PlaceholderText = "_|WARNING:-DO-NOT-SHARE-THIS... (paste your own cookie here)";
        cookieCard.Content.Controls.Add(_txtCookie);
        cookieCard.Content.Controls.Add(Ui.Help("The prefix is optional and normalized automatically. The cookie text is never shown again after saving."));
        Ui.ConfigureCheck(_chkValidate, "Validate cookie with Roblox");
        _chkValidate.Checked = !hasSavedCookie;
        cookieCard.Content.Controls.Add(Ui.Check(_chkValidate, "Fills username, display name and user ID automatically."));
        form.Controls.Add(cookieCard);

        // Launch targets block
        var targetsCard = Ui.Card(10);
        targetsCard.Content.Controls.Add(Ui.Heading("Launch targets  ·  optional", 10.5f));
        Ui.ConfigureInput(_txtPlace, mono: true);
        _txtPlace.Text = placeId;
        _txtPlace.PlaceholderText = "e.g. 8737899170";
        Ui.ConfigureInput(_txtLink, mono: true);
        _txtLink.Text = privateServerLink;
        _txtLink.PlaceholderText = "https://www.roblox.com/share?code=...&type=Server";
        var targetRow = Ui.Row(12);
        targetRow.Add(Ui.Field("Default place ID", _txtPlace), 1f);
        targetRow.Add(Ui.Field("Private server link", _txtLink), 2f);
        targetsCard.Content.Controls.Add(targetRow);
        targetsCard.Content.Controls.Add(Ui.Help("The private server link overrides the place when launching. Accepts roblox.com/share?code=...&type=Server and /games/ID?privateServerLinkCode=... links."));
        form.Controls.Add(targetsCard);

        // Per-account overrides (collapsed)
        Ui.ConfigureInput(_numSlot);
        _numSlot.Minimum = 0;
        _numSlot.Maximum = 32;
        _numSlot.Value = Math.Clamp(preferredSlot, 0, 32);
        Ui.ConfigureInput(_cmbPriority);
        _cmbPriority.Items.AddRange(new object[] { "Use Settings default", "Normal", "BelowNormal", "Idle" });
        _cmbPriority.SelectedIndex = (priorityOverride ?? "").Trim().ToLowerInvariant() switch
        {
            "normal" => 1,
            "belownormal" => 2,
            "idle" => 3,
            _ => 0,
        };
        Ui.ConfigureInput(_cmbPresetOverride);
        _cmbPresetOverride.Items.AddRange(new object[] { "Use Settings default", "Default", "Low", "Minimal", "Custom" });
        _cmbPresetOverride.SelectedIndex = (graphicsPresetOverride ?? "").Trim().ToLowerInvariant() switch
        {
            "default" => 1,
            "low" => 2,
            "minimal" => 3,
            "custom" => 4,
            _ => 0,
        };
        var overrides = Ui.Disclosure("Per-account overrides (optional)", expanded: false);
        var ovRow = Ui.Row(12);
        ovRow.Add(Ui.Field("Preferred slot (0 = auto)", _numSlot), 1f);
        ovRow.Add(Ui.Field("Process priority", _cmbPriority), 1f);
        ovRow.Add(Ui.Field("Graphics preset", _cmbPresetOverride), 1f);
        overrides.Content.Controls.Add(ovRow);
        overrides.Content.Controls.Add(Ui.Help("Overrides the global Settings default for this account only. Slot 0 picks any free slot."));
        form.Controls.Add(overrides);

        // Organization, notes & proxy (collapsed)
        var org = Ui.Disclosure("Organization, notes & proxy (optional)", expanded: false);
        Ui.ConfigureInput(_txtSquad);
        _txtSquad.Text = squad;
        _txtSquad.PlaceholderText = "e.g. farm";
        Ui.ConfigureInput(_txtTag);
        _txtTag.Text = tag;
        _txtTag.PlaceholderText = "optional";
        var orgRow = Ui.Row(12);
        orgRow.Add(Ui.Field("Squad / group", _txtSquad), 1f);
        orgRow.Add(Ui.Field("Tag", _txtTag), 1f);
        org.Content.Controls.Add(orgRow);
        Ui.ConfigureInput(_txtProxy, mono: true);
        _txtProxy.Text = proxy;
        _txtProxy.PlaceholderText = "Empty = use Settings default";
        org.Content.Controls.Add(Ui.Field("Proxy override (optional)", _txtProxy, "Stored DPAPI-encrypted; used for Roblox API calls only."));
        Ui.ConfigureInput(_txtNote, multiline: true, minHeight: 58);
        _txtNote.Text = note;
        _txtNote.PlaceholderText = "Optional note for yourself";
        org.Content.Controls.Add(Ui.Field("Note", _txtNote));
        form.Controls.Add(org);

        body.Controls.Add(formScroll, 0, 0);

        // ---- right: always-visible cookie guide
        var guideScroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Tag = Roles.Transparent,
            BackColor = Theme.Current.Window,
        };
        var guide = Ui.Card(10);
        guide.Content.Controls.Add(Ui.Heading("How to get your own cookie", 10.5f));
        guide.Content.Controls.Add(Ui.Help("Use the cookie of your own account. This guide only shows how to read the value from a browser where you are already signed in."));
        var steps = new[]
        {
            "Open roblox.com and log in to the account you want to use.",
            "Press F12 to open Developer Tools.",
            "Open the Application tab (Chrome / Edge) or the Storage tab (Firefox).",
            "Select Cookies, then https://www.roblox.com.",
            "Find the .ROBLOSECURITY row, double-click its Value column, and copy the whole value.",
            "Paste it into the Cookie field on the left, then click Validate cookie or go straight to Save account.",
        };
        var stepStack = Ui.Stack(8);
        for (int i = 0; i < steps.Length; i++)
        {
            var row = Ui.Row(10);
            var num = new StepNumber { Number = i + 1 };
            var text = Ui.Wrap(steps[i], Roles.Secondary, 8.5f);
            row.AddFixed(num, 26);
            row.Add(text, 1f);
            stepStack.Controls.Add(row);
        }
        guide.Content.Controls.Add(stepStack);
        guide.Content.Controls.Add(Ui.Notice(NoticeKind.Warn, "Cookie = full access",
            "Never share your cookie with anyone or paste it into third-party sites. Use alt accounts for automation, and log out in the browser when you are done if needed."));
        guide.Content.Controls.Add(Ui.Notice(NoticeKind.Info, "Privacy",
            "Cookies are stored encrypted with Windows DPAPI and are only readable by this Windows user. GLua Multi never displays the cookie again after saving."));
        guideScroll.Controls.Add(guide);
        body.Controls.Add(guideScroll, 1, 0);

        root.Controls.Add(body, 0, 1);

        // ------------------------------------------------------------------ status strip
        var status = new EdgePanel { Dock = DockStyle.Fill, SurfaceRole = Roles.Surface, BorderTop = true };
        var statusGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(20, 0, 20, 0),
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        statusGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        _badgeStatus.Anchor = AnchorStyles.Left;
        _badgeStatus.Margin = new Padding(0, 0, 10, 0);
        _lblResult.Dock = DockStyle.Fill;
        _lblResult.Tag = Roles.Muted;
        _lblResult.Font = Theme.UI(8.75f);
        _lblResult.TextAlign = ContentAlignment.MiddleLeft;
        _lblResult.Padding = new Padding(10, 0, 0, 0);
        if (hasSavedCookie && userId > 0)
        {
            _badgeStatus.Text = "Saved";
            _badgeStatus.Kind = BadgeKind.Neutral;
            var name = string.IsNullOrWhiteSpace(displayName) ? username : displayName;
            _lblResult.Text = $"{name} (@{username}, id {userId})";
        }
        else
        {
            _badgeStatus.Text = "Not checked";
            _badgeStatus.Kind = BadgeKind.Neutral;
            _lblResult.Text = "Paste a .ROBLOSECURITY cookie, then validate it or save directly.";
        }
        statusGrid.Controls.Add(_badgeStatus, 0, 0);
        statusGrid.Controls.Add(_lblResult, 1, 0);
        status.Controls.Add(statusGrid);
        root.Controls.Add(status, 0, 2);

        // ------------------------------------------------------------------ footer
        var foot = new EdgePanel { Dock = DockStyle.Fill, SurfaceRole = Roles.Footer, BorderTop = true };
        var footGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(20, 0, 18, 0),
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        footGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        footGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var leftActions = new FlowLayoutPanel
        {
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        var btnValidate = Ui.Button("Validate cookie", height: 34);
        btnValidate.AutoSize = false;
        btnValidate.Size = new Size(132, 34);
        btnValidate.Margin = new Padding(0, 0, 8, 0);
        btnValidate.Click += async (_, _) => await ValidateOnlyAsync();
        var btnClear = Ui.Button("Clear cookie", ghost: true, height: 34);
        btnClear.AutoSize = false;
        btnClear.Size = new Size(112, 34);
        btnClear.Margin = Padding.Empty;
        btnClear.Click += (_, _) =>
        {
            _txtCookie.Text = "";
            _chkValidate.Checked = true;
            SetResult(BadgeKind.Neutral, "Not checked", "Cookie cleared.");
            _txtCookie.Focus();
        };
        leftActions.Controls.Add(btnValidate);
        leftActions.Controls.Add(btnClear);

        _btnSave.Text = hasSavedCookie ? "Save changes" : "Save account";
        _btnSave.AutoSize = false;
        _btnSave.Size = new Size(128, 34);
        _btnSave.MinimumSize = new Size(128, 34);
        _btnSave.Tag = Roles.AccentButton;
        _btnSave.Font = Theme.UI(9f, semibold: true);
        _btnSave.FlatStyle = FlatStyle.Flat;
        _btnSave.UseVisualStyleBackColor = false;
        _btnSave.Cursor = Cursors.Hand;
        _btnSave.Margin = new Padding(8, 0, 0, 0);
        _btnSave.Click += async (_, _) => await SaveAsync();
        var btnCancel = Ui.Button("Cancel", height: 34);
        btnCancel.AutoSize = false;
        btnCancel.Size = new Size(92, 34);
        btnCancel.MinimumSize = new Size(92, 34);
        btnCancel.Margin = Padding.Empty;
        btnCancel.DialogResult = DialogResult.Cancel;

        var rightActions = new FlowLayoutPanel
        {
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        rightActions.Controls.Add(_btnSave);
        rightActions.Controls.Add(btnCancel);

        footGrid.Controls.Add(leftActions, 0, 0);
        footGrid.Controls.Add(rightActions, 1, 0);
        foot.Controls.Add(footGrid);
        root.Controls.Add(foot, 0, 3);

        AcceptButton = _btnSave;
        CancelButton = btnCancel;
        Controls.Add(root);
    }

    private async Task ValidateOnlyAsync()
    {
        if (_busy) return;
        var cookie = RobloxAuth.NormalizeCookie(_txtCookie.Text);
        if (cookie.Length < 20)
        {
            SetResult(BadgeKind.Warn, "Missing", "Cookie is empty or too short.");
            _txtCookie.Focus();
            return;
        }
        var proxyRaw = _txtProxy.Text.Trim();
        if (proxyRaw.Length > 0)
        {
            try { proxyRaw = ProxyConfig.Normalize(proxyRaw); }
            catch (FormatException ex)
            {
                SetResult(BadgeKind.Warn, "Proxy", ex.Message);
                return;
            }
        }

        _busy = true;
        _btnSave.Enabled = false;
        SetResult(BadgeKind.Neutral, "Checking", "Checking cookie with Roblox...");
        try
        {
            var u = await RobloxAuth.GetUserInfoAsync(cookie, default, proxyRaw);
            Username = u.Name;
            DisplayName = u.DisplayName;
            UserId = u.Id;
            StatusText = "OK";
            SetResult(BadgeKind.Ok, "Valid", $"{u.DisplayName} (@{u.Name}, id {u.Id})");
        }
        catch (Exception ex)
        {
            StatusText = "Invalid: " + ex.Message;
            SetResult(BadgeKind.Error, "Invalid", ex.Message);
        }
        finally
        {
            _busy = false;
            _btnSave.Enabled = true;
        }
    }

    private async Task SaveAsync()
    {
        if (_busy) return;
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
            try { proxyRaw = ProxyConfig.Normalize(proxyRaw); }
            catch (FormatException ex)
            {
                MessageBox.Show(this, ex.Message, "Proxy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        _busy = true;
        _btnSave.Enabled = false;
        SetResult(BadgeKind.Neutral, "Checking", "Checking cookie...");
        try
        {
            if (_chkValidate.Checked)
            {
                var u = await RobloxAuth.GetUserInfoAsync(cookie, default, proxyRaw);
                Username = u.Name;
                DisplayName = u.DisplayName;
                UserId = u.Id;
                StatusText = "OK";
                SetResult(BadgeKind.Ok, "Valid", $"{u.DisplayName} (@{u.Name}, id {u.Id})");
            }
            else
            {
                StatusText = "Not checked";
                SetResult(BadgeKind.Neutral, "Unchecked", "Skipped validation.");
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
            SetResult(BadgeKind.Error, "Invalid", ex.Message);
        }
        finally
        {
            _busy = false;
            _btnSave.Enabled = true;
        }
    }

    private void SetResult(BadgeKind kind, string badge, string text)
    {
        _badgeStatus.Kind = kind;
        _badgeStatus.Text = badge;
        _lblResult.Text = text;
        _lblResult.ForeColor = kind switch
        {
            BadgeKind.Ok => Theme.Current.Ok,
            BadgeKind.Error => Theme.Current.Error,
            BadgeKind.Warn => Theme.Current.Warn,
            BadgeKind.Accent => Theme.Current.Accent,
            _ => Theme.Current.Muted,
        };
    }
}

/// <summary>Sidebar settings window; edits a copy and exposes it as <see cref="Result"/>.</summary>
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
    private readonly CheckBox _chkAutoFocus = new() { Text = "Focus newly opened windows" };
    private readonly CheckBox _chkPauseMinimized = new() { Text = "Reduce UI updates while minimized" };
    private readonly CheckBox _chkStartMinimized = new() { Text = "Start minimized" };
    private readonly CheckBox _chkConfirmKill = new() { Text = "Confirm Kill all" };
    private readonly CheckBox _chkConfirmExit = new() { Text = "Confirm exit while instances run" };
    private readonly CheckBox _chkMinimizeTray = new() { Text = "Minimize to system tray" };
    private readonly CheckBox _chkHotkeys = new() { Text = "Enable F6-F10 hotkeys" };
    private readonly WrapLabel _lblDiagInfo = new();

    private readonly ComboBox _cmbLayout = new();
    private readonly NumericUpDown _numCols = new();
    private readonly NumericUpDown _numRows = new();
    private readonly NumericUpDown _numW = new();
    private readonly NumericUpDown _numH = new();
    private readonly NumericUpDown _numGap = new();
    private readonly CheckBox _chkAutoArrange = new() { Text = "Arrange windows automatically when an instance opens" };
    private readonly WrapLabel _lblLayoutInfo = new();

    private readonly ComboBox _cmbPreset = new();
    private readonly ComboBox _cmbRenderer = new();
    private readonly CheckBox _chkDpi = new() { Text = "Disable DPI scaling (smaller in-game UI)" };
    private readonly CheckBox _chkApplyLaunch = new() { Text = "Apply these graphics settings on every launch" };
    private readonly WrapLabel _lblGfxInfo = new();
    private readonly NumericUpDown _numCustomQuality = new();
    private readonly CheckBox _chkCustomTexture = new() { Text = "Force lowest texture quality" };
    private readonly CheckBox _chkCustomMsaa = new() { Text = "Disable MSAA" };
    private readonly CheckBox _chkCustomGrass = new() { Text = "Disable grass" };
    private readonly CheckBox _chkCustomVoxelizer = new() { Text = "Pause voxelizer" };
    private readonly CheckBox _chkCustomSky = new() { Text = "Grey sky" };
    private readonly CheckBox _chkCustomCsg = new() { Text = "Reduce CSG detail" };
    private readonly SegmentedControl _cmbFpsCap = new();
    private readonly NumericUpDown _numGlobalQuality = new();
    private readonly CheckBox _chkSmoothPlastic = new() { Text = "Smooth Plastic (heavy textures backed up & reversible)" };
    private readonly CheckBox _chkAudioMute = new() { Text = "Mute audio" };
    private readonly CheckBox _chkFullMute = new() { Text = "Full mute" };
    private readonly CheckBox _chkCustomSkipMips = new() { Text = "Skip texture mips" };
    private readonly CheckBox _chkCustomPostFx = new() { Text = "Disable post-processing" };
    private readonly CheckBox _chkCustomHighResMips = new() { Text = "Skip high-res texture mips" };
    private readonly CheckBox _chkCustomShadows = new() { Text = "Disable shadows" };
    private readonly CheckBox _chkCustomWind = new() { Text = "Disable wind rendering" };
    private readonly List<Control> _customControls = new();

    private readonly CheckBox _chkAutoRejoin = new() { Text = "Auto-rejoin when an instance disconnects or exits" };
    private readonly NumericUpDown _numDelay = new();
    private readonly NumericUpDown _numAttempts = new();
    private readonly CheckBox _chkRename = new() { Text = "Rename Roblox window title per instance" };
    private readonly NumericUpDown _numAutoStop = new();
    private readonly NumericUpDown _numRolling = new();

    private readonly CheckBox _chkRejoinOnKick = new() { Text = "Auto-rejoin kick-related errors too (RejoinOnKick)" };
    private readonly NumericUpDown _numMaxPerHour = new();
    private readonly NumericUpDown _numCooldown = new();
    private readonly CheckBox _chkAntiAfk = new() { Text = "Enable Anti-AFK pulse" };
    private readonly NumericUpDown _numAntiAfkInterval = new();
    private readonly ComboBox _cmbAntiAfkAction = new();
    private readonly CheckBox _chkPresence = new() { Text = "Presence watchdog (Roblox presence API; needs valid accounts/cookies)" };
    private readonly CheckBox _chkFreeze = new() { Text = "Freeze / not-responding watchdog" };
    private readonly NumericUpDown _numFreezeChecks = new();
    private readonly ComboBox _cmbTapButton = new();
    private readonly NumericUpDown _numTapInterval = new();
    private readonly NumericUpDown _numTapJitter = new();
    private readonly NumericUpDown _numTapHold = new();
    private readonly NumericUpDown _numTapX = new();
    private readonly NumericUpDown _numTapY = new();

    private readonly CheckBox _chkDiscord = new() { Text = "Discord webhook notifications" };
    private readonly TextBox _txtDiscord = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _chkTelegram = new() { Text = "Telegram bot notifications" };
    private readonly TextBox _txtTelegramToken = new() { UseSystemPasswordChar = true };
    private readonly TextBox _txtTelegramChat = new();
    private readonly CheckBox _chkNotifyDisconnect = new() { Text = "On disconnect" };
    private readonly CheckBox _chkNotifyRejoin = new() { Text = "On rejoin" };
    private readonly CheckBox _chkNotifyExit = new() { Text = "On process exit" };
    private readonly WrapLabel _lblNotifyInfo = new();

    private readonly CheckBox _chkAutoTrim = new() { Text = "Auto-trim Roblox working sets every" };
    private readonly NumericUpDown _numTrimInterval = new();
    private readonly CheckBox _chkEfficiency = new() { Text = "Efficiency mode (Windows EcoQoS) on Roblox processes (best effort)" };
    private readonly TextBox _txtProxy = new() { UseSystemPasswordChar = true };
    private readonly CheckBox _chkShowProxy = new() { Text = "Show" };
    private readonly WrapLabel _lblHardware = new();
    private readonly WrapLabel _lblPerfInfo = new();
    private readonly WrapLabel _lblPerfInfoOs = new();

    private readonly TextBox _txtClientExe = new();
    private readonly NumericUpDown _numWaveSize = new();
    private readonly NumericUpDown _numWaveDelay = new();

    // Performance profiles & advanced performance controls.
    private readonly ComboBox _cmbProfile = new();
    private readonly ComboBox _cmbCpuMode = new();
    private readonly NumericUpDown _numCpuPercent = new();
    private readonly CheckBox _chkECore = new() { Text = "E-Core pinning (hybrid CPUs)" };
    private readonly CheckBox _chkBackgroundCore = new() { Text = "Background core pin (minimized/ghosted)" };
    private readonly CheckBox _chkThermalGuard = new() { Text = "Thermal Guard" };
    private readonly NumericUpDown _numThermalCpu = new();
    private readonly NumericUpDown _numThermalTemp = new();
    private readonly CheckBox _chkCoolMode = new() { Text = "Cool Mode (stronger throttle)" };
    private readonly CheckBox _chkStaggered = new() { Text = "Staggered wave launch" };
    private readonly NumericUpDown _numStaggerMs = new();
    private readonly CheckBox _chkScreenOffLaunch = new() { Text = "Turn screen off on launch (hide new windows)" };
    private readonly CheckBox _chkMemorySweep = new() { Text = "Deep memory sweep" };
    private readonly NumericUpDown _numSweepSeconds = new();
    private readonly CheckBox _chkMemoryBrake = new() { Text = "Memory Safety Brake" };
    private readonly NumericUpDown _numBrakeFree = new();
    private readonly NumericUpDown _numBrakeProcess = new();
    private readonly ComboBox _cmbMemoryPriority = new();
    private readonly CheckBox _chkKernelStandby = new() { Text = "Auto kernel standby sweep (admin)" };
    private readonly ComboBox _cmbGpuPref = new();
    private readonly WrapLabel _lblProfile = new();
    private readonly List<ProfileCard> _profileCards = new();

    // Sidebar navigation state.
    private readonly Panel _pageHost = new() { Dock = DockStyle.Fill, Tag = Roles.Window };
    private readonly List<Control> _pageHosts = new();
    private readonly List<string> _pageTitles = new();
    private readonly List<string> _pageDescs = new();
    private readonly NavButton?[] _navButtons = new NavButton?[8];
    private readonly Label _lblPageTitle = new();
    private readonly WrapLabel _lblPageDesc = new();

    private static readonly int[] FpsCapMenu = { 0, 60, 30, 15, 10, 8 };
    private static readonly string[] FpsCapLabels = { "Off", "60", "30", "15", "10", "8" };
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
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(920, 640);
        ClientSize = new Size(1020, 740);
        ShowInTaskbar = false;
        Font = Theme.UI(9.5f);
        Branding.Apply(this);

        BuildUi(client);
        Theme.Apply(this);
        SelectPage(startTab >= 0 && startTab < _pageHosts.Count ? startTab : 0);
        Shown += (_, _) => Ui.Reflow(_pageHost);
    }

    // ------------------------------------------------------------------ shell

    private void BuildUi(ClientContext client)
    {
        BuildPages(client);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Theme.Current.Window,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224f));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.Controls.Add(BuildSidebar(), 0, 0);
        root.Controls.Add(BuildMain(), 1, 0);
        Controls.Add(root);
    }

    private void BuildPages(ClientContext client)
    {
        var defs = new (string Title, string Desc, Func<StackPanel> Build)[]
        {
            ("General", "Client folder, startup behavior, language and diagnostics.", () => BuildGeneralPage(client)),
            ("Window layout", "How Roblox windows are arranged when instances launch.", BuildWindowPage),
            ("Graphics & FPS", "Quality, lowered FPS cap and allowlisted graphics flags.", BuildGraphicsPage),
            ("Auto-rejoin", "Recover disconnected instances and schedule restarts.", BuildRejoinPage),
            ("Guard & automation", "Rejoin limits, watchdogs, Anti-AFK pulse and Auto Tap.", BuildGuardPage),
            ("Integrations", "Optional Discord and Telegram notifications.", BuildIntegrationsPage),
            ("Performance & OS", "CPU, memory, proxy and optional Windows helpers.", BuildPerformancePage),
            ("Play Hub", "Custom launcher, wave launching and batch tools.", BuildPlayHubPage),
        };

        for (int i = 0; i < defs.Length; i++)
        {
            var stack = defs[i].Build();
            var host = Ui.ScrollHost(stack, new Padding(24, 18, 24, 24), Roles.Window);
            host.Visible = false;
            _pageHost.Controls.Add(host);
            _pageHosts.Add(host);
            _pageTitles.Add(defs[i].Title);
            _pageDescs.Add(defs[i].Desc);
        }
    }

    private Control BuildSidebar()
    {
        var bar = new EdgePanel { Dock = DockStyle.Fill, SurfaceRole = Roles.Sidebar, BorderRight = true };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Color.Transparent,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 74f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 94f));

        // brand
        var brand = new Panel { Dock = DockStyle.Fill, Tag = Roles.Transparent };
        var logo = Branding.CreateLogo(26);
        if (logo != null)
        {
            brand.Controls.Add(new PictureBox
            {
                Image = logo,
                Size = new Size(26, 26),
                Location = new Point(16, 22),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                TabStop = false,
            });
        }
        brand.Controls.Add(new Label
        {
            Text = "GLua Multi",
            Font = Theme.UI(12f, bold: true),
            Tag = Roles.Title,
            AutoSize = true,
            Location = new Point(50, 16),
            UseMnemonic = false,
            BackColor = Color.Transparent,
        });
        brand.Controls.Add(new Label
        {
            Text = "Settings",
            Font = Theme.UI(8f),
            Tag = Roles.Muted,
            AutoSize = true,
            Location = new Point(51, 39),
            UseMnemonic = false,
            BackColor = Color.Transparent,
        });
        grid.Controls.Add(brand, 0, 0);

        // navigation groups (legacy start indices: 0 General, 1 Window layout, 7 Play Hub, 2 Graphics, 6 Performance, 3 Auto-rejoin, 4 Guard, 5 Integrations)
        var nav = Ui.Stack(14);
        nav.Dock = DockStyle.Top;
        nav.Padding = new Padding(10, 10, 10, 8);
        AddNavGroup(nav, "Workspace", (0, "General", IconGlyph.Sliders), (1, "Window layout", IconGlyph.Layout), (7, "Play Hub", IconGlyph.Play));
        AddNavGroup(nav, "Performance", (2, "Graphics & FPS", IconGlyph.Monitor), (6, "Performance & OS", IconGlyph.Gauge));
        AddNavGroup(nav, "Automation", (3, "Auto-rejoin", IconGlyph.Rotate), (4, "Guard & automation", IconGlyph.Shield));
        AddNavGroup(nav, "Connections", (5, "Integrations", IconGlyph.Mail));
        grid.Controls.Add(nav, 0, 1);

        // tip pinned to the bottom of the sidebar
        var tipHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 8, 16, 12), Tag = Roles.Transparent };
        var tip = Ui.Wrap("Changes here apply to every account unless that account has its own override.", Roles.Muted, 8f);
        tip.Dock = DockStyle.Fill;
        tipHost.Controls.Add(tip);
        grid.Controls.Add(tipHost, 0, 2);

        bar.Controls.Add(grid);
        return bar;
    }

    private void AddNavGroup(StackPanel nav, string label, params (int Index, string Text, string Glyph)[] items)
    {
        var group = Ui.Stack(2);
        var lbl = Ui.Label(label, Roles.Muted, 7.75f, semibold: true);
        lbl.Padding = new Padding(8, 2, 0, 4);
        group.Controls.Add(lbl);
        foreach (var item in items)
        {
            var index = item.Index;
            var button = new NavButton { Text = item.Text, Glyph = item.Glyph, IsActive = false, Height = 36, MinimumSize = new Size(0, 36) };
            button.Click += (_, _) => SelectPage(index);
            _navButtons[index] = button;
            group.Controls.Add(button);
        }
        nav.Controls.Add(group);
    }

    private Control BuildMain()
    {
        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Theme.Current.Window,
        };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 82f));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));

        // page head
        var head = new EdgePanel { Dock = DockStyle.Fill, SurfaceRole = Roles.Window, BorderBottom = true };
        var headStack = Ui.Stack(3);
        headStack.Dock = DockStyle.Fill;
        headStack.Padding = new Padding(24, 16, 24, 10);
        _lblPageTitle.Tag = Roles.Title;
        _lblPageTitle.Font = Theme.UI(15.5f, bold: true);
        _lblPageTitle.UseMnemonic = false;
        _lblPageTitle.Margin = Padding.Empty;
        _lblPageDesc.Tag = Roles.Muted;
        _lblPageDesc.Font = Theme.UI(8.75f);
        headStack.Controls.Add(_lblPageTitle);
        headStack.Controls.Add(_lblPageDesc);
        head.Controls.Add(headStack);
        main.Controls.Add(head, 0, 0);

        main.Controls.Add(_pageHost, 0, 1);

        // sticky footer
        var foot = new EdgePanel { Dock = DockStyle.Fill, SurfaceRole = Roles.Footer, BorderTop = true };
        var footGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(24, 0, 18, 0),
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
        };
        footGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        footGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var hint = Ui.Wrap("Review your changes, then Save changes to apply them.", Roles.Muted, 8.5f);
        hint.Dock = DockStyle.Fill;
        hint.TextAlign = ContentAlignment.MiddleLeft;
        footGrid.Controls.Add(hint, 0, 0);

        var ok = Ui.Button("Save changes", primary: true, height: 34);
        ok.AutoSize = false;
        ok.Size = new Size(124, 34);
        ok.MinimumSize = new Size(124, 34);
        ok.Margin = Padding.Empty;
        ok.Click += (_, _) => SaveAndClose();
        var cancel = Ui.Button("Cancel", height: 34);
        cancel.AutoSize = false;
        cancel.Size = new Size(92, 34);
        cancel.MinimumSize = new Size(92, 34);
        cancel.Margin = new Padding(0, 0, 8, 0);
        cancel.DialogResult = DialogResult.Cancel;

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        footGrid.Controls.Add(buttons, 1, 0);
        foot.Controls.Add(footGrid);
        main.Controls.Add(foot, 0, 2);

        AcceptButton = ok;
        CancelButton = cancel;
        return main;
    }

    private void SelectPage(int index)
    {
        if (index < 0 || index >= _pageHosts.Count) return;
        for (int i = 0; i < _pageHosts.Count; i++)
        {
            bool active = i == index;
            _pageHosts[i].Visible = active;
            var nav = i < _navButtons.Length ? _navButtons[i] : null;
            if (nav != null)
            {
                nav.IsActive = active;
                nav.Invalidate();
            }
        }
        _lblPageTitle.Text = _pageTitles[index];
        _lblPageDesc.Text = _pageDescs[index];
        Ui.Reflow(_pageHost);
    }

    // ------------------------------------------------------------------ builders / helpers

    private static CardPanel AddCard(StackPanel page, string title, string? desc = null)
    {
        var card = Ui.Card(10);
        card.Content.Controls.Add(Ui.Heading(title, 10.5f));
        if (!string.IsNullOrEmpty(desc)) card.Content.Controls.Add(Ui.Help(desc));
        page.Controls.Add(card);
        return card;
    }

    private static WrapLabel Info(WrapLabel label, string? text = null)
    {
        label.Tag = Roles.Muted;
        label.Font = Theme.UI(8.5f);
        label.UseMnemonic = false;
        label.AutoSize = false;
        if (text != null) label.Text = text;
        return label;
    }

    private static NumericUpDown Range(NumericUpDown n, int min, int max, int value)
    {
        Ui.ConfigureInput(n);
        n.Minimum = min;
        n.Maximum = max;
        n.Value = Math.Clamp(value, min, max);
        return n;
    }

    private static ComboBox Pick(ComboBox c, object[] items, object? selected)
    {
        Ui.ConfigureInput(c);
        c.Items.Clear();
        c.Items.AddRange(items);
        c.SelectedItem = selected;
        if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0;
        return c;
    }

    private void CheckRow(StackPanel parent, params CheckBox[] boxes)
    {
        foreach (var box in boxes) Ui.ConfigureCheck(box);
        var row = Ui.Row(12);
        foreach (var box in boxes) row.Add(box, 1f);
        parent.Controls.Add(row);
    }

    private void CheckCol(StackPanel parent, CheckBox box, string? help = null)
    {
        Ui.ConfigureCheck(box);
        parent.Controls.Add(Ui.Check(box, help));
    }

    // ------------------------------------------------------------------ General

    private StackPanel BuildGeneralPage(ClientContext client)
    {
        var page = Ui.Stack(14);

        // Client & startup
        var startup = AddCard(page, "Client & startup", "Choose the Roblox client folder and the defaults used when GLua Multi starts.");
        var c = startup.Content;

        Ui.ConfigureInput(_txtFolder, mono: true);
        _txtFolder.Text = _s.ClientFolder;
        _txtFolder.PlaceholderText = "Folder containing RobloxPlayerBeta.exe";
        var browse = Ui.Button("Browse...", height: 30);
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
        var rowFolder = Ui.Row(10);
        rowFolder.Add(Ui.Field("Client folder (contains RobloxPlayerBeta.exe)", _txtFolder), 1f);
        rowFolder.AddFixed(Ui.FieldAction(browse), 104);
        c.Controls.Add(rowFolder);

        Range(_numSlots, 1, 32, _s.MaxSlots);
        Pick(_cmbTheme, new object[] { "Dark", "Light" },
            string.Equals(_s.Theme, "Light", StringComparison.OrdinalIgnoreCase) ? "Light" : "Dark");
        Pick(_cmbPriority, LaunchPolicy.Priorities.Cast<object>().ToArray(), LaunchPolicy.NormalizePriority(_s.ProcessPriority));
        var rowDefaults = Ui.Row(12);
        rowDefaults.Add(Ui.Field("Max instances (slots)", _numSlots), 1f);
        rowDefaults.Add(Ui.Field("Theme", _cmbTheme), 1f);
        rowDefaults.Add(Ui.Field("Process priority", _cmbPriority), 1f);
        c.Controls.Add(rowDefaults);
        c.Controls.Add(Ui.Help("BelowNormal / Idle keeps Roblox from starving the desktop when several clients run at once."));

        Ui.ConfigureInput(_txtPlace, mono: true);
        _txtPlace.Text = _s.DefaultPlaceId;
        _txtPlace.PlaceholderText = "e.g. 8737899170";
        Ui.ConfigureInput(_txtLink, mono: true);
        _txtLink.Text = _s.DefaultPrivateServerLink;
        _txtLink.PlaceholderText = "https://www.roblox.com/share?code=...&type=Server";
        var rowTargets = Ui.Row(12);
        rowTargets.Add(Ui.Field("Default place ID", _txtPlace), 1f);
        rowTargets.Add(Ui.Field("Default private server link", _txtLink), 2f);
        c.Controls.Add(rowTargets);
        c.Controls.Add(Ui.Help("Used when an account has no link of its own. Accepts roblox.com/share?code=...&type=Server and /games/ID?privateServerLinkCode=... links. The link overrides the place when launching."));

        Ui.ConfigureCheck(_chkAutoFocus); _chkAutoFocus.Checked = _s.AutoFocusOnLaunch;
        Ui.ConfigureCheck(_chkConfirmKill); _chkConfirmKill.Checked = _s.ConfirmKillAll;
        Ui.ConfigureCheck(_chkPauseMinimized); _chkPauseMinimized.Checked = _s.PauseUiWhenMinimized;
        Ui.ConfigureCheck(_chkConfirmExit); _chkConfirmExit.Checked = _s.ConfirmOnExit;
        Ui.ConfigureCheck(_chkStartMinimized); _chkStartMinimized.Checked = _s.StartMinimized;
        CheckRow(c, _chkAutoFocus, _chkConfirmKill);
        CheckRow(c, _chkPauseMinimized, _chkConfirmExit);
        CheckRow(c, _chkStartMinimized);

        Ui.ConfigureInput(_txtTitle, mono: true);
        _txtTitle.Text = _s.WindowTitleTemplate;
        var btnResetTitle = Ui.Button("Reset", height: 30);
        btnResetTitle.Click += (_, _) => _txtTitle.Text = AppInfo.DefaultWindowTitleTemplate;
        var rowTitle = Ui.Row(10);
        rowTitle.Add(Ui.Field("Window title template (tokens: {label} {slot} {pid})", _txtTitle), 1f);
        rowTitle.AddFixed(Ui.FieldAction(btnResetTitle), 88);
        c.Controls.Add(rowTitle);

        // Language & tray
        var lang = AddCard(page, "Language & tray");
        var lc = lang.Content;
        Pick(_cmbLanguage, Localizer.Languages.Cast<object>().ToArray(),
            Localizer.Languages.FirstOrDefault(l => l.Equals(_s.Language, StringComparison.OrdinalIgnoreCase)) ?? "en");
        Ui.ConfigureCheck(_chkMinimizeTray); _chkMinimizeTray.Checked = _s.MinimizeToTray;
        Ui.ConfigureCheck(_chkHotkeys); _chkHotkeys.Checked = _s.EnableHotkeys;
        var rowLang = Ui.Row(12);
        rowLang.Add(Ui.Field("Language", _cmbLanguage), 1f);
        rowLang.Add(_chkMinimizeTray, 1f);
        rowLang.Add(_chkHotkeys, 1f);
        lc.Controls.Add(rowLang);
        lc.Controls.Add(Ui.Notice(NoticeKind.Info, "Storage & risk",
            "Settings and accounts are stored in %APPDATA%\\GLuaMulti. Cookies and secrets are encrypted with Windows DPAPI. Running multiple Roblox instances can get accounts banned; use at your own risk."));

        // Data & diagnostics
        var diag = AddCard(page, "Data & diagnostics", "Copy a diagnostics report or open the folders GLua Multi uses.");
        var dc = diag.Content;
        Info(_lblDiagInfo, $"App v{AppInfo.Version} · schema v{AppInfo.SettingsVersion}");
        var btnDiag = Ui.Button("Copy diagnostics");
        var btnData = Ui.Button("Open app data folder");
        var btnLogs = Ui.Button("Open Roblox logs");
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
        dc.Controls.Add(Ui.ButtonFlow(btnDiag, btnData, btnLogs));
        dc.Controls.Add(_lblDiagInfo);

        return page;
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

    // ------------------------------------------------------------------ Window layout

    private StackPanel BuildWindowPage()
    {
        var page = Ui.Stack(14);

        var card = AddCard(page, "Layout mode",
            "GLua Multi can resize Roblox windows below its normal 816 x 638 minimum by bypassing the resize clamp. Layouts use the primary screen's work area.");
        var c = card.Content;

        Pick(_cmbLayout, new object[] { "Auto (fit screen)", "Grid", "Cascade", "Custom (saved positions)" },
            WindowLayout.ParseMode(_s.LayoutMode) switch
            {
                LayoutMode.Grid => "Grid",
                LayoutMode.Cascade => "Cascade",
                LayoutMode.Custom => "Custom (saved positions)",
                _ => "Auto (fit screen)",
            });
        Range(_numCols, 0, 8, _s.LayoutColumns);
        Range(_numRows, 0, 8, _s.LayoutRows);
        var row1 = Ui.Row(12);
        row1.Add(Ui.Field("Layout mode", _cmbLayout), 1.4f);
        row1.Add(Ui.Field("Columns (0 = auto)", _numCols), 1f);
        row1.Add(Ui.Field("Rows (0 = auto)", _numRows), 1f);
        c.Controls.Add(row1);

        Range(_numW, 0, 7680, _s.WindowWidth);
        Range(_numH, 0, 4320, _s.WindowHeight);
        Range(_numGap, 0, 40, _s.LayoutGap);
        var row2 = Ui.Row(12);
        row2.Add(Ui.Field("Window width (0 = fill)", _numW), 1f);
        row2.Add(Ui.Field("Window height (0 = fill)", _numH), 1f);
        row2.Add(Ui.Field("Gap (px)", _numGap), 1f);
        c.Controls.Add(row2);

        Ui.ConfigureCheck(_chkAutoArrange);
        _chkAutoArrange.Checked = _s.AutoArrangeOnLaunch;
        c.Controls.Add(_chkAutoArrange);
        c.Controls.Add(Ui.Help("Auto fits the largest non-overlapping grid (including 3 x 3 on 1080p with smaller cells). Cascade offsets every window by 36 px. Grids that still do not fit report overlap in the status line below."));

        var actions = AddCard(page, "Layout actions", "Apply an arrangement to currently open Roblox windows, or capture their current positions.");
        Info(_lblLayoutInfo, "");
        var btnArrange = Ui.Button("Arrange now", primary: true);
        var btnSavePos = Ui.Button("Save current positions");
        var btnApplyPos = Ui.Button("Apply saved positions");
        var btnReset = Ui.Button("Reset to auto");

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
                : "No saved positions yet: arrange the windows and use \"Save current positions\" first.";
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

        actions.Content.Controls.Add(Ui.ButtonFlow(btnArrange, btnSavePos, btnApplyPos, btnReset));
        actions.Content.Controls.Add(_lblLayoutInfo);
        return page;
    }

    // ------------------------------------------------------------------ Graphics & FPS

    private StackPanel BuildGraphicsPage()
    {
        var page = Ui.Stack(14);

        // Performance profiles
        var profileCard = AddCard(page, "Performance profile",
            "Fixed bundles that apply several settings at once. Click a card to load its values into the fields below; you can still fine-tune them before saving.");
        var pc = profileCard.Content;

        Ui.ConfigureInput(_cmbProfile);
        _cmbProfile.Items.AddRange(PerformanceProfiles.Names.Cast<object>().ToArray());
        _cmbProfile.SelectedItem = PerformanceProfiles.Normalize(_s.PerformanceProfile);
        _cmbProfile.Visible = false;
        _cmbProfile.SelectedIndexChanged += (_, _) =>
        {
            var name = _cmbProfile.SelectedItem as string;
            if (name != null) RefreshProfileCards(name);
        };
        pc.Controls.Add(_cmbProfile);

        var flow = Ui.Flow(8);
        foreach (var name in PerformanceProfiles.Names)
        {
            var profile = PerformanceProfiles.Get(name);
            var card = new ProfileCard
            {
                Text = profile.Name,
                Summary = profile.Summary,
                ActiveText = "SELECTED",
                Width = 220,
                Height = 98,
            };
            var chosen = name;
            card.Click += (_, _) =>
            {
                _cmbProfile.SelectedItem = chosen;
                ApplyProfileToControls(PerformanceProfiles.Get(chosen));
                var caps = PerformanceProfiles.Capabilities(chosen);
                _lblPerfInfo.Text = $"Loaded '{chosen}'. Press Save changes to persist and apply. {caps}";
                _lblProfile.Text = caps;
                Ui.Reflow(this);
            };
            _profileCards.Add(card);
            flow.Controls.Add(card);
        }
        pc.Controls.Add(flow);

        Info(_lblProfile, PerformanceProfiles.Capabilities(_s.PerformanceProfile));
        pc.Controls.Add(_lblProfile);
        RefreshProfileCards(PerformanceProfiles.Normalize(_s.PerformanceProfile));

        // Frame rate & quality
        var quality = AddCard(page, "Frame rate & quality",
            "GLua Multi only lowers the FPS cap; there is no FPS unlocker and no free-form Fast Flags.");
        var qc = quality.Content;

        _cmbFpsCap.AddRange(FpsCapLabels);
        _cmbFpsCap.SelectedIndex = Math.Max(0, Array.IndexOf(FpsCapMenu, GraphicsPreset.NormalizeFpsCap(_s.FpsCap)));
        var fpsCol = Ui.Stack(4);
        fpsCol.Controls.Add(Ui.Label("FPS cap", Roles.Secondary, 8.5f, semibold: true));
        fpsCol.Controls.Add(_cmbFpsCap);
        fpsCol.Controls.Add(Ui.Help("Lowered caps only. Saved to GlobalBasicSettings_13.xml with an automatic backup."));

        Range(_numGlobalQuality, 0, 10, Math.Clamp(_s.GlobalQualityLevel, 0, 10));
        var rowFps = Ui.Row(16);
        rowFps.Add(fpsCol, 1.25f);
        rowFps.Add(Ui.Field("Game quality level (0 = off)", _numGlobalQuality,
            "Written to GlobalBasicSettings_13.xml; restorable at any time."), 1f);
        qc.Controls.Add(rowFps);

        Pick(_cmbPreset, GraphicsPreset.Presets.Cast<object>().ToArray(), LaunchPolicy.NormalizePreset(_s.GraphicsPreset));
        Pick(_cmbRenderer, GraphicsPreset.Renderers.Cast<object>().ToArray(),
            GraphicsPreset.Renderers.FirstOrDefault(p => p.Equals(_s.GraphicsRenderer, StringComparison.OrdinalIgnoreCase)) ?? "Auto");
        var rowPreset = Ui.Row(12);
        rowPreset.Add(Ui.Field("Graphics preset", _cmbPreset), 1f);
        rowPreset.Add(Ui.Field("Renderer", _cmbRenderer), 1f);
        qc.Controls.Add(rowPreset);

        Ui.ConfigureCheck(_chkAudioMute); _chkAudioMute.Checked = _s.AudioMute;
        Ui.ConfigureCheck(_chkFullMute); _chkFullMute.Checked = _s.FullMute;
        Ui.ConfigureCheck(_chkApplyLaunch); _chkApplyLaunch.Checked = _s.ApplyGraphicsOnLaunch;
        Ui.ConfigureCheck(_chkSmoothPlastic); _chkSmoothPlastic.Checked = _s.SmoothPlastic;
        Ui.ConfigureCheck(_chkDpi); _chkDpi.Checked = _s.GraphicsDisableDpiScale;
        CheckRow(qc, _chkAudioMute, _chkFullMute);
        CheckRow(qc, _chkApplyLaunch, _chkSmoothPlastic);
        CheckRow(qc, _chkDpi);

        Info(_lblGfxInfo, "");
        var apply = Ui.Button("Apply now", primary: true);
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
        qc.Controls.Add(Ui.ButtonFlow(apply));
        qc.Controls.Add(_lblGfxInfo);
        qc.Controls.Add(Ui.Help(
            "Presets only write Roblox-allowlisted Fast Flags to ClientSettings\\ClientAppSettings.json in the client folder and " +
            "%LOCALAPPDATA%\\Roblox (existing files are backed up once as *.gluamulti.bak and restored on Default). " +
            "FPS cap, game quality and mute are written to GlobalBasicSettings_13.xml (backed up once and restored when all overrides are off). " +
            "Smooth Plastic moves heavy .png/.dds textures to .gluamulti-smooth-plastic and restores them when turned off. Restart clients to apply."));

        // Advanced flags (collapsed)
        var adv = Ui.Disclosure("Advanced flags (allowlisted only)", expanded: false);
        var inside = adv.Content;
        inside.Controls.Add(Ui.Help("Only reviewed, static flags are written. There is no free-form flag input. These options apply when Graphics preset = Custom."));

        Range(_numCustomQuality, 1, 10, _s.CustomRenderQuality);
        Ui.ConfigureCheck(_chkCustomTexture); _chkCustomTexture.Checked = _s.CustomTextureLowest;
        Ui.ConfigureCheck(_chkCustomMsaa); _chkCustomMsaa.Checked = _s.CustomDisableMsaa;
        Ui.ConfigureCheck(_chkCustomGrass); _chkCustomGrass.Checked = _s.CustomDisableGrass;
        Ui.ConfigureCheck(_chkCustomVoxelizer); _chkCustomVoxelizer.Checked = _s.CustomPauseVoxelizer;
        Ui.ConfigureCheck(_chkCustomSky); _chkCustomSky.Checked = _s.CustomGraySky;
        Ui.ConfigureCheck(_chkCustomCsg); _chkCustomCsg.Checked = _s.CustomReduceCsgDetail;
        Ui.ConfigureCheck(_chkCustomShadows); _chkCustomShadows.Checked = _s.CustomDisableShadows;
        Ui.ConfigureCheck(_chkCustomWind); _chkCustomWind.Checked = _s.CustomDisableWind;
        Ui.ConfigureCheck(_chkCustomSkipMips); _chkCustomSkipMips.Checked = _s.CustomSkipMips;
        Ui.ConfigureCheck(_chkCustomPostFx); _chkCustomPostFx.Checked = _s.CustomDisablePostFx;
        Ui.ConfigureCheck(_chkCustomHighResMips); _chkCustomHighResMips.Checked = _s.CustomSkipHighResMips;

        var customRow1 = Ui.Row(12);
        customRow1.Add(Ui.Field("Render quality level (1 = lowest, 10 = highest)", _numCustomQuality), 1f);
        customRow1.Add(_chkCustomTexture, 1f);
        customRow1.Add(_chkCustomMsaa, 1f);
        inside.Controls.Add(customRow1);
        CheckRow(inside, _chkCustomGrass, _chkCustomVoxelizer, _chkCustomSky);
        CheckRow(inside, _chkCustomCsg, _chkCustomShadows, _chkCustomWind);
        CheckRow(inside, _chkCustomSkipMips, _chkCustomPostFx, _chkCustomHighResMips);
        inside.Controls.Add(Ui.Notice(NoticeKind.Info, "Reversible",
            "Everything above is tracked and the original files are restored via Restore in the Boost menu, or by switching back to Default and turning overrides off."));
        page.Controls.Add(adv);

        _customControls.AddRange(new Control[]
        {
            _numCustomQuality, _chkCustomTexture, _chkCustomMsaa, _chkCustomGrass,
            _chkCustomVoxelizer, _chkCustomSky, _chkCustomCsg, _chkCustomShadows, _chkCustomWind,
            _chkCustomSkipMips, _chkCustomPostFx, _chkCustomHighResMips,
        });
        _cmbPreset.SelectedIndexChanged += (_, _) => UpdateCustomControls();
        UpdateCustomControls();

        return page;
    }

    private void RefreshProfileCards(string name)
    {
        foreach (var card in _profileCards)
            card.Active = string.Equals(card.Text, name, StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateCustomControls()
    {
        bool custom = string.Equals(_cmbPreset.SelectedItem as string, GraphicsPreset.Custom, StringComparison.OrdinalIgnoreCase);
        foreach (var c in _customControls) c.Enabled = custom;
    }

    // ------------------------------------------------------------------ Auto-rejoin

    private StackPanel BuildRejoinPage()
    {
        var page = Ui.Stack(14);

        var card = AddCard(page, "Auto-rejoin",
            "Watches each instance log for disconnect lines and error codes, and also reacts when the Roblox process exits on its own. After the delay it relaunches the same account into the same place, job or private server.");
        var c = card.Content;
        Ui.ConfigureCheck(_chkAutoRejoin); _chkAutoRejoin.Checked = _s.AutoRejoin;
        c.Controls.Add(_chkAutoRejoin);
        Range(_numDelay, 1, 120, _s.RejoinDelaySeconds);
        Range(_numAttempts, 0, 50, _s.MaxRejoinAttempts);
        var row = Ui.Row(12);
        row.Add(Ui.Field("Delay before rejoining (seconds)", _numDelay), 1f);
        row.Add(Ui.Field("Max rejoin attempts", _numAttempts), 1f);
        c.Controls.Add(row);
        Ui.ConfigureCheck(_chkRename); _chkRename.Checked = _s.RenameWindowTitles;
        c.Controls.Add(_chkRename);
        c.Controls.Add(Ui.Help("Non-retryable errors (moderation, auth, update required) stop auto-rejoin instead of looping forever."));

        var sched = AddCard(page, "Scheduled & rolling restarts", "Optional timers that run while GLua Multi stays open.");
        Range(_numAutoStop, 0, 1440, _s.AutoStopMinutes);
        Range(_numRolling, 0, 1440, _s.RollingRestartMinutes);
        var row2 = Ui.Row(12);
        row2.Add(Ui.Field("Scheduled auto-stop (minutes, 0 = off)", _numAutoStop), 1f);
        row2.Add(Ui.Field("Rolling restart interval (minutes, 0 = off)", _numRolling), 1f);
        sched.Content.Controls.Add(row2);
        sched.Content.Controls.Add(Ui.Help("Auto-stop kills all instances once the configured minutes elapse after the first launch. Rolling restart recycles the oldest running instance once per interval (one at a time)."));

        return page;
    }

    // ------------------------------------------------------------------ Guard & automation

    private StackPanel BuildGuardPage()
    {
        var page = Ui.Stack(14);

        var limits = AddCard(page, "Rejoin limits", "Cap how often auto-rejoin may relaunch an account and how long it waits between attempts.");
        Ui.ConfigureCheck(_chkRejoinOnKick); _chkRejoinOnKick.Checked = _s.RejoinOnKick;
        limits.Content.Controls.Add(_chkRejoinOnKick);
        Range(_numMaxPerHour, 0, 200, _s.MaxRejoinsPerHour);
        Range(_numCooldown, 1, 600, _s.RejoinCooldownSeconds);
        var rowLimits = Ui.Row(12);
        rowLimits.Add(Ui.Field("Max rejoins per account per hour (0 = unlimited)", _numMaxPerHour), 1f);
        rowLimits.Add(Ui.Field("Cooldown between rejoins (seconds)", _numCooldown), 1f);
        limits.Content.Controls.Add(rowLimits);

        var afk = AddCard(page, "Anti-AFK pulse", "Posts Space (or a small center click) to each in-game window; no injection. Roblox may change behavior or flag automation, so use at your own risk.");
        Ui.ConfigureCheck(_chkAntiAfk); _chkAntiAfk.Checked = _s.AntiAfkEnabled;
        afk.Content.Controls.Add(_chkAntiAfk);
        Range(_numAntiAfkInterval, 5, 3600, _s.AntiAfkIntervalSeconds);
        Pick(_cmbAntiAfkAction, new object[] { "Space", "MicroClick" },
            _s.AntiAfkAction.Equals("MicroClick", StringComparison.OrdinalIgnoreCase) ? "MicroClick" : "Space");
        var rowAfk = Ui.Row(12);
        rowAfk.Add(Ui.Field("Interval (seconds)", _numAntiAfkInterval), 1f);
        rowAfk.Add(Ui.Field("Action", _cmbAntiAfkAction), 1f);
        afk.Content.Controls.Add(rowAfk);

        var watch = AddCard(page, "Watchdogs", "Optional checks that detect stuck or offline clients and trigger auto-rejoin when it is enabled.");
        Ui.ConfigureCheck(_chkPresence); _chkPresence.Checked = _s.PresenceWatchdogEnabled;
        watch.Content.Controls.Add(_chkPresence);
        watch.Content.Controls.Add(Ui.Help("Every ~45 seconds checks Roblox presence for accounts with a user ID. Offline for 3 checks marks the account as ghosted; auto-rejoin runs if enabled."));
        Ui.ConfigureCheck(_chkFreeze); _chkFreeze.Checked = _s.FreezeWatchdogEnabled;
        Range(_numFreezeChecks, 2, 20, _s.FreezeThresholdChecks);
        var rowWatch = Ui.Row(12);
        rowWatch.Add(_chkFreeze, 1.4f);
        rowWatch.Add(Ui.Field("Hung checks before restart", _numFreezeChecks), 1f);
        watch.Content.Controls.Add(rowWatch);

        var tap = AddCard(page, "Auto Tap configuration", "P2: high ban risk. F6 toggles Auto Tap on every in-game window using posted mouse clicks at the configured position. Macros, Input Clone and Anti-AFK may violate Roblox rules; keep them off for valuable accounts.");
        Pick(_cmbTapButton, new object[] { "Left", "Right" },
            _s.AutoTapButton.Equals("Right", StringComparison.OrdinalIgnoreCase) ? "Right" : "Left");
        Range(_numTapInterval, 10, 60000, _s.AutoTapIntervalMs);
        Range(_numTapJitter, 0, 90, _s.AutoTapJitterPercent);
        Range(_numTapHold, 0, 5000, _s.AutoTapHoldMs);
        Range(_numTapX, 0, 100, _s.AutoTapXPercent);
        Range(_numTapY, 0, 100, _s.AutoTapYPercent);
        var rowTap1 = Ui.Row(12);
        rowTap1.Add(Ui.Field("Button", _cmbTapButton), 1f);
        rowTap1.Add(Ui.Field("Interval (ms)", _numTapInterval), 1f);
        rowTap1.Add(Ui.Field("Jitter %", _numTapJitter), 1f);
        rowTap1.Add(Ui.Field("Hold (ms)", _numTapHold), 1f);
        tap.Content.Controls.Add(rowTap1);
        var rowTap2 = Ui.Row(12);
        rowTap2.Add(Ui.Field("X % of client", _numTapX), 1f);
        rowTap2.Add(Ui.Field("Y % of client", _numTapY), 1f);
        tap.Content.Controls.Add(rowTap2);

        return page;
    }

    // ------------------------------------------------------------------ Integrations

    private StackPanel BuildIntegrationsPage()
    {
        var page = Ui.Stack(14);

        var discord = AddCard(page, "Discord", "Opt-in webhook notifications for disconnect, rejoin and process exit events.");
        Ui.ConfigureCheck(_chkDiscord); _chkDiscord.Checked = _s.DiscordEnabled;
        discord.Content.Controls.Add(_chkDiscord);
        Ui.ConfigureInput(_txtDiscord, mono: true);
        _txtDiscord.UseSystemPasswordChar = true;
        _txtDiscord.Text = SafeUnprotect(_s.DiscordWebhookProtected);
        _txtDiscord.PlaceholderText = "https://discord.com/api/webhooks/...";
        discord.Content.Controls.Add(Ui.Field("Discord webhook URL", _txtDiscord,
            "Requires a discord.com or discordapp.com webhook URL. Stored DPAPI-encrypted in settings.json."));

        var telegram = AddCard(page, "Telegram", "Optional Telegram bot notifications.");
        Ui.ConfigureCheck(_chkTelegram); _chkTelegram.Checked = _s.TelegramEnabled;
        telegram.Content.Controls.Add(_chkTelegram);
        Ui.ConfigureInput(_txtTelegramToken, mono: true);
        _txtTelegramToken.UseSystemPasswordChar = true;
        _txtTelegramToken.Text = SafeUnprotect(_s.TelegramTokenProtected);
        _txtTelegramToken.PlaceholderText = "Bot token";
        Ui.ConfigureInput(_txtTelegramChat, mono: true);
        _txtTelegramChat.Text = _s.TelegramChatId;
        _txtTelegramChat.PlaceholderText = "Chat ID";
        var rowTg = Ui.Row(12);
        rowTg.Add(Ui.Field("Telegram bot token", _txtTelegramToken), 2f);
        rowTg.Add(Ui.Field("Chat ID", _txtTelegramChat), 1f);
        telegram.Content.Controls.Add(rowTg);

        var notify = AddCard(page, "Notify on", "Notifications are sanitized: they contain the slot, account label and reason only. Cookies and private server links are never included.");
        Ui.ConfigureCheck(_chkNotifyDisconnect); _chkNotifyDisconnect.Checked = _s.NotifyOnDisconnect;
        Ui.ConfigureCheck(_chkNotifyRejoin); _chkNotifyRejoin.Checked = _s.NotifyOnRejoin;
        Ui.ConfigureCheck(_chkNotifyExit); _chkNotifyExit.Checked = _s.NotifyOnExit;
        var rowNotify = Ui.Row(12);
        rowNotify.Add(_chkNotifyDisconnect, 1f);
        rowNotify.Add(_chkNotifyRejoin, 1f);
        rowNotify.Add(_chkNotifyExit, 1f);
        notify.Content.Controls.Add(rowNotify);

        Info(_lblNotifyInfo, "");
        var btnTest = Ui.Button("Send test notification", primary: true);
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
            SetNotifyInfo("Sending test notification...", Roles.Muted);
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
        notify.Content.Controls.Add(Ui.ButtonFlow(btnTest));
        notify.Content.Controls.Add(_lblNotifyInfo);

        return page;
    }

    private void SetNotifyInfo(string text, string role)
    {
        _lblNotifyInfo.Text = text;
        _lblNotifyInfo.ForeColor = role == Roles.Ok ? Theme.Current.Ok
            : role == Roles.Error ? Theme.Current.Error
            : role == Roles.Warn ? Theme.Current.Warn
            : Theme.Current.Muted;
    }

    // ------------------------------------------------------------------ Performance & OS

    private StackPanel BuildPerformancePage()
    {
        var page = Ui.Stack(14);

        // Hardware & quick actions
        var qa = AddCard(page, "Hardware & quick actions",
            "Run a hardware scan for CPU / GPU / VRAM / DXGI details, bottleneck and per-profile safe-slot estimates. Quick actions act on running instances or stale Roblox files.");
        Info(_lblHardware, "Run a hardware scan to see CPU, hybrid P/E cores, GPU/VRAM (DXGI), RAM, pagefile, disk free, bottleneck and per-profile safe-slot estimates.");
        Info(_lblPerfInfo, "");
        var btnHardware = Ui.Button("Scan hardware", primary: true);
        var btnTrim = Ui.Button("Trim all now");
        var btnDeep = Ui.Button("Deep RAM sweep");
        var btnCache = Ui.Button("Flush cache");
        var btnClean = Ui.Button("Clean old logs (7d)");
        var btnEco = Ui.Button("EcoQoS now");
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
        qa.Content.Controls.Add(Ui.ButtonFlow(btnHardware, btnTrim, btnDeep, btnCache, btnClean, btnEco));
        qa.Content.Controls.Add(_lblHardware);
        qa.Content.Controls.Add(_lblPerfInfo);

        // CPU, thermal & launch waves
        var cpu = AddCard(page, "CPU ceiling, E-core pinning, Thermal Guard & launch waves",
            "Optional limits for CPU usage, heat and launch bursts. All of these are best effort and never inject into the client.");
        Pick(_cmbCpuMode, new object[] { "Off", "PerAccount", "Total" },
            new[] { "Off", "PerAccount", "Total" }.FirstOrDefault(m => m.Equals(_s.CpuLimitMode, StringComparison.OrdinalIgnoreCase)) ?? "Off");
        Range(_numCpuPercent, 1, 100, _s.CpuLimitPercent);
        var rowCpu1 = Ui.Row(12);
        rowCpu1.Add(Ui.Field("CPU ceiling mode", _cmbCpuMode), 1f);
        rowCpu1.Add(Ui.Field("CPU % (3-100)", _numCpuPercent), 1f);
        cpu.Content.Controls.Add(rowCpu1);

        Ui.ConfigureCheck(_chkECore); _chkECore.Checked = _s.ECorePin;
        Ui.ConfigureCheck(_chkBackgroundCore); _chkBackgroundCore.Checked = _s.BackgroundCorePin;
        var rowCpu2 = Ui.Row(12);
        rowCpu2.Add(_chkECore, 1f);
        rowCpu2.Add(_chkBackgroundCore, 1f);
        cpu.Content.Controls.Add(rowCpu2);

        Ui.ConfigureCheck(_chkThermalGuard); _chkThermalGuard.Checked = _s.ThermalGuardEnabled;
        Range(_numThermalCpu, 10, 100, _s.ThermalCpuThresholdPercent);
        Range(_numThermalTemp, 30, 110, _s.ThermalTempThresholdC);
        var rowCpu3 = Ui.Row(12);
        rowCpu3.Add(_chkThermalGuard, 1f);
        rowCpu3.Add(Ui.Field("CPU load >= %", _numThermalCpu), 1f);
        rowCpu3.Add(Ui.Field("Temp >= C", _numThermalTemp), 1f);
        cpu.Content.Controls.Add(rowCpu3);

        Ui.ConfigureCheck(_chkCoolMode); _chkCoolMode.Checked = _s.CoolModeEnabled;
        Ui.ConfigureCheck(_chkStaggered); _chkStaggered.Checked = _s.StaggeredLaunchEnabled;
        Range(_numStaggerMs, 0, 60000, _s.StaggerDelayMs);
        var rowCpu4 = Ui.Row(12);
        rowCpu4.Add(_chkCoolMode, 1.2f);
        rowCpu4.Add(_chkStaggered, 1.2f);
        rowCpu4.Add(Ui.Field("Delay ms", _numStaggerMs), 1f);
        cpu.Content.Controls.Add(rowCpu4);

        Ui.ConfigureCheck(_chkScreenOffLaunch); _chkScreenOffLaunch.Checked = _s.ScreenOffOnLaunch;
        cpu.Content.Controls.Add(_chkScreenOffLaunch);
        cpu.Content.Controls.Add(Ui.Help("Job Object caps are hard ceilings (best effort). E-Core pinning only applies when a hybrid P/E CPU is detected. Thermal Guard applies EcoQoS + Idle priority and caps CPU at 30% while hot; Cool Mode keeps stronger throttling active. Screen-off hides windows; it is not a render kill switch."));

        // Memory
        var mem = AddCard(page, "Memory sweep, Safety Brake & priority",
            "Periodic working-set trims and a brake that reacts to low free RAM or an oversized process.");
        Ui.ConfigureCheck(_chkMemorySweep); _chkMemorySweep.Checked = _s.MemorySweepEnabled;
        Range(_numSweepSeconds, 5, 3600, _s.MemorySweepIntervalSeconds);
        var rowMem1 = Ui.Row(12);
        rowMem1.Add(_chkMemorySweep, 1.6f);
        rowMem1.Add(Ui.Field("Sweep every (seconds)", _numSweepSeconds), 1f);
        mem.Content.Controls.Add(rowMem1);

        Ui.ConfigureCheck(_chkMemoryBrake); _chkMemoryBrake.Checked = _s.MemorySafetyBrakeEnabled;
        Range(_numBrakeFree, 128, 65536, _s.MemoryBrakeFreeMb);
        Range(_numBrakeProcess, 256, 65536, _s.MemoryBrakeProcessMb);
        var rowMem2 = Ui.Row(12);
        rowMem2.Add(_chkMemoryBrake, 1.3f);
        rowMem2.Add(Ui.Field("Free RAM below (MB)", _numBrakeFree), 1f);
        rowMem2.Add(Ui.Field("Process above (MB)", _numBrakeProcess), 1f);
        mem.Content.Controls.Add(rowMem2);

        Pick(_cmbMemoryPriority, new object[] { "Normal", "Low", "VeryLow" },
            new[] { "Normal", "Low", "VeryLow" }.FirstOrDefault(m => m.Equals(_s.MemoryPriority, StringComparison.OrdinalIgnoreCase)) ?? "Normal");
        Ui.ConfigureCheck(_chkKernelStandby); _chkKernelStandby.Checked = _s.KernelStandbySweepEnabled;
        var rowMem3 = Ui.Row(12);
        rowMem3.Add(Ui.Field("Memory priority", _cmbMemoryPriority), 1f);
        rowMem3.Add(_chkKernelStandby, 1.6f);
        mem.Content.Controls.Add(rowMem3);
        mem.Content.Controls.Add(Ui.Help("Memory sweep trims working sets every N seconds. The safety brake trims, applies EcoQoS and VeryLow memory priority when free RAM drops below the threshold or a process exceeds the per-process ceiling, restoring the chosen priority after 30 seconds. A trim can re-fault pages later."));

        // Auto-trim & efficiency
        var trim = AddCard(page, "Auto-trim & efficiency");
        Ui.ConfigureCheck(_chkAutoTrim); _chkAutoTrim.Checked = _s.AutoTrimRam;
        Range(_numTrimInterval, 15, 3600, _s.AutoTrimIntervalSeconds);
        var rowTrim = Ui.Row(12);
        rowTrim.Add(_chkAutoTrim, 1.6f);
        rowTrim.Add(Ui.Field("Interval (seconds)", _numTrimInterval), 1f);
        trim.Content.Controls.Add(rowTrim);
        Ui.ConfigureCheck(_chkEfficiency); _chkEfficiency.Checked = _s.EfficiencyMode;
        trim.Content.Controls.Add(_chkEfficiency);

        // Default proxy
        var proxyCard = AddCard(page, "Default proxy (optional; per-account overrides win)");
        Ui.ConfigureInput(_txtProxy, mono: true);
        _txtProxy.UseSystemPasswordChar = true;
        _txtProxy.Text = SafeUnprotect(_s.DefaultProxyProtected);
        _txtProxy.PlaceholderText = "ip:port or http://user:pass@host:port";
        Ui.ConfigureCheck(_chkShowProxy);
        _chkShowProxy.Checked = false;
        _chkShowProxy.CheckedChanged += (_, _) => _txtProxy.UseSystemPasswordChar = !_chkShowProxy.Checked;
        var rowProxy = Ui.Row(10);
        rowProxy.Add(Ui.Field("Proxy", _txtProxy), 1f);
        rowProxy.AddFixed(Ui.FieldAction(_chkShowProxy), 84);
        proxyCard.Content.Controls.Add(rowProxy);
        proxyCard.Content.Controls.Add(Ui.Help(
            "ip:port, ip:port:user:pass or http://user:pass@host:port. Stored DPAPI-encrypted. Used for Roblox API calls " +
            "(cookie check, private-server resolution, Server Radar, presence watchdog). Roblox game traffic does not read " +
            "this setting; use a Windows/VPN proxy if you need per-game proxying."));

        // Windows admin helpers (collapsed by default)
        var osAdv = Ui.Disclosure("Windows admin helpers (GPU preference, pagefile, standby, page combining)", expanded: false);
        Pick(_cmbGpuPref, new object[] { OsTweaks.GpuPrefAutoLabel, OsTweaks.GpuPrefDgpuLabel, OsTweaks.GpuPrefIgpuLabel },
            OsTweaks.NormalizeGpuPreference(_s.GpuPreference) switch
            {
                "HighPerformance" => (object)OsTweaks.GpuPrefDgpuLabel,
                "PowerSaving" => OsTweaks.GpuPrefIgpuLabel,
                _ => OsTweaks.GpuPrefAutoLabel,
            });
        var btnGpu = Ui.Button("Apply GPU pref", height: 30);
        btnGpu.Click += (_, _) =>
        {
            var folder = _txtFolder.Text.Trim();
            var exe = Path.Combine(folder.Length > 0 ? folder : _s.ClientFolder, "RobloxPlayerBeta.exe");
            var pref = _cmbGpuPref.SelectedIndex == 1 ? "HighPerformance" : _cmbGpuPref.SelectedIndex == 2 ? "PowerSaving" : "Auto";
            var (_, detail) = OsTweaks.SetGpuPreference(exe, pref);
            _lblPerfInfoOs.Text = detail;
        };
        var rowGpu = Ui.Row(10);
        rowGpu.Add(Ui.Field("GPU preference (HKCU)", _cmbGpuPref), 1f);
        rowGpu.AddFixed(Ui.FieldAction(btnGpu), 132);
        osAdv.Content.Controls.Add(rowGpu);

        var btnPageExpand = Ui.Button("Expand pagefile");
        var btnPageRestore = Ui.Button("Restore pagefile");
        var btnStandby = Ui.Button("Kernel standby sweep");
        var btnCombine = Ui.Button("Toggle page combining");
        var btnPerf = Ui.Button("Windows performance options...");
        var btnAdv = Ui.Button("Advanced system (pagefile)...");
        btnPageExpand.Click += (_, _) =>
        {
            if (MessageBox.Show(this,
                    "Expand the Windows pagefile to a recommended size (initial = half RAM, max = 1.5x RAM, clamped 4-64 GB)? " +
                    "The original PagingFiles value is backed up and can be restored. Requires administrator elevation and a restart. Continue?",
                    "Pagefile", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfoOs.Text = "Applying pagefile change (elevation may prompt)...";
            Application.DoEvents();
            var (_, detail) = PagefileTools.ApplyExpanded();
            _lblPerfInfoOs.Text = detail;
        };
        btnPageRestore.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Restore the original Windows pagefile configuration from backup (or Windows system-managed)? " +
                                      "Requires administrator elevation and a restart. Continue?",
                    "Pagefile", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfoOs.Text = "Restoring pagefile (elevation may prompt)...";
            Application.DoEvents();
            var (_, detail) = PagefileTools.Restore();
            _lblPerfInfoOs.Text = detail;
        };
        btnStandby.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Purge the Windows standby/modified memory lists now? Requires administrator elevation. Continue?",
                    "Kernel standby sweep", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfoOs.Text = "Running kernel standby sweep (elevation may prompt)...";
            Application.DoEvents();
            var (_, detail) = OsTweaks.IsAdministrator()
                ? MemoryTools.PurgeStandbyList(alsoEmptyWorkingSets: true)
                : OsTweaks.RunElevatedHelper(PagefileTools.StandbySweepArg);
            _lblPerfInfoOs.Text = detail;
        };
        btnCombine.Click += (_, _) =>
        {
            bool? current = PagefileTools.GetPageCombining();
            bool enable = current != true;
            if (MessageBox.Show(this, $"{(enable ? "Enable" : "Disable")} kernel page combining (EnablePageCombining in HKLM)? " +
                                      "Requires administrator elevation and a restart. Continue?",
                    "Page combining", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _lblPerfInfoOs.Text = "Updating page combining (elevation may prompt)...";
            Application.DoEvents();
            var (_, detail) = PagefileTools.EnablePageCombining(enable);
            _lblPerfInfoOs.Text = detail;
        };
        btnPerf.Click += (_, _) =>
        {
            bool ok = OsTweaks.OpenPerformanceOptions();
            _lblPerfInfoOs.Text = ok
                ? "Opened Windows Performance Options (visual effects / advanced)."
                : "Could not open Windows Performance Options.";
        };
        btnAdv.Click += (_, _) =>
        {
            bool admin = OsTweaks.IsAdministrator();
            bool ok = OsTweaks.OpenAdvancedSystemProperties();
            _lblPerfInfoOs.Text = (ok
                ? "Opened System Properties (Advanced). Pagefile changes require administrator rights."
                : "Could not open System Properties.") + (admin ? " Running as administrator." : " Not running as administrator.");
        };
        osAdv.Content.Controls.Add(Ui.ButtonFlow(btnPageExpand, btnPageRestore, btnStandby, btnCombine, btnPerf, btnAdv));
        osAdv.Content.Controls.Add(Ui.Help("OS tweaks are optional and best effort. EcoQoS and GPU preference are per-user; pagefile, standby sweep and page combining require admin (UAC prompt)."));

        Info(_lblPerfInfoOs, "");
        osAdv.Content.Controls.Add(_lblPerfInfoOs);
        page.Controls.Add(osAdv);

        page.Controls.Add(Ui.Notice(NoticeKind.Info, "Safety boundaries",
            "No FPS unlockers, no unlisted Fast Flags and no injection. Lowered FPS caps, game quality and mute are written to GlobalBasicSettings_13.xml with a one-time backup. RAM trim calls EmptyWorkingSet (composition can re-fault pages). Job Objects enforce CPU ceilings; pagefile, standby and page-combining changes need administrator rights and a restart."));

        return page;
    }

    // ------------------------------------------------------------------ Play Hub

    private StackPanel BuildPlayHubPage()
    {
        var page = Ui.Stack(14);

        var launcher = AddCard(page, "Custom launcher",
            "Leave this empty to use the slot junction of RobloxPlayerBeta.exe in the client folder (recommended, keeps the client folder untouched). A custom launcher (Bloxstrap / Fishstrap / Voidstrap / your own exe) is user-supplied and started as [exe] -app [launch URI]; the app does not download, bundle or verify third-party launchers.");
        Ui.ConfigureInput(_txtClientExe, mono: true);
        _txtClientExe.Text = _s.ClientExecutable;
        _txtClientExe.PlaceholderText = "Optional: path to a launcher executable";
        var browseExe = Ui.Button("Browse exe...", height: 30);
        browseExe.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog { Filter = "Executable (*.exe)|*.exe", Title = "Pick a launcher executable" };
            if (ofd.ShowDialog(this) == DialogResult.OK) _txtClientExe.Text = ofd.FileName;
        };
        var resetExe = Ui.Button("Standard", height: 30);
        resetExe.Click += (_, _) => _txtClientExe.Text = "";
        var rowExe = Ui.Row(10);
        rowExe.Add(Ui.Field("Custom client launcher executable (optional)", _txtClientExe), 1f);
        rowExe.AddFixed(Ui.FieldAction(browseExe), 112);
        rowExe.AddFixed(Ui.FieldAction(resetExe), 88);
        launcher.Content.Controls.Add(rowExe);

        var wave = AddCard(page, "Wave launching",
            "Wave launching splits accounts into batches of Wave size. Accounts in a batch start one after another, then GLua Multi waits Wave delay before the next batch.");
        Range(_numWaveSize, 1, 50, _s.WaveSize);
        Range(_numWaveDelay, 0, 120, _s.WaveDelaySeconds);
        var rowWave = Ui.Row(12);
        rowWave.Add(Ui.Field("Wave size (instances per batch)", _numWaveSize), 1f);
        rowWave.Add(Ui.Field("Wave delay / launch cooldown (seconds)", _numWaveDelay), 1f);
        wave.Content.Controls.Add(rowWave);
        wave.Content.Controls.Add(Ui.Help(
            "Play Hub adds Place/URL, Job ID, Join Friend and multi-link private-server splitting (Balanced round-robin, Max per server, One per line), favorites and URL resolution. " +
            "Bulk cookie import reads one cookie per line (.txt); tags, notes and squads are edited in the account dialog. " +
            "Refreshing accounts re-validates cookies; Clean expired removes accounts whose last check failed."));

        return page;
    }

    // ------------------------------------------------------------------ settings logic

    private void ApplyProfileToControls(PerformanceProfile p)
    {
        _cmbProfile.SelectedItem = p.Name;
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
        RefreshProfileCards(p.Name);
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

    private static string SafeUnprotect(string? value)
    {
        try { return Dpapi.Unprotect(value ?? ""); } catch { return ""; }
    }

    private static string ProtectOrEmpty(string? raw)
    {
        var s = (raw ?? "").Trim();
        return s.Length == 0 ? "" : Dpapi.Protect(s);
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
