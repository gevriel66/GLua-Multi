using System.Text;
using GLuaMulti.Core;
using GLuaMulti.Models;

namespace GLuaMulti.UI;

public enum PlayHubMode
{
    PlaceOrUrl,
    JobId,
    JoinFriend,
    PrivateServers,
}

/// <summary>Play Hub: target input, join modes, private-server split, favorites, squad account picker and wave launch.</summary>
public sealed class PlayHubDialog : Form
{
    private readonly IReadOnlyList<Account> _accounts;
    private readonly Func<Account, string> _proxyFor;
    private readonly List<FavoritePlace> _favorites;
    private readonly List<Account> _listedAccounts = new();

    private readonly ComboBox _cmbMode = new();
    private readonly TextBox _txtTarget = new() { Multiline = true, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _txtJobId = new();
    private readonly TextBox _txtFriend = new();
    private readonly ComboBox _cmbSplit = new();
    private readonly NumericUpDown _numMaxPerServer = new();
    private readonly ListBox _lstFavorites = new();
    private readonly CheckedListBox _clAccounts = new() { CheckOnClick = true };
    private readonly ComboBox _cmbSquad = new();
    private readonly WrapLabel _lblSelected = new() { Tag = Roles.Muted };
    private readonly WrapLabel _lblInfo = new() { Tag = Roles.Muted };
    private readonly NumericUpDown _numWave = new();
    private readonly NumericUpDown _numDelay = new();

    private long _resolvedPlaceId;
    private string _resolvedName = "";
    private string _resolvedCreator = "";

    public PlayHubMode Mode { get; private set; }
    public string TargetText => _txtTarget.Text.Trim();
    public string JobId => _txtJobId.Text.Trim();
    public string FriendUserId => _txtFriend.Text.Trim();
    public string SplitMode => _cmbSplit.SelectedItem as string ?? LaunchPlanner.SplitBalanced;
    public int MaxPerServer => (int)_numMaxPerServer.Value;
    public int WaveSize => (int)_numWave.Value;
    public int WaveDelaySeconds => (int)_numDelay.Value;
    public List<Account> SelectedAccounts { get; } = new();
    public List<FavoritePlace> Favorites => _favorites;
    public string ResolvedInfo => _resolvedPlaceId > 0
        ? $"{(_resolvedName.Length > 0 ? _resolvedName : "Place " + _resolvedPlaceId)}" +
          (_resolvedCreator.Length > 0 ? $" - by {_resolvedCreator}" : "") + $" (place {_resolvedPlaceId})"
        : "";

    public PlayHubDialog(IReadOnlyList<Account> accounts, IReadOnlyList<FavoritePlace> favorites,
        Func<Account, string> proxyFor, AppSettings settings)
    {
        _accounts = accounts;
        _proxyFor = proxyFor;
        _favorites = favorites.Select(f => new FavoritePlace { PlaceId = f.PlaceId, Name = f.Name, Creator = f.Creator }).ToList();

        Text = "Play Hub";
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Branding.Apply(this);
        ClientSize = new Size(980, 780);
        MinimumSize = new Size(840, 620);
        ShowInTaskbar = false;

        Ui.ConfigureInput(_cmbMode);
        _cmbMode.Items.AddRange(new object[]
        {
            "Place / URL / share link (auto)",
            "Job ID (specific server)",
            "Join friend",
            "Private servers (multi-link split)",
        });
        _cmbMode.SelectedIndex = 0;
        _cmbMode.SelectedIndexChanged += (_, _) => UpdateModeFields();

        Ui.ConfigureInput(_txtTarget, multiline: true, minHeight: 96);
        _txtTarget.PlaceholderText = "920587237, https://www.roblox.com/games/920587237/... or one share link per line";

        Ui.ConfigureInput(_txtJobId);
        _txtJobId.PlaceholderText = "Job ID or placeId|jobId";
        Ui.ConfigureInput(_txtFriend);
        _txtFriend.PlaceholderText = "Numeric user ID";

        Ui.ConfigureInput(_cmbSplit);
        _cmbSplit.Items.AddRange(LaunchPlanner.SplitModes.Cast<object>().ToArray());
        _cmbSplit.SelectedItem = LaunchPlanner.SplitBalanced;

        Ui.ConfigureInput(_numMaxPerServer);
        _numMaxPerServer.Minimum = 1;
        _numMaxPerServer.Maximum = 100;
        _numMaxPerServer.Value = Math.Clamp(settings.MaxSlots, 1, 100);

        Ui.ConfigureInput(_numWave);
        _numWave.Minimum = 1;
        _numWave.Maximum = 50;
        _numWave.Value = Math.Clamp(settings.WaveSize, 1, 50);

        Ui.ConfigureInput(_numDelay);
        _numDelay.Minimum = 0;
        _numDelay.Maximum = 120;
        _numDelay.Value = Math.Clamp(settings.WaveDelaySeconds, 0, 120);

        _lstFavorites.IntegralHeight = false;
        _lstFavorites.Font = Theme.UI(9f);
        _clAccounts.IntegralHeight = false;
        _clAccounts.Font = Theme.UI(9f);
        _lblInfo.Text = "";

        var stack = Ui.Stack(14);

        // target card
        var targetCard = Ui.Card(10);
        targetCard.Dock = DockStyle.None;
        targetCard.Margin = Padding.Empty;

        targetCard.Content.Controls.Add(Ui.Field("Join mode", _cmbMode));

        var targetCol = Ui.Stack(4);
        targetCol.Controls.Add(Ui.Help("Target - place ID, roblox.com/games/... URL, share link, or one private server link per line"));
        targetCol.Controls.Add(new FixedHost(_txtTarget, 98));
        targetCard.Content.Controls.Add(targetCol);

        var btnResolve = Ui.Button("Resolve info", height: 30);
        btnResolve.Click += async (_, _) => await ResolveInfoAsync();
        var infoRow = Ui.Row(10);
        infoRow.AddAuto(btnResolve);
        infoRow.Add(_lblInfo, 1f);
        targetCard.Content.Controls.Add(infoRow);

        var rowTargets = Ui.Row(12);
        rowTargets.Add(Ui.Field("Job ID", _txtJobId), 1f);
        rowTargets.Add(Ui.Field("Friend user ID", _txtFriend), 1f);
        targetCard.Content.Controls.Add(rowTargets);

        var rowSplit = Ui.Row(12);
        rowSplit.Add(Ui.Field("Split mode", _cmbSplit), 1f);
        rowSplit.Add(Ui.Field("Max per server", _numMaxPerServer), 1f);
        targetCard.Content.Controls.Add(rowSplit);

        // favorites card
        var favCard = Ui.Card(10);
        favCard.Dock = DockStyle.None;
        favCard.Margin = Padding.Empty;
        favCard.Content.Controls.Add(Ui.Heading("Favorite places"));
        favCard.Content.Controls.Add(new FixedHost(_lstFavorites, 196));
        var btnUseFav = Ui.Button("Use selected", height: 28);
        var btnRemoveFav = Ui.Button("Remove", danger: true, height: 28);
        var btnAddFav = Ui.Button("Add current", height: 28);
        btnUseFav.Click += (_, _) =>
        {
            var idx = _lstFavorites.SelectedIndex;
            if (idx < 0 || idx >= _favorites.Count) return;
            var fav = _favorites[idx];
            _txtTarget.Text = fav.PlaceId.ToString();
            _resolvedPlaceId = fav.PlaceId;
            _resolvedName = fav.Name;
            _resolvedCreator = fav.Creator;
            ShowInfo(ResolvedInfo, Roles.Ok);
        };
        btnRemoveFav.Click += (_, _) =>
        {
            var idx = _lstFavorites.SelectedIndex;
            if (idx < 0 || idx >= _favorites.Count) return;
            _favorites.RemoveAt(idx);
            RefreshFavorites();
        };
        btnAddFav.Click += async (_, _) =>
        {
            if (_resolvedPlaceId <= 0) await ResolveInfoAsync();
            if (_resolvedPlaceId <= 0) return;
            AddFavorite(_resolvedPlaceId);
        };
        favCard.Content.Controls.Add(Ui.ButtonFlow(btnUseFav, btnRemoveFav, btnAddFav));
        favCard.Content.Controls.Add(Ui.Help("Use selected fills the place ID. Add current resolves and saves name/creator."));

        var topRow = Ui.Row(12);
        topRow.Add(targetCard, 1f);
        topRow.AddFixed(favCard, 320);
        stack.Controls.Add(topRow);

        // accounts card
        var accountsCard = Ui.Card(10);
        accountsCard.Content.Controls.Add(Ui.Heading("Accounts to launch"));

        _clAccounts.CheckOnClick = true;
        _clAccounts.ItemCheck += (_, _) =>
        {
            if (_clAccounts.IsHandleCreated && !_clAccounts.IsDisposed)
                BeginInvoke(new Action(UpdateSelectedSummary));
        };

        var btnAll = Ui.Button("Select all", height: 28);
        var btnNone = Ui.Button("None", height: 28);
        var btnSquad = Ui.Button("Check squad", height: 28);
        btnAll.Click += (_, _) => SetAllChecked(true);
        btnNone.Click += (_, _) => SetAllChecked(false);
        btnSquad.Click += (_, _) =>
        {
            var squad = _cmbSquad.SelectedIndex > 0 ? _cmbSquad.SelectedItem as string ?? "" : "";
            for (int i = 0; i < _listedAccounts.Count; i++)
            {
                var a = _listedAccounts[i];
                bool match = squad.Length == 0 ||
                             string.Equals((a.Squad ?? "").Trim(), squad, StringComparison.OrdinalIgnoreCase);
                if (match) _clAccounts.SetItemChecked(i, true);
            }
            UpdateSelectedSummary();
        };

        Ui.ConfigureInput(_cmbSquad);
        _cmbSquad.Items.Add("(all squads)");
        foreach (var sq in LaunchPlanner.DistinctSquads(_accounts)) _cmbSquad.Items.Add(sq);
        _cmbSquad.SelectedIndex = 0;

        var side = Ui.Stack(8);
        var selectFlow = Ui.Flow(6);
        foreach (var b in new Control[] { btnAll, btnNone, btnSquad })
        {
            b.Margin = Padding.Empty;
            selectFlow.Controls.Add(b);
        }
        side.Controls.Add(selectFlow);
        side.Controls.Add(Ui.Field("Squad filter", _cmbSquad));
        side.Controls.Add(_lblSelected);

        var acctRow = Ui.Row(12);
        acctRow.Add(new FixedHost(_clAccounts, 232), 1f);
        acctRow.AddFixed(side, 236);
        accountsCard.Content.Controls.Add(acctRow);
        accountsCard.Content.Controls.Add(Ui.Help("Checked accounts launch in order; accounts already running are skipped."));
        stack.Controls.Add(accountsCard);

        // waves card
        var waveCard = Ui.Card(10);
        var waveRow = Ui.Row(12);
        waveRow.AddFixed(Ui.Field("Wave size", _numWave), 170);
        waveRow.AddFixed(Ui.Field("Wave delay (sec)", _numDelay), 170);
        waveRow.Add(Ui.Help("Accounts launch in waves of Wave size with Wave delay between waves. " +
                            "For private-server split: Balanced = round-robin, Max per server = fill each up to the cap, One per line = account i gets link i."), 1f);
        waveCard.Content.Controls.Add(waveRow);
        stack.Controls.Add(waveCard);

        var body = Ui.ScrollHost(stack, new Padding(22, 18, 22, 20), Roles.Window);

        var btnLaunch = Ui.Button("Launch", primary: true, height: 32);
        btnLaunch.MinimumSize = new Size(110, 32);
        btnLaunch.Click += (_, _) => TryAccept();
        var btnCancel = Ui.Button("Cancel", height: 32);
        btnCancel.MinimumSize = new Size(96, 32);
        btnCancel.DialogResult = DialogResult.Cancel;
        var footer = Ui.Footer(null, btnCancel, btnLaunch);
        footer.Dock = DockStyle.Fill;
        AcceptButton = btnLaunch;
        CancelButton = btnCancel;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Tag = Roles.Window,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
        root.Controls.Add(body, 0, 0);
        root.Controls.Add(footer, 0, 1);
        Controls.Add(root);
        Theme.Apply(this);

        LoadAccounts();
        RefreshFavorites();
        UpdateModeFields();
    }

    private void LoadAccounts()
    {
        _listedAccounts.Clear();
        _clAccounts.Items.Clear();
        foreach (var a in _accounts.OrderBy(a => a.Label, StringComparer.OrdinalIgnoreCase))
        {
            _listedAccounts.Add(a);
            var text = a.Label;
            if (!string.IsNullOrWhiteSpace(a.Squad)) text += $"  [{a.Squad.Trim()}]";
            if (!string.IsNullOrWhiteSpace(a.Tag)) text += $"  #{a.Tag.Trim()}";
            if (a.UserId > 0) text += $"  (id {a.UserId})";
            _clAccounts.Items.Add(text, true);
        }
        for (int i = 0; i < _listedAccounts.Count; i++)
        {
            var status = _listedAccounts[i].LastStatus;
            if (status != null && status.StartsWith("Invalid", StringComparison.OrdinalIgnoreCase))
                _clAccounts.SetItemChecked(i, false);
        }
        UpdateSelectedSummary();
    }

    private void UpdateSelectedSummary()
    {
        int n = 0;
        var squads = new List<string>();
        for (int i = 0; i < _listedAccounts.Count; i++)
        {
            if (!_clAccounts.GetItemChecked(i)) continue;
            n++;
            var sq = (_listedAccounts[i].Squad ?? "").Trim();
            if (sq.Length > 0 && !squads.Contains(sq, StringComparer.OrdinalIgnoreCase)) squads.Add(sq);
        }
        _lblSelected.Text = $"{n} account(s) checked." +
                            (squads.Count > 0 ? "\nSquads: " + string.Join(", ", squads) : "") +
                            "\nAccounts already running are skipped.";
    }

    private void SetAllChecked(bool value)
    {
        for (int i = 0; i < _listedAccounts.Count; i++) _clAccounts.SetItemChecked(i, value);
        UpdateSelectedSummary();
    }

    private void RefreshFavorites()
    {
        _lstFavorites.Items.Clear();
        foreach (var f in _favorites)
            _lstFavorites.Items.Add(f.Name.Length > 0 ? $"{f.Name} - {f.PlaceId}" : f.PlaceId.ToString());
    }

    private void AddFavorite(long placeId)
    {
        if (placeId <= 0) return;
        var existing = _favorites.FirstOrDefault(f => f.PlaceId == placeId);
        if (existing != null)
        {
            if (_resolvedName.Length > 0) existing.Name = _resolvedName;
            if (_resolvedCreator.Length > 0) existing.Creator = _resolvedCreator;
        }
        else
        {
            _favorites.Add(new FavoritePlace
            {
                PlaceId = placeId,
                Name = _resolvedName.Length > 0 ? _resolvedName : $"Place {placeId}",
                Creator = _resolvedCreator,
            });
        }
        RefreshFavorites();
        ShowInfo($"Favorite saved: place {placeId}.", Roles.Ok);
    }

    private void ShowInfo(string text, string role)
    {
        _lblInfo.Text = text;
        _lblInfo.ForeColor = role == Roles.Ok ? Theme.Current.Ok : role == Roles.Error ? Theme.Current.Error : Theme.Current.Muted;
    }

    private void UpdateModeFields()
    {
        Mode = _cmbMode.SelectedIndex switch
        {
            1 => PlayHubMode.JobId,
            2 => PlayHubMode.JoinFriend,
            3 => PlayHubMode.PrivateServers,
            _ => PlayHubMode.PlaceOrUrl,
        };
        _txtJobId.Enabled = Mode == PlayHubMode.JobId;
        _txtFriend.Enabled = Mode == PlayHubMode.JoinFriend;
        _cmbSplit.Enabled = Mode == PlayHubMode.PrivateServers;
        _numMaxPerServer.Enabled = Mode == PlayHubMode.PrivateServers;
    }

    private Account? FirstUsableAccount(out int index)
    {
        for (int i = 0; i < _listedAccounts.Count; i++)
            if (_clAccounts.GetItemChecked(i)) { index = i; return _listedAccounts[i]; }
        index = _listedAccounts.Count > 0 ? 0 : -1;
        return index >= 0 ? _listedAccounts[index] : null;
    }

    private async Task ResolveInfoAsync()
    {
        var first = TargetText.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
        if (string.IsNullOrEmpty(first))
        {
            ShowInfo("Enter a target first.", Roles.Warn);
            return;
        }
        var acc = FirstUsableAccount(out _);
        if (Mode == PlayHubMode.PlaceOrUrl || Mode == PlayHubMode.PrivateServers)
        {
            var parsed = LaunchPlanner.ParseTargetInput(first);
            if (parsed.PrivateServerLink == null && parsed.PlaceId.HasValue)
            {
                // Numeric or URL place: resolve its info below via RobloxApi.
            }
        }
        ShowInfo("Resolving…", Roles.Muted);
        try
        {
            var proxy = acc != null ? _proxyFor(acc) : "";
            var info = await RobloxApi.ResolvePlaceAsync(first, acc?.Cookie ?? "", proxy);
            _resolvedPlaceId = info.PlaceId;
            _resolvedName = info.Name;
            _resolvedCreator = info.Creator;
            ShowInfo(ResolvedInfo, Roles.Ok);
        }
        catch (Exception ex)
        {
            _resolvedPlaceId = 0;
            ShowInfo(ex.Message, Roles.Error);
        }
    }

    private void TryAccept()
    {
        SelectedAccounts.Clear();
        for (int i = 0; i < _listedAccounts.Count; i++)
            if (_clAccounts.GetItemChecked(i)) SelectedAccounts.Add(_listedAccounts[i]);
        if (SelectedAccounts.Count == 0)
        {
            MessageBox.Show(this, "Check at least one account to launch.", "Play Hub",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var target = TargetText;
        if (target.Length == 0)
        {
            MessageBox.Show(this, "Enter a place ID, URL, share link or private server link.", "Play Hub",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        switch (Mode)
        {
            case PlayHubMode.JobId:
            {
                var parsed = LaunchPlanner.ParseTargetInput(target.Split('\n')[0].Trim());
                var job = !string.IsNullOrEmpty(parsed.JobId) ? parsed.JobId : JobId;
                if (!parsed.PlaceId.HasValue || parsed.PlaceId.Value <= 0)
                {
                    MessageBox.Show(this, "Job ID mode needs a place ID or place URL as the target.", "Play Hub",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (string.IsNullOrWhiteSpace(job))
                {
                    MessageBox.Show(this, "Enter the Job ID (or use placeId|jobId syntax).", "Play Hub",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                break;
            }
            case PlayHubMode.JoinFriend:
            {
                var friend = FriendUserId;
                if (friend.Length == 0)
                {
                    var parsed = LaunchPlanner.ParseTargetInput(target.Trim());
                    friend = parsed.FollowUserId ?? "";
                }
                if (!long.TryParse(friend, out var uid) || uid <= 0)
                {
                    MessageBox.Show(this, "Enter a valid numeric friend user ID.", "Play Hub",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                break;
            }
            case PlayHubMode.PrivateServers:
            {
                var links = target.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                if (links.Count == 0)
                {
                    MessageBox.Show(this, "Enter at least one private server link (one per line).", "Play Hub",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                break;
            }
            default:
            {
                var lines = target.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                if (lines.Count == 0)
                {
                    MessageBox.Show(this, "Enter a place ID, URL or share link.", "Play Hub",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (lines.Count == 1)
                {
                    var parsed = LaunchPlanner.ParseTargetInput(lines[0]);
                    if (!parsed.PlaceId.HasValue && parsed.PrivateServerLink == null)
                    {
                        MessageBox.Show(this, "That target could not be parsed as a place ID, URL or share link.", "Play Hub",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
                break;
            }
        }

        DialogResult = DialogResult.OK;
        Close();
    }
}

/// <summary>Server Radar: lists public servers for a place, sorts by lowest ping and can rotate accounts across them.</summary>
public sealed class ServerRadarDialog : Form
{
    private readonly IReadOnlyList<Account> _accounts;
    private readonly InstanceManager _manager;
    private readonly AppSettings _settings;

    private readonly TextBox _txtPlace = new();
    private readonly ComboBox _cmbAccount = new();
    private readonly NumericUpDown _numPing = new();
    private readonly CheckBox _chkLowOnly = new() { AutoSize = true, Text = "Only servers at or below ping threshold" };
    private readonly ListView _lv = new();
    private readonly WrapLabel _lblStatus = new() { Tag = Roles.Muted };
    private readonly Button _btnFetch = Ui.Button("Fetch servers", primary: true, height: 30);
    private readonly Button _btnJoin = Ui.Button("Join selected", height: 30);
    private readonly Button _btnRotate = Ui.Button("Rotate accounts", height: 30);

    private List<ServerInfo> _servers = new();
    private long _placeId;

    public ServerRadarDialog(IReadOnlyList<Account> accounts, InstanceManager manager, AppSettings settings)
    {
        _accounts = accounts;
        _manager = manager;
        _settings = settings;

        Text = "Server Radar";
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Branding.Apply(this);
        ClientSize = new Size(940, 720);
        MinimumSize = new Size(760, 560);
        ShowInTaskbar = false;

        Ui.ConfigureInput(_txtPlace);
        _txtPlace.PlaceholderText = "Place ID or roblox.com/games/... URL";
        Ui.ConfigureInput(_cmbAccount);
        _cmbAccount.Items.Clear();
        foreach (var a in accounts) _cmbAccount.Items.Add(a.Label);
        if (_cmbAccount.Items.Count > 0) _cmbAccount.SelectedIndex = 0;
        Ui.ConfigureInput(_numPing);
        _numPing.Minimum = 20;
        _numPing.Maximum = 1000;
        _numPing.Value = 150;
        Ui.ConfigureCheck(_chkLowOnly);
        _chkLowOnly.AutoSize = true;
        _chkLowOnly.Checked = true;

        _btnFetch.Click += async (_, _) => await FetchAsync();
        _btnJoin.Click += async (_, _) => await JoinSelectedAsync();
        _btnRotate.Click += async (_, _) => await RotateAsync();

        _lv.View = View.Details;
        _lv.FullRowSelect = true;
        _lv.HideSelection = false;
        _lv.GridLines = false;
        _lv.MultiSelect = false;
        _lv.Columns.Add("Job ID / Server", 330);
        _lv.Columns.Add("Players", 100);
        _lv.Columns.Add("Ping (ms)", 100);
        _lv.Columns.Add("FPS", 80);
        _lv.Columns.Add("Region guess", 100);

        var stack = Ui.Stack(14);

        var targetCard = Ui.Card(10);
        withTargetRow(targetCard);
        targetCard.Content.Controls.Add(Ui.Notice(NoticeKind.Info, "Best-effort data",
            "Server list comes from Roblox's public servers endpoint (needs a valid cookie). " +
            "Ping/region fields are whatever Roblox reports; low ping is best-effort. Rotation skips accounts already running."));
        stack.Controls.Add(targetCard);

        var listCard = Ui.Card(10);
        var listHead = Ui.Row(8);
        listHead.Add(Ui.Heading("Public servers"), 1f);
        listHead.AddAuto(_btnJoin);
        listHead.AddAuto(_btnRotate);
        listCard.Content.Controls.Add(listHead);
        listCard.Content.Controls.Add(new FixedHost(_lv, 320));
        listCard.Content.Controls.Add(_lblStatus);
        stack.Controls.Add(listCard);

        var body = Ui.ScrollHost(stack, new Padding(22, 18, 22, 20), Roles.Window);

        var btnClose = Ui.Button("Close", height: 32);
        btnClose.MinimumSize = new Size(96, 32);
        btnClose.DialogResult = DialogResult.Cancel;
        var footer = Ui.Footer(null, btnClose);
        footer.Dock = DockStyle.Fill;
        CancelButton = btnClose;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Tag = Roles.Window,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
        root.Controls.Add(body, 0, 0);
        root.Controls.Add(footer, 0, 1);
        Controls.Add(root);
        Theme.Apply(this);

        void withTargetRow(CardPanel card)
        {
            var row = Ui.Row(12);
            row.Add(Ui.Field("Place ID / URL", _txtPlace), 1f);
            row.Add(Ui.Field("Account (uses cookie + proxy)", _cmbAccount), 1f);
            row.Add(Ui.Field("Low ping <= (ms)", _numPing), 1f);
            card.Content.Controls.Add(row);

            var actionRow = Ui.Row(12);
            actionRow.AddAuto(_btnFetch);
            actionRow.AddAuto(_chkLowOnly);
            card.Content.Controls.Add(actionRow);
        }
    }

    private Account? SelectedAccount() =>
        _cmbAccount.SelectedIndex >= 0 && _cmbAccount.SelectedIndex < _accounts.Count
            ? _accounts[_cmbAccount.SelectedIndex] : null;

    private List<ServerInfo> FilteredServers()
    {
        if (!_chkLowOnly.Checked) return _servers;
        int threshold = (int)_numPing.Value;
        var low = _servers.Where(s => s.Ping.HasValue && s.Ping.Value <= threshold).ToList();
        return low.Count > 0 ? low : _servers;
    }

    private async Task FetchAsync()
    {
        var acc = SelectedAccount();
        if (acc == null)
        {
            _lblStatus.Text = "Add/select an account first.";
            return;
        }
        var parsed = LaunchPlanner.ParseTargetInput(_txtPlace.Text.Trim());
        if (!parsed.PlaceId.HasValue || parsed.PlaceId.Value <= 0)
        {
            _lblStatus.Text = "Enter a valid place ID or URL.";
            return;
        }
        _placeId = parsed.PlaceId.Value;
        _btnFetch.Enabled = false;
        _lblStatus.Text = "Fetching server list…";
        try
        {
            var proxy = _manager.EffectiveProxy(acc);
            var list = await RobloxApi.GetServersAsync(_placeId, acc.Cookie, proxy);
            list = list.OrderBy(s => s.Ping ?? int.MaxValue).ThenByDescending(s => s.Playing).ToList();
            _servers = list;
            int threshold = (int)_numPing.Value;
            int lowCount = list.Count(s => s.Ping.HasValue && s.Ping.Value <= threshold);
            _lblStatus.Text = $"Fetched {list.Count} public server(s); {lowCount} at or below {threshold} ms.";
            RebuildList();
        }
        catch (Exception ex)
        {
            _servers = new List<ServerInfo>();
            RebuildList();
            _lblStatus.Text = ex.Message;
        }
        finally
        {
            _btnFetch.Enabled = true;
        }
    }

    private void RebuildList()
    {
        _lv.BeginUpdate();
        _lv.Items.Clear();
        foreach (var s in FilteredServers())
        {
            var it = new ListViewItem(s.Id) { Tag = s };
            it.SubItems.Add($"{s.Playing}/{s.MaxPlayers}");
            it.SubItems.Add(s.Ping.HasValue ? s.Ping.Value.ToString() : "-");
            it.SubItems.Add(s.Fps.HasValue ? s.Fps.Value.ToString() : "-");
            it.SubItems.Add(s.Ping.HasValue ? (s.Ping.Value <= (int)_numPing.Value ? "low ping" : "high ping") : "-");
            _lv.Items.Add(it);
        }
        _lv.EndUpdate();
    }

    private async Task JoinSelectedAsync()
    {
        var acc = SelectedAccount();
        if (acc == null || _placeId <= 0 || _lv.SelectedItems.Count == 0)
        {
            _lblStatus.Text = "Fetch servers, select a row, and select an account first.";
            return;
        }
        if (_manager.ActiveSlotForAccount(acc.Id).HasValue)
        {
            _lblStatus.Text = $"{acc.Label} is already running.";
            return;
        }
        if (_lv.SelectedItems[0].Tag is not ServerInfo server) return;
        _btnJoin.Enabled = false;
        try
        {
            _lblStatus.Text = $"Launching {acc.Label} into server {server.Id}…";
            var inst = await _manager.LaunchAsync(acc, _placeId, jobId: server.Id);
            if (inst != null)
            {
                acc.LastUsedUtc = DateTime.UtcNow;
                _lblStatus.Text = $"{acc.Label} launched into slot {inst.Slot} (server {server.Id}).";
            }
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Launch failed: " + ex.Message;
        }
        finally
        {
            _btnJoin.Enabled = true;
        }
    }

    private async Task RotateAsync()
    {
        if (_placeId <= 0 || _servers.Count == 0)
        {
            _lblStatus.Text = "Fetch servers first.";
            return;
        }
        var servers = FilteredServers();
        if (servers.Count == 0)
        {
            _lblStatus.Text = "No servers match the filter.";
            return;
        }
        var eligible = _accounts.Where(a => !_manager.ActiveSlotForAccount(a.Id).HasValue).ToList();
        if (eligible.Count == 0)
        {
            _lblStatus.Text = "All accounts are already running.";
            return;
        }

        _btnRotate.Enabled = false;
        _btnJoin.Enabled = false;
        int launched = 0, failed = 0;
        try
        {
            var waves = LaunchPlanner.BuildWaves(eligible, Math.Max(1, _settings.WaveSize));
            int serverIdx = 0;
            for (int w = 0; w < waves.Count; w++)
            {
                foreach (var acc in waves[w])
                {
                    var server = servers[serverIdx % servers.Count];
                    serverIdx++;
                    try
                    {
                        _lblStatus.Text = $"Rotating {acc.Label} → server {server.Id} (slot)…";
                        var inst = await _manager.LaunchAsync(acc, _placeId, jobId: server.Id);
                        if (inst != null)
                        {
                            launched++;
                            acc.LastUsedUtc = DateTime.UtcNow;
                        }
                        else failed++;
                    }
                    catch
                    {
                        failed++;
                    }
                }
                if (w < waves.Count - 1 && _settings.WaveDelaySeconds > 0)
                    await Task.Delay(_settings.WaveDelaySeconds * 1000);
            }
            _lblStatus.Text = $"Rotation done: {launched} launched, {failed} failed, across {servers.Count} server(s).";
        }
        finally
        {
            _btnRotate.Enabled = true;
            _btnJoin.Enabled = true;
        }
    }
}

/// <summary>Macro list: play, delete, and append pixel-trigger (WaitColor) steps.</summary>
public sealed class MacrosDialog : Form
{
    private readonly List<MacroDefinition> _macros;
    private readonly Action<MacroDefinition> _onPlay;
    private readonly ListBox _list = new();
    private readonly WrapLabel _lblDetail = new() { Tag = Roles.Muted };

    public MacrosDialog(List<MacroDefinition> macros, Action<MacroDefinition> onPlay)
    {
        _macros = macros;
        _onPlay = onPlay;

        Text = "Macros";
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Branding.Apply(this);
        ClientSize = new Size(820, 640);
        MinimumSize = new Size(720, 560);
        ShowInTaskbar = false;

        _list.IntegralHeight = false;
        _list.Font = Theme.UI(9f);
        _list.SelectedIndexChanged += (_, _) => UpdateDetail();

        var btnPlay = Ui.Button("Play selected", primary: true, height: 30);
        var btnPixel = Ui.Button("Add pixel trigger...", height: 30);
        var btnDelete = Ui.Button("Delete", danger: true, height: 30);
        var btnClose = Ui.Button("Close", height: 32);
        btnClose.MinimumSize = new Size(96, 32);
        btnClose.DialogResult = DialogResult.Cancel;

        btnPlay.Click += (_, _) =>
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _macros.Count) return;
            _onPlay(_macros[_list.SelectedIndex]);
        };
        btnDelete.Click += (_, _) =>
        {
            if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _macros.Count) return;
            var m = _macros[_list.SelectedIndex];
            if (MessageBox.Show(this, $"Delete macro '{m.Name}'?", "Macros",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _macros.Remove(m);
            Storage.SaveMacros(_macros);
            RefreshList();
        };
        btnPixel.Click += (_, _) => AddPixelTrigger();

        var stack = Ui.Stack(14);

        var listCard = Ui.Card(10);
        listCard.Content.Controls.Add(Ui.Heading("Saved macros"));
        var listRow = Ui.Row(12);
        listRow.Add(new FixedHost(_list, 300), 1f);
        var side = Ui.Stack(8);
        foreach (var b in new[] { btnPlay, btnPixel, btnDelete })
        {
            b.MinimumSize = new Size(190, 30);
            side.Controls.Add(b);
        }
        listRow.AddFixed(side, 190);
        listCard.Content.Controls.Add(listRow);
        stack.Controls.Add(listCard);

        _lblDetail.Text = "Recording: press F9 while a Roblox window is focused to start/stop. Playback: F10. " +
                          "Macros post keys/clicks to all in-game windows; pixel triggers poll an absolute screen pixel.";
        var detailCard = Ui.Card(8);
        detailCard.Content.Controls.Add(Ui.Heading("Selected macro"));
        detailCard.Content.Controls.Add(_lblDetail);
        stack.Controls.Add(detailCard);

        stack.Controls.Add(Ui.Notice(NoticeKind.Warn, "High ban risk",
            "Macro automation carries a high ban risk and is disabled unless you start recording/playback. " +
            "F6 Auto Tap, F8 Input Clone, F9 Record, F10 Play (toggle)."));

        var body = Ui.ScrollHost(stack, new Padding(22, 18, 22, 20), Roles.Window);
        var footer = Ui.Footer(new Label { Text = "F9 record / F10 play toggle. Macros never start on their own." }, btnClose);
        footer.Dock = DockStyle.Fill;
        CancelButton = btnClose;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Tag = Roles.Window,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
        root.Controls.Add(body, 0, 0);
        root.Controls.Add(footer, 0, 1);
        Controls.Add(root);
        Theme.Apply(this);
        RefreshList();
    }

    private void RefreshList()
    {
        int idx = _list.SelectedIndex;
        _list.Items.Clear();
        foreach (var m in _macros) _list.Items.Add($"{m.Name} ({m.Steps.Count} steps)");
        if (_list.Items.Count > 0) _list.SelectedIndex = Math.Clamp(idx, 0, _list.Items.Count - 1);
        UpdateDetail();
    }

    private void UpdateDetail()
    {
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _macros.Count)
        {
            _lblDetail.Text = "No macro selected.";
            return;
        }
        var m = _macros[_list.SelectedIndex];
        var types = m.Steps.GroupBy(s => s.Type).Select(g => $"{g.Key}×{g.Count()}");
        _lblDetail.Text = $"{m.Name}\n{m.Steps.Count} step(s): {string.Join(", ", types)}\nUpdated {m.UpdatedUtc.ToLocalTime():yyyy-MM-dd HH:mm}";
    }

    private void AddPixelTrigger()
    {
        if (_list.SelectedIndex < 0 || _list.SelectedIndex >= _macros.Count) return;
        var raw = PromptDialog.Ask(this, "Add pixel trigger",
            "Format: screenX,screenY,RRGGBB[,tolerance[,timeoutMs[,delayMs]]]", "");
        if (raw == null) return;
        var parts = raw.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length < 3 ||
            !int.TryParse(parts[0], out int x) || !int.TryParse(parts[1], out int y))
        {
            MessageBox.Show(this, "Expected screenX,screenY,RRGGBB[,tolerance[,timeoutMs[,delayMs]]].",
                "Macros", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var hex = parts[2].TrimStart('#');
        if (!int.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out int color))
        {
            MessageBox.Show(this, "Color must be 6 hex digits (RRGGBB).", "Macros",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        int tolerance = parts.Length > 3 && int.TryParse(parts[3], out var t) ? Math.Clamp(t, 0, 255) : 12;
        int timeout = parts.Length > 4 && int.TryParse(parts[4], out var to) ? Math.Clamp(to, 100, 600000) : 15000;
        int delay = parts.Length > 5 && int.TryParse(parts[5], out var d) ? Math.Clamp(d, 0, 600000) : 0;
        var macro = _macros[_list.SelectedIndex];
        macro.Steps.Add(new MacroStep
        {
            DelayMs = delay,
            Type = "WaitColor",
            ScreenX = x,
            ScreenY = y,
            Color = color,
            Tolerance = tolerance,
            TimeoutMs = timeout,
        });
        macro.UpdatedUtc = DateTime.UtcNow;
        Storage.SaveMacros(_macros);
        RefreshList();
    }
}

/// <summary>Built-in guidebook: quick start, feature map, hotkeys, limitations and safety notes.</summary>
public sealed class GuideDialog : Form
{
    public GuideDialog()
    {
        Text = "Guide & Safety";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = false;
        ClientSize = new Size(940, 760);
        MinimumSize = new Size(760, 560);
        ShowInTaskbar = false;
        Branding.Apply(this);

        var header = new Panel { Dock = DockStyle.Fill, Tag = Roles.Header, Padding = new Padding(22, 12, 22, 12) };
        var headerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var logo = Branding.CreateLogo(38);
        var pic = new PictureBox
        {
            Image = logo,
            Size = new Size(38, 38),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Tag = Roles.Transparent,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 12, 0),
        };
        pic.Disposed += (_, _) => logo?.Dispose();

        var titles = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        titles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        titles.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titles.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        titles.Controls.Add(new Label
        {
            Text = "Guide & Safety",
            AutoSize = true,
            Font = Theme.UI(13f, bold: true),
            Tag = Roles.OnHeader,
            Margin = Padding.Empty,
        }, 0, 0);
        titles.Controls.Add(new Label
        {
            Text = "What each tool, hotkey and safety limit does. Automation stays off until you enable it.",
            AutoSize = true,
            Font = Theme.UI(8.5f),
            Tag = Roles.OnHeaderMuted,
            Margin = new Padding(0, 2, 0, 0),
        }, 0, 1);

        headerGrid.Controls.Add(pic, 0, 0);
        headerGrid.Controls.Add(titles, 1, 0);
        header.Controls.Add(headerGrid);

        var box = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Font = Theme.UI(9.25f),
            Text = GuideText,
            DetectUrls = false,
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            Tag = Roles.Surface,
        };
        var body = new Panel { Dock = DockStyle.Fill, Tag = Roles.Window, Padding = new Padding(20, 16, 20, 12) };
        var card = new CardBox
        {
            Dock = DockStyle.Fill,
            SurfaceRole = Roles.Surface,
            CornerRadius = 5,
            Padding = new Padding(14, 12, 14, 12),
        };
        card.Controls.Add(box);
        body.Controls.Add(card);

        var btnClose = Ui.Button("Close", height: 32);
        btnClose.MinimumSize = new Size(96, 32);
        btnClose.DialogResult = DialogResult.OK;
        var footer = Ui.Footer(
            new Label { Text = "Use at your own risk. Multi-client use and automation can violate Roblox rules and get accounts banned." },
            btnClose);
        footer.Dock = DockStyle.Fill;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Tag = Roles.Window,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(body, 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);
        AcceptButton = btnClose;
        CancelButton = btnClose;
        Theme.Apply(this);
    }

    private const string GuideText =
        "GLUA MULTI - GUIDE & SAFETY\n" +
        "================================\n\n" +
        "1. FIRST START\n" +
        "  Not shown once a client folder and at least one account are ready; Skip for now hides it until needed again.\n" +
        "- Pick the client folder containing RobloxPlayerBeta.exe (the folder is untouched unless you explicitly enable\n" +
        "  Smooth Plastic, which moves heavy textures into a local .gluamulti-smooth-plastic backup and restores them).\n" +
        "- Each running slot gets a directory junction under %LOCALAPPDATA%\\GLuaMulti\\slots\\slotN that points back to the\n" +
        "  client folder, so the exe name stays RobloxPlayerBeta.exe.\n" +
        "- Accounts are stored in %APPDATA%\\GLuaMulti\\accounts.json; cookies are DPAPI-encrypted for your Windows user.\n" +
        "  Never share accounts.json or exported vault passwords.\n\n" +
        "2. ACCOUNTS & COOKIES\n" +
        "- Add/Edit: optional default place, private server link, squad, tag, note, per-account proxy, preferred slot,\n" +
        "  priority override and graphics preset override.\n" +
        "- Import cookies (.txt): one cookie per line (optionally username----cookie, tab/space separated, or a browser dump\n" +
        "  where the cookie is the last token). Each cookie is validated and deduplicated by user ID.\n" +
        "- Refresh all: re-validates every cookie through Roblox using the account/default proxy.\n" +
        "- Clean expired: removes accounts whose last validation failed (401/captcha/etc.).\n" +
        "- Bulk export/import: Tools -> Export/Import encrypted vault (PBKDF2-SHA256 + AES-256-GCM, password protected).\n\n" +
        "3. PLAY HUB (batch launching)\n" +
        "- Place/URL/share link (auto): numeric place ID, roblox.com/games/... URL, or private server share/invite link.\n" +
        "- Job ID: launch all selected accounts into one specific server (placeId|jobId syntax also works).\n" +
        "- Join Friend: follows a friend (needs the friend's numeric user ID; place comes from the target field or, if\n" +
        "  omitted, from the friend's presence using the first selected account's cookie).\n" +
        "- Private servers: paste one or more private server links (one per line) and distribute selected accounts:\n" +
        "    Balanced = round-robin across links.\n" +
        "    Max per server = fill each server up to the cap; extra accounts stay unassigned.\n" +
        "    One per line = account i gets link i; extra accounts stay unassigned.\n" +
        "- Favorites: resolve a target to see name/creator, then Add current; favorites are stored in settings.\n" +
        "- Squads: use the squad filter to check all accounts in a group.\n" +
        "- Waves: accounts launch in batches of Wave size, with Wave delay (seconds) between batches.\n" +
        "- Server Radar (Tools): lists public servers for a place sorted by lowest ping; filter by ping threshold,\n" +
        "  join one server or rotate all idle accounts across the lowest-ping servers.\n\n" +
        "4. GUARDS & AUTOMATION\n" +
        "- Auto-rejoin is error-code aware (disconnect log lines + process exit fallback). Non-retryable codes (account\n" +
        "  moderation/auth/update) stop auto-rejoin. Per-account max rejoins/hour and cooldown apply; manual Rejoin bypasses\n" +
        "  the rate limit and resets the attempt counter.\n" +
        "- Anti-AFK pulse (Space or MicroClick) posts input to in-game windows every N seconds.\n" +
        "- Presence watchdog checks Roblox presence for accounts with a user ID; offline for 3 checks marks ghosted and\n" +
        "  auto-rejoins if enabled. Freeze watchdog uses IsHungAppWindow/SendMessageTimeout after N checks.\n" +
        "- Scheduled auto-stop kills everything after N minutes; rolling restart recycles the oldest instance per interval.\n\n" +
        "5. WINDOW TOOLS & MULTI-VIEW\n" +
        "- Arrange menu: Auto/Grid/Cascade/Custom layouts can shrink Roblox windows below 816x638 (practical min 480x320);\n" +
        "  grids that still do not fit report overlap. Quick zoom (F7) uses a 640x360 compact corner.\n" +
        "- Instance right-click menu: Borderless, Ghost / turn off screen, Turn off/restore ALL screens, Quick zoom,\n" +
        "  Turbo compact (320x180), Micro Stamp (240x150), Hide/show taskbar, Move to next monitor, Trim RAM, Focus,\n" +
        "  Rejoin, Kill. Restore all window tweaks from Tools or the tray menu.\n" +
        "- Multi-View (Tools): a grid of live DWM thumbnails with per-window actions. Double-click a tile to focus.\n\n" +
        "6. PERFORMANCE & OS TWEAKS\n" +
        "- Boost menu / Performance profile selects Default Visuals, Balanced 30 FPS, Silent Multi-Run, Feather Texture or\n" +
        "  Zero-GPU Stealth. Profiles only set documented, explicit settings (FPS caps are lowered caps only; no unlocker).\n" +
        "- Graphics presets write ONLY Roblox-allowlisted Fast Flags to ClientAppSettings.json. Lowered FPS cap, game\n" +
        "  quality and mute (MasterVolume/MasterVolumeStudio) are written to GlobalBasicSettings_13.xml with backups.\n" +
        "- Smooth Plastic moves heavy .png/.dds textures to .gluamulti-smooth-plastic (keeps brdfLUT.dds, wangIndex.dds\n" +
        "  and ui) and restores them when turned off.\n" +
        "- CPU ceiling uses Windows Job Objects (per-account or shared total) with a hard percent cap. E-Core pinning and\n" +
        "  background core pin only act on detected hybrid P/E CPUs. Thermal Guard applies EcoQoS + Idle priority and caps\n" +
        "  CPU while hot; Cool Mode keeps stronger throttling active. Staggered wave launch spaces out new launches.\n" +
        "- Memory tools: manual/auto RAM trim (EmptyWorkingSet), memory sweep every N seconds, Memory Safety Brake under\n" +
        "  low RAM or per-process pressure, memory priority, cache/log cleanup and optional elevated kernel standby sweep.\n" +
        "  A memory sweep / trim can re-fault pages later; the brake restores priority after pressure clears.\n" +
        "- Hardware scan shows CPU, hybrid P/E cores, GPU/VRAM (DXGI), RAM, pagefile, disk free, bottleneck and per-profile\n" +
        "  safe-slot estimates.\n" +
        "- OS helpers: GPU preference (Auto / dGPU / iGPU) writes HKCU after confirmation or Save. Pagefile expand/restore\n" +
        "  (with pagefile_backup.json), kernel standby sweep and page combining toggle request administrator elevation (UAC)\n" +
        "  and a Windows restart where noted. Pagefile and performance dialogs are also available from Windows.\n\n" +
        "7. INTEGRATIONS & VAULT\n" +
        "- Discord webhook / Telegram bot are opt-in; secrets are DPAPI-encrypted. Notifications contain only slot, label\n" +
        "  and reason - never cookies or private server links. Use 'Send test notification' in Settings.\n" +
        "- Proxy: per-account or global default used for all Roblox API calls (cookie checks, link resolution, Server Radar,\n" +
        "  presence). Roblox game traffic does not use this setting - use Windows/VPN proxying for game traffic.\n\n" +
        "8. HOTKEYS (toggle in Settings, global while the app runs)\n" +
        "- F6: Auto Tap on all in-game windows (configure button/interval/jitter/position in Settings > Guard & automation).\n" +
        "- F7: Quick zoom for the focused Roblox window (or selected instance row) - 640x360 compact corner.\n" +
        "- F8: Input Clone (keys pressed in the focused Roblox window are posted to the other active windows).\n" +
        "- F9: Start/stop macro recording (recorded relative to the focused Roblox window).\n" +
        "- F10: Play the last macro / stop playback. Macros support pixel-trigger (WaitColor) steps via Tools -> Macros.\n" +
        "  If the target is a selected instance row, playback goes there; otherwise it goes to all in-game windows.\n\n" +
        "9. SAFETY & KNOWN LIMITATIONS\n" +
        "- Multi-client use, anti-AFK, auto-rejoin, Auto Tap, Input Clone, macros and proxy use can violate Roblox rules.\n" +
        "  Ban risk is real; keep automation off for valuable accounts.\n" +
        "- No cookie stealing, no injection, no HWID/license/anti-tamper, no auto-update, no free-form fast flags.\n" +
        "- Diagnostics copied from Settings never include cookies or private server links.\n" +
        "- Login/join flows depend on Roblox web endpoints which can change; disconnect patterns are heuristic.\n" +
        "- Custom launcher executables are user-supplied; this app does not download or bundle third-party launchers.";
}
