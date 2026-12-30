using GLuaMulti.Core;
using GLuaMulti.Models;

namespace GLuaMulti.UI;

/// <summary>
/// Multi-View: a grid of live DWM thumbnails of every running Roblox window with per-window
/// actions (focus, borderless, ghost, quick zoom, trim RAM, kill). Thumbnails are read-only
/// DWM composites; nothing is injected into the client.
/// </summary>
public sealed class MultiViewForm : Form
{
    private readonly InstanceManager _manager;
    private readonly Panel _canvas = new() { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(14), Tag = Roles.Window };
    private readonly Label _lblStatus = new()
    {
        Dock = DockStyle.Fill,
        AutoSize = false,
        UseMnemonic = false,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(18, 0, 18, 0),
        Font = Theme.Mono(8f),
        Tag = Roles.OnHeaderMuted,
    };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly Dictionary<int, Tile> _tiles = new();
    private bool _closing;

    private sealed class Tile
    {
        public Panel Host = null!;
        public Panel Thumb = null!;
        public Label Caption = null!;
        public IntPtr ThumbId;
        public IntPtr Source;
        public int Slot;
    }

    public MultiViewForm(InstanceManager manager)
    {
        _manager = manager;

        Text = "Multi-View";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1080, 720);
        MinimumSize = new Size(640, 440);
        ShowInTaskbar = true;
        Branding.Apply(this);

        var header = new Panel { Dock = DockStyle.Fill, Tag = Roles.Header, Padding = new Padding(18, 8, 18, 8) };
        var headerGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Tag = Roles.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        headerGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var brand = new TableLayoutPanel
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
        brand.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        brand.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brand.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brand.Controls.Add(new Label
        {
            Text = "Multi-View",
            AutoSize = true,
            Font = Theme.UI(13f, semibold: true),
            Tag = Roles.OnHeader,
            Margin = Padding.Empty,
        }, 0, 0);
        brand.Controls.Add(new Label
        {
            Text = "Live window thumbnails - double-click a tile to focus, right-click for window actions.",
            AutoSize = true,
            Font = Theme.UI(8.5f),
            Tag = Roles.OnHeaderMuted,
            Margin = new Padding(0, 2, 0, 0),
        }, 0, 1);

        var readOnly = new Label
        {
            Text = "READ-ONLY DWM COMPOSITES",
            AutoSize = true,
            Font = Theme.Mono(7.5f, semibold: true),
            Tag = Roles.OnHeaderMuted,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty,
        };
        headerGrid.Controls.Add(brand, 0, 0);
        headerGrid.Controls.Add(readOnly, 1, 0);
        header.Controls.Add(headerGrid);

        var statusBar = new Panel { Dock = DockStyle.Fill, Tag = Roles.StatusBar };
        statusBar.Controls.Add(_lblStatus);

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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62f));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
        root.Controls.Add(header, 0, 0);
        root.Controls.Add(_canvas, 0, 1);
        root.Controls.Add(statusBar, 0, 2);
        Controls.Add(root);
        Theme.Apply(this);

        _canvas.Resize += (_, _) => LayoutTiles();
        _timer.Tick += (_, _) => Tick();
        Load += (_, _) => { Tick(); _timer.Start(); };
        FormClosing += (_, _) =>
        {
            _closing = true;
            _timer.Stop();
            foreach (var t in _tiles.Values) Unregister(t);
        };
    }

    private void Tick()
    {
        if (_closing) return;
        var snap = _manager.Snapshot()
            .Where(i => i.State != InstanceState.Exited)
            .OrderBy(i => i.Slot)
            .ToList();

        var slots = snap.Where(i => i.Hwnd != IntPtr.Zero).Select(i => i.Slot).ToHashSet();
        if (!slots.SetEquals(_tiles.Keys)) Rebuild(snap.Where(i => i.Hwnd != IntPtr.Zero).ToList());
        else
        {
            foreach (var inst in snap)
            {
                if (!_tiles.TryGetValue(inst.Slot, out var tile)) continue;
                UpdateCaption(tile, inst);
                if (tile.Source != inst.Hwnd || tile.ThumbId == IntPtr.Zero)
                {
                    Unregister(tile);
                    Register(tile, inst.Hwnd);
                }
            }
        }

        int n = _tiles.Count;
        _lblStatus.Text = n == 0
            ? "No open Roblox windows. Launch an account and this grid will fill automatically."
            : $"{n} live thumbnail(s) · {_manager.ActiveCount} active instance(s) · updates every second.";
    }

    private void Rebuild(List<LiveInstance> snap)
    {
        foreach (var t in _tiles.Values)
        {
            Unregister(t);
            _canvas.Controls.Remove(t.Host);
            t.Host.Dispose();
        }
        _tiles.Clear();

        foreach (var inst in snap) CreateTile(inst);
        LayoutTiles();
    }

    private void CreateTile(LiveInstance inst)
    {
        var host = new CardBox
        {
            SurfaceRole = Roles.Surface,
            CornerRadius = 5,
            Padding = new Padding(4, 4, 4, 4),
        };
        var thumb = new Panel { Dock = DockStyle.Fill, BackColor = Color.Black };
        var caption = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(4, 0, 0, 0),
            Font = Theme.Mono(8.25f, semibold: true),
            Tag = Roles.Secondary,
            ForeColor = Theme.Current.Secondary,
            BackColor = Color.Transparent,
        };
        host.Controls.Add(thumb);
        host.Controls.Add(caption);
        _canvas.Controls.Add(host);

        var tile = new Tile { Host = host, Thumb = thumb, Caption = caption, Slot = inst.Slot };
        _tiles[inst.Slot] = tile;

        UpdateCaption(tile, inst);
        Register(tile, inst.Hwnd);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Focus", null, (_, _) => FocusSlot(inst.Slot));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Toggle borderless", null, (_, _) => BorderlessSlot(inst.Slot));
        menu.Items.Add("Toggle ghost / turn off screen", null, (_, _) => GhostSlot(inst.Slot));
        menu.Items.Add("Quick zoom (640×360)", null, (_, _) => CompactSlot(inst.Slot));
        menu.Items.Add("Turbo compact (320×180)", null, (_, _) => TurboSlot(inst.Slot));
        menu.Items.Add("Micro Stamp (240×150)", null, (_, _) => MicroSlot(inst.Slot));
        menu.Items.Add("Trim RAM", null, (_, _) => TrimSlot(inst.Slot));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Kill", null, (_, _) => _manager.Kill(inst.Slot));
        Theme.StyleMenu(menu);
        host.ContextMenuStrip = menu;
        thumb.ContextMenuStrip = menu;
        caption.ContextMenuStrip = menu;
        host.DoubleClick += (_, _) => FocusSlot(inst.Slot);
        thumb.DoubleClick += (_, _) => FocusSlot(inst.Slot);
        caption.DoubleClick += (_, _) => FocusSlot(inst.Slot);
        thumb.Resize += (_, _) => ApplyProps(tile);
    }

    private static void UpdateCaption(Tile tile, LiveInstance inst)
    {
        var extra = inst.State == InstanceState.InGame ? "" : " · " + inst.State;
        tile.Caption.Text = $"Slot {inst.Slot} · {inst.Label}{extra}";
    }

    private static void Register(Tile tile, IntPtr source)
    {
        if (tile.ThumbId != IntPtr.Zero || source == IntPtr.Zero || !Native.IsWindow(source)) return;
        if (WindowTools.DwmRegisterThumbnail(tile.Thumb.Handle, source, out var id) == 0 && id != IntPtr.Zero)
        {
            tile.ThumbId = id;
            tile.Source = source;
            ApplyProps(tile);
        }
    }

    private static void Unregister(Tile tile)
    {
        if (tile.ThumbId == IntPtr.Zero) return;
        try { WindowTools.DwmUnregisterThumbnail(tile.ThumbId); } catch { /* best effort */ }
        tile.ThumbId = IntPtr.Zero;
        tile.Source = IntPtr.Zero;
    }

    private static void ApplyProps(Tile tile)
    {
        if (tile.ThumbId == IntPtr.Zero) return;
        var rc = tile.Thumb.ClientRectangle;
        var props = new WindowTools.DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = WindowTools.DWM_TNP_RECTDESTINATION | WindowTools.DWM_TNP_VISIBLE |
                      WindowTools.DWM_TNP_OPACITY | WindowTools.DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = new Native.RECT { Left = rc.Left, Top = rc.Top, Right = rc.Right, Bottom = rc.Bottom },
            opacity = 255,
            fVisible = true,
            fSourceClientAreaOnly = true,
        };
        try { WindowTools.DwmUpdateThumbnailProperties(tile.ThumbId, ref props); } catch { /* best effort */ }
    }

    private void LayoutTiles()
    {
        int n = _tiles.Count;
        if (n == 0) return;

        int availW = Math.Max(200, _canvas.ClientSize.Width - _canvas.Padding.Horizontal - 16);
        int availH = Math.Max(150, _canvas.ClientSize.Height - _canvas.Padding.Vertical - 16);
        int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(n)));
        while (cols > 1 && availW / cols < 280) cols--;
        int rows = (int)Math.Ceiling(n / (double)cols);
        int w = Math.Max(200, availW / cols);
        int h = Math.Max(140, availH / rows);

        int i = 0;
        foreach (var tile in _tiles.Values.OrderBy(t => t.Slot))
        {
            int r = i / cols, c = i % cols;
            tile.Host.Bounds = new Rectangle(
                _canvas.Padding.Left + c * w + 2,
                _canvas.Padding.Top + r * h + 2,
                Math.Max(120, w - 4),
                Math.Max(100, h - 4));
            i++;
        }
    }

    private IntPtr HwndFor(int slot) =>
        _manager.Snapshot().FirstOrDefault(i => i.Slot == slot && i.State != InstanceState.Exited)?.Hwnd ?? IntPtr.Zero;

    private void FocusSlot(int slot) => _manager.Focus(slot);

    private void BorderlessSlot(int slot)
    {
        var h = HwndFor(slot);
        if (h != IntPtr.Zero) WindowTools.ToggleBorderless(h);
    }

    private void GhostSlot(int slot)
    {
        var h = HwndFor(slot);
        if (h != IntPtr.Zero) WindowTools.SetGhost(h, !WindowTools.IsGhosted(h));
    }

    private void CompactSlot(int slot)
    {
        var h = HwndFor(slot);
        if (h != IntPtr.Zero) WindowTools.ToggleCompact(h, Screen.FromHandle(h).WorkingArea);
    }

    private void TurboSlot(int slot)
    {
        var h = HwndFor(slot);
        if (h != IntPtr.Zero) WindowTools.ToggleTurboCompact(h, Screen.FromHandle(h).WorkingArea);
    }

    private void MicroSlot(int slot)
    {
        var h = HwndFor(slot);
        if (h != IntPtr.Zero) WindowTools.ToggleMicroStamp(h, Screen.FromHandle(h).WorkingArea);
    }

    private void TrimSlot(int slot) => _manager.TrimSlot(slot);
}
