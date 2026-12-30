using System.ComponentModel;
using System.Drawing.Drawing2D;
using GLuaMulti.Core;

namespace GLuaMulti.UI;

/// <summary>Implemented by controls that report an auto-height from a proposed width.</summary>
public interface IAutoHeight
{
    int MeasureHeight(int width);
}

/// <summary>Implemented by custom-painted controls that need to repaint on theme changes.</summary>
public interface IThemedControl
{
    void OnThemeApplied();
}

public enum BadgeKind
{
    Neutral,
    Ok,
    Warn,
    Error,
    Accent,
}

public enum NoticeKind
{
    Info,
    Warn,
    Error,
    Ok,
}

/// <summary>Small design-system helpers used by the redesigned windows.</summary>
public static class Ui
{
    public static GraphicsPath RoundRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
        if (r <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }
        float d = r * 2f;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static StackPanel Stack(int spacing = 8, Padding? padding = null) => new()
    {
        Spacing = spacing,
        Padding = padding ?? Padding.Empty,
        Dock = DockStyle.Top,
    };

    public static Row Row(int spacing = 12) => new()
    {
        Spacing = spacing,
        Dock = DockStyle.Top,
    };

    public static WrapFlow Flow(int spacing = 8, bool horizontal = true)
    {
        var flow = new WrapFlow
        {
            WrapContents = horizontal,
            FlowDirection = horizontal ? FlowDirection.LeftToRight : FlowDirection.TopDown,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        flow.Spacing = spacing;
        return flow;
    }

    public static WrapFlow ButtonFlow(params Control[] items)
    {
        var flow = Flow(8);
        foreach (var c in items)
        {
            c.Margin = new Padding(0, 0, 8, 8);
            flow.Controls.Add(c);
        }
        return flow;
    }

    public static CardPanel Card(int spacing = 10)
    {
        var card = new CardPanel { Dock = DockStyle.Top };
        card.Content.Spacing = spacing;
        return card;
    }

    public static Label Label(string text, string? role = null, float size = 9.25f, bool semibold = false, bool bold = false)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = false,
            UseMnemonic = false,
            Font = Theme.UI(size, semibold, bold),
            Tag = role,
            Margin = Padding.Empty,
        };
        return label;
    }

    public static Label Title(string text, float size = 16f) => Label(text, Roles.Title, size, bold: true);

    public static Label Heading(string text, float size = 11f) => Label(text, Roles.Title, size, semibold: true);

    public static Label Muted(string text, float size = 8.75f) => Label(text, Roles.Muted, size);

    public static WrapLabel Wrap(string text, string? role = Roles.Muted, float size = 8.75f, bool semibold = false)
    {
        return new WrapLabel
        {
            Text = text,
            AutoSize = false,
            UseMnemonic = false,
            Font = Theme.UI(size, semibold),
            Tag = role,
            Margin = Padding.Empty,
        };
    }

    public static WrapLabel Help(string text) => Wrap(text, Roles.Muted, 8.5f);

    public static TextBox TextBox(string? text = null, string? placeholder = null, bool multiline = false,
        bool mono = false, int minHeight = 30)
    {
        var tb = new TextBox
        {
            Text = text ?? "",
            Multiline = multiline,
            ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
            PlaceholderText = placeholder ?? "",
            Font = mono ? Theme.Mono(8.75f) : Theme.UI(9.25f),
            MinimumSize = new Size(0, minHeight),
        };
        return tb;
    }

    public static void ConfigureInput(TextBox tb, bool multiline = false, bool mono = false, int minHeight = 30)
    {
        tb.Multiline = multiline;
        tb.ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None;
        tb.Font = mono ? Theme.Mono(8.75f) : Theme.UI(9.25f);
        tb.MinimumSize = new Size(0, minHeight);
    }

    public static void ConfigureInput(ComboBox cb)
    {
        cb.DropDownStyle = ComboBoxStyle.DropDownList;
        cb.FlatStyle = FlatStyle.Flat;
        cb.Font = Theme.UI(9.25f);
        cb.MinimumSize = new Size(0, 30);
    }

    public static void ConfigureInput(NumericUpDown n)
    {
        n.BorderStyle = BorderStyle.FixedSingle;
        n.Font = Theme.Mono(9f);
        n.MinimumSize = new Size(0, 30);
    }

    public static void ConfigureCheck(CheckBox chk, string? text = null)
    {
        if (text != null) chk.Text = text;
        chk.AutoSize = false;
        chk.UseMnemonic = false;
        chk.Font = Theme.UI(9.25f);
        chk.Cursor = Cursors.Hand;
        chk.MinimumSize = new Size(0, 24);
        chk.Margin = Padding.Empty;
    }

    public static Control Check(CheckBox chk, string? help = null, string? text = null)
    {
        ConfigureCheck(chk, text);
        if (string.IsNullOrEmpty(help)) return chk;
        var stack = Stack(2);
        stack.Controls.Add(chk);
        var hint = Help(help);
        hint.Padding = new Padding(20, 0, 0, 0);
        stack.Controls.Add(hint);
        return stack;
    }

    public static Button Button(string text, bool primary = false, bool danger = false, bool ghost = false, int height = 32)
    {
        return new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, height),
            Padding = new Padding(12, 0, 12, 0),
            Margin = Padding.Empty,
            Cursor = Cursors.Hand,
            Font = Theme.UI(9f, semibold: true),
            UseVisualStyleBackColor = false,
            FlatStyle = FlatStyle.Flat,
            Tag = primary ? Roles.AccentButton : danger ? Roles.DangerButton : ghost ? Roles.GhostButton : null,
        };
    }

    public static GlyphButton GlyphButton(string glyph, string text, bool primary = false, bool ghost = false,
        bool danger = false, bool small = false, int height = 0)
        => new(glyph, text, primary, ghost, danger, small, height);

    public static IconGlyphButton IconButton(string glyph, string tooltip, int size = 34)
    {
        var b = new IconGlyphButton
        {
            Text = glyph,
            AutoSize = false,
            Size = new Size(size, 32),
            MinimumSize = new Size(size, 32),
            Margin = Padding.Empty,
            Tag = Roles.IconButton,
        };
        var tip = new ToolTip();
        tip.SetToolTip(b, tooltip);
        b.Disposed += (_, _) => tip.Dispose();
        return b;
    }

    public static void ConfigureFieldLabel(Label label, float size = 8.5f)
    {
        label.AutoSize = false;
        label.UseMnemonic = false;
        label.Font = Theme.UI(size, semibold: true);
        label.Tag = Roles.Secondary;
    }

    public static Control Field(string label, Control input, string? help = null, float labelSize = 8.5f)
    {
        var col = Stack(4);
        var lbl = Label(label, Roles.Secondary, labelSize, semibold: true);
        col.Controls.Add(lbl);
        col.Controls.Add(input);
        if (!string.IsNullOrEmpty(help))
        {
            var hint = Help(help);
            hint.Padding = new Padding(0, 1, 0, 0);
            col.Controls.Add(hint);
        }
        return col;
    }

    public static StackPanel LabeledField(Label label, Control input, string? help = null)
    {
        ConfigureFieldLabel(label);
        var col = Stack(4);
        col.Controls.Add(label);
        col.Controls.Add(input);
        if (!string.IsNullOrEmpty(help)) col.Controls.Add(Help(help));
        return col;
    }

    /// <summary>Zero-width-ish spacer column that aligns a trailing button with inputs inside a <see cref="Row"/>.</summary>
    public static StackPanel FieldAction(Control control, float labelSize = 8.5f)
    {
        var col = Stack(4);
        col.Controls.Add(Label(" ", Roles.Transparent, labelSize, semibold: true));
        col.Controls.Add(control);
        return col;
    }

    public static Badge Badge(string text, BadgeKind kind = BadgeKind.Neutral) => new()
    {
        Text = text,
        Kind = kind,
    };

    public static NoticePanel Notice(NoticeKind kind, string title, string text)
    {
        var panel = new NoticePanel(kind);
        panel.Content.Controls.Add(Wrap(title, kind switch
        {
            NoticeKind.Warn => Roles.Warn,
            NoticeKind.Error => Roles.Error,
            NoticeKind.Ok => Roles.Ok,
            _ => Roles.Accent,
        }, 9f, semibold: true));
        panel.Content.Controls.Add(Wrap(text, Roles.Secondary, 8.5f));
        return panel;
    }

    public static Disclosure Disclosure(string title, bool expanded = false) => new(title, expanded);

    public static Panel ScrollHost(StackPanel stack, Padding padding, string backgroundRole = Roles.Window)
    {
        var host = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = Padding.Empty,
            Tag = backgroundRole,
            BackColor = Theme.Current.Window,
        };
        stack.Dock = DockStyle.Top;
        stack.Padding = padding;
        stack.BackColor = Color.Transparent;
        host.Controls.Add(stack);
        return host;
    }

    public static void Reflow(Control control)
    {
        Control? cur = control;
        while (cur != null)
        {
            cur.PerformLayout();
            cur = cur.Parent;
        }
    }

    /// <summary>Sticky dialog footer with a top hairline, optional note on the left and buttons on the right.</summary>
    public static EdgePanel Footer(Control? note, params Control[] buttons)
    {
        var footer = new EdgePanel
        {
            Dock = DockStyle.Fill,
            SurfaceRole = Roles.Footer,
            BorderTop = true,
            Padding = new Padding(20, 0, 20, 0),
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        if (note != null)
        {
            note.Dock = DockStyle.Fill;
            note.Margin = Padding.Empty;
            if (note is Label label)
            {
                label.AutoSize = false;
                label.UseMnemonic = false;
                label.TextAlign = ContentAlignment.MiddleLeft;
                label.Font = Theme.UI(8.5f);
                label.Tag ??= Roles.Muted;
            }
            grid.Controls.Add(note, 0, 0);
        }
        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            FlowDirection = FlowDirection.LeftToRight,
            Anchor = AnchorStyles.Right,
            Tag = Roles.Transparent,
            BackColor = Color.Transparent,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        bool first = true;
        foreach (var b in buttons)
        {
            b.Margin = new Padding(first ? 0 : 8, 0, 0, 0);
            b.Anchor = AnchorStyles.None;
            first = false;
            flow.Controls.Add(b);
        }
        grid.Controls.Add(flow, 1, 0);
        footer.Controls.Add(grid);
        return footer;
    }

    public static int MeasureLabel(Label label, int maxWidth, bool wrap)
    {
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
        var avail = Math.Max(10, maxWidth - label.Padding.Horizontal);
        if (wrap)
        {
            var size = TextRenderer.MeasureText(label.Text ?? "", label.Font,
                new Size(avail, int.MaxValue), flags | TextFormatFlags.WordBreak);
            return Math.Max(label.Font.Height + 2, size.Height + label.Padding.Vertical);
        }
        var single = TextRenderer.MeasureText(label.Text ?? "", label.Font,
            new Size(int.MaxValue, int.MaxValue), flags | TextFormatFlags.SingleLine);
        return Math.Max(label.Font.Height + 2, single.Height + label.Padding.Vertical);
    }

    public static int MeasureLabelWidth(Label label)
    {
        var size = TextRenderer.MeasureText(label.Text ?? "", label.Font,
            new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        return size.Width + label.Padding.Horizontal + 2;
    }

    public static int MeasureCheckBox(CheckBox chk, int width)
    {
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak;
        var size = TextRenderer.MeasureText(chk.Text ?? "", chk.Font,
            new Size(Math.Max(20, width - 22), int.MaxValue), flags);
        return Math.Max(24, size.Height + 6);
    }
}

/// <summary>Label that always wraps to the available width inside stack/row layouts.</summary>
public sealed class WrapLabel : Label
{
    public WrapLabel()
    {
        AutoSize = false;
        UseMnemonic = false;
    }
}

/// <summary>Vertical auto-height stack. Children get the full inner width unless they are shrink items (buttons, badges, short labels).</summary>
public sealed class StackPanel : Panel, IAutoHeight
{
    public int Spacing { get; set; } = 8;
    private bool _inLayout;

    public StackPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    public int MeasureHeight(int width)
    {
        int inner = Math.Max(0, width - Padding.Horizontal);
        int y = Padding.Top;
        bool first = true;
        foreach (Control c in Controls)
        {
            if (!c.Visible) continue;
            if (!first) y += Spacing;
            first = false;
            y += MeasureChild(c, inner);
        }
        return y + Padding.Bottom;
    }

    public static bool IsShrink(Control c) =>
        c is Badge or SegmentedControl || (c is Button b && b.AutoSize) ||
        (c is Label l && l is not WrapLabel && l.AutoSize);

    public static int MeasureChild(Control c, int width)
    {
        if (!c.Visible) return 0;
        int height;
        if (c is IAutoHeight ah)
        {
            height = ah.MeasureHeight(width);
        }
        else if (c is Label label)
        {
            height = Ui.MeasureLabel(label, width, label is WrapLabel);
        }
        else if (c is CheckBox chk)
        {
            height = Ui.MeasureCheckBox(chk, width);
        }
        else
        {
            var sz = c.GetPreferredSize(new Size(width, 0));
            height = sz.Height;
        }
        return Math.Max(height, c.MinimumSize.Height);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_inLayout) return;
        PerformStackLayout();
    }

    public void PerformStackLayout()
    {
        if (_inLayout) return;
        _inLayout = true;
        try
        {
            int inner = Math.Max(0, ClientSize.Width - Padding.Horizontal);
            int y = Padding.Top;
            bool first = true;
            foreach (Control c in Controls)
            {
                if (!c.Visible) continue;
                if (!first) y += Spacing;
                first = false;

                int cw = inner;
                if (c is NavButton)
                {
                    cw = inner;
                }
                else if (c is Button b)
                {
                    cw = b.AutoSize
                        ? Math.Min(inner, Math.Max(b.MinimumSize.Width, b.GetPreferredSize(Size.Empty).Width))
                        : Math.Min(inner, Math.Max(b.MinimumSize.Width, b.Width));
                }
                else if (c is Badge badge)
                {
                    cw = Math.Min(inner, badge.PreferredWidth);
                }
                else if (c is SegmentedControl seg)
                {
                    cw = Math.Min(inner, seg.PreferredWidth);
                }
                else if (c is Label label && label is not WrapLabel)
                {
                    if (label.AutoSize) cw = Math.Min(inner, label.GetPreferredSize(Size.Empty).Width);
                    else cw = Math.Min(inner, Ui.MeasureLabelWidth(label));
                }

                if (c is WrapLabel wl)
                    wl.MaximumSize = new Size(Math.Max(10, cw), 0);

                int ch = MeasureChild(c, cw);
                c.SetBounds(Padding.Left, y, Math.Max(0, cw), ch);
                y += ch;
            }
            int total = y + Padding.Bottom;
            if (Dock == DockStyle.Top && Height != total)
                Height = total;
        }
        finally
        {
            _inLayout = false;
        }
    }
}

/// <summary>Horizontal auto-height row. Children are flex columns by default; use AddFixed/AddAuto for buttons or badges.</summary>
public sealed class Row : Panel, IAutoHeight
{
    public int Spacing { get; set; } = 12;
    private readonly List<(Control Control, float Flex, int FixedWidth, bool Auto)> _items = new();
    private bool _inLayout;

    public Row()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    public T Add<T>(T control, float flex = 1f) where T : Control
    {
        _items.Add((control, flex, 0, false));
        Controls.Add(control);
        return control;
    }

    public T AddFixed<T>(T control, int width) where T : Control
    {
        _items.Add((control, 0f, width, false));
        control.Width = width;
        Controls.Add(control);
        return control;
    }

    public T AddAuto<T>(T control) where T : Control
    {
        _items.Add((control, 0f, 0, true));
        Controls.Add(control);
        return control;
    }

    public int MeasureHeight(int width)
    {
        var widths = ComputeWidths(width);
        int max = 0;
        for (int i = 0; i < _items.Count; i++)
        {
            if (!_items[i].Control.Visible) continue;
            max = Math.Max(max, StackPanel.MeasureChild(_items[i].Control, widths[i]));
        }
        return max;
    }

    private int[] ComputeWidths(int width)
    {
        var widths = new int[_items.Count];
        int visibleCount = 0;
        int fixedTotal = 0;
        float totalFlex = 0f;
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (!it.Control.Visible) continue;
            visibleCount++;
            if (it.Auto)
            {
                int w = it.Control.GetPreferredSize(Size.Empty).Width;
                if (it.Control.MinimumSize.Width > 0) w = Math.Max(w, it.Control.MinimumSize.Width);
                widths[i] = w;
                fixedTotal += w;
            }
            else if (it.Flex <= 0f)
            {
                widths[i] = it.FixedWidth;
                fixedTotal += it.FixedWidth;
            }
            else
            {
                totalFlex += it.Flex;
            }
        }
        int remaining = Math.Max(0, width - Spacing * Math.Max(0, visibleCount - 1) - fixedTotal);
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            if (!it.Control.Visible) continue;
            if (!it.Auto && it.Flex > 0f && totalFlex > 0f)
                widths[i] = (int)Math.Round(remaining * (it.Flex / totalFlex));
        }
        // Give rounding leftover pixels to the last visible flex column.
        if (totalFlex > 0f && _items.Count > 0)
        {
            int used = 0;
            int lastFlex = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].Control.Visible) continue;
                used += widths[i];
                if (!_items[i].Auto && _items[i].Flex > 0f) lastFlex = i;
            }
            int target = Math.Max(0, width - Spacing * Math.Max(0, visibleCount - 1));
            if (lastFlex >= 0)
            {
                int delta = target - used;
                if (delta != 0) widths[lastFlex] = Math.Max(0, widths[lastFlex] + delta);
            }
        }
        return widths;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (_inLayout) return;
        PerformRowLayout();
    }

    public void PerformRowLayout()
    {
        if (_inLayout) return;
        _inLayout = true;
        try
        {
            int width = Math.Max(0, ClientSize.Width);
            var widths = ComputeWidths(width);
            int x = 0;
            int maxH = 0;
            var heights = new int[_items.Count];
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].Control.Visible) continue;
                heights[i] = StackPanel.MeasureChild(_items[i].Control, widths[i]);
                maxH = Math.Max(maxH, heights[i]);
            }
            for (int i = 0; i < _items.Count; i++)
            {
                var c = _items[i].Control;
                if (!c.Visible) continue;
                if (c is WrapLabel wl) wl.MaximumSize = new Size(Math.Max(10, widths[i]), 0);
                c.SetBounds(x, 0, widths[i], heights[i]);
                x += widths[i] + Spacing;
            }
            if ((Dock == DockStyle.Top || Dock == DockStyle.Bottom) && Height != maxH)
                Height = maxH;
        }
        finally
        {
            _inLayout = false;
        }
    }
}

/// <summary>Rounded surface card with an auto-height inner stack.</summary>
public sealed class CardPanel : Panel, IAutoHeight, IThemedControl
{
    public StackPanel Content { get; } = new();
    public int CornerRadius { get; set; } = 5;
    public bool Raised { get; set; }

    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Padding = new Padding(16, 14, 16, 16);
        Content.Dock = DockStyle.None;
        Content.BackColor = Color.Transparent;
        Content.Spacing = 10;
        Controls.Add(Content);
    }

    public int MeasureHeight(int width)
    {
        int inner = Math.Max(0, width - Padding.Horizontal);
        return Padding.Vertical + Content.MeasureHeight(inner);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_inLayout) return;
        _inLayout = true;
        try
        {
            int inner = Math.Max(0, ClientSize.Width - Padding.Horizontal);
            int bodyH = Content.MeasureHeight(inner);
            Content.SetBounds(Padding.Left, Padding.Top, inner, bodyH);
            if (Dock == DockStyle.Top)
            {
                int total = Padding.Vertical + bodyH;
                if (Height != total) Height = total;
            }
        }
        finally
        {
            _inLayout = false;
        }
    }

    private bool _inLayout;

    public override Size GetPreferredSize(Size proposedSize)
    {
        int w = proposedSize.Width > 0 ? proposedSize.Width : 420;
        return new Size(w, MeasureHeight(w));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, CornerRadius);
        using var fill = new SolidBrush(Raised ? p.Raised : p.Surface);
        using var pen = new Pen(p.Border, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }

    public void OnThemeApplied() => Invalidate(true);
}

/// <summary>Tinted notice block with colored border.</summary>
public sealed class NoticePanel : Panel, IAutoHeight, IThemedControl
{
    public NoticeKind Kind { get; }
    public StackPanel Content { get; } = new();
    private bool _inLayout;

    public NoticePanel(NoticeKind kind)
    {
        Kind = kind;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Padding = new Padding(12, 10, 12, 10);
        Content.Spacing = 4;
        Controls.Add(Content);
    }

    private Color AccentColor(Palette p) => Kind switch
    {
        NoticeKind.Warn => p.Warn,
        NoticeKind.Error => p.Error,
        NoticeKind.Ok => p.Ok,
        _ => p.Accent,
    };

    public int MeasureHeight(int width)
    {
        int inner = Math.Max(0, width - Padding.Horizontal);
        return Padding.Vertical + Content.MeasureHeight(inner);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_inLayout) return;
        _inLayout = true;
        try
        {
            int inner = Math.Max(0, ClientSize.Width - Padding.Horizontal);
            int bodyH = Content.MeasureHeight(inner);
            Content.SetBounds(Padding.Left, Padding.Top, inner, bodyH);
            if (Dock == DockStyle.Top)
            {
                int total = Padding.Vertical + bodyH;
                if (Height != total) Height = total;
            }
        }
        finally
        {
            _inLayout = false;
        }
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int w = proposedSize.Width > 0 ? proposedSize.Width : 360;
        return new Size(w, MeasureHeight(w));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var p = Theme.Current;
        var accent = AccentColor(p);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 4f);
        using var fill = new SolidBrush(Theme.Blend(p.Surface, accent, 0.09));
        using var pen = new Pen(Theme.Blend(p.Surface, accent, 0.45), 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }

    public void OnThemeApplied() => Invalidate(true);
}

/// <summary>Squared tag/badge (mono, thin border, ink background) for statuses.</summary>
public sealed class Badge : Control, IAutoHeight, IThemedControl
{
    private string _text = "";
    private BadgeKind _kind = BadgeKind.Neutral;
    public BadgeKind Kind
    {
        get => _kind;
        set
        {
            _kind = value;
            Invalidate();
        }
    }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => _text;
        set
        {
            _text = value ?? "";
            Invalidate();
        }
    }

    public Badge()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Font = Theme.Mono(8f, semibold: true);
        Cursor = Cursors.Default;
        TabStop = false;
    }

    public int PreferredWidth
    {
        get
        {
            var size = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            return size.Width + 16;
        }
    }

    public int PreferredHeight
    {
        get
        {
            var size = TextRenderer.MeasureText(Text.Length > 0 ? Text : "Ag", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            return Math.Max(21, size.Height + 6);
        }
    }

    public override Size GetPreferredSize(Size proposedSize) => new(PreferredWidth, PreferredHeight);

    public int MeasureHeight(int width) => PreferredHeight;

    private Color KindColor(Palette p) => Kind switch
    {
        BadgeKind.Ok => p.Ok,
        BadgeKind.Warn => p.Warn,
        BadgeKind.Error => p.Error,
        BadgeKind.Accent => p.Accent,
        _ => p.BorderStrong,
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var accent = KindColor(p);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 3f);
        using var fill = new SolidBrush(Kind == BadgeKind.Neutral ? p.Ink : Theme.Blend(p.Ink, accent, 0.08));
        using var pen = new Pen(Kind == BadgeKind.Neutral ? p.Border : Theme.Blend(p.Ink, accent, 0.55), 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        var color = Kind switch
        {
            BadgeKind.Ok => p.Ok,
            BadgeKind.Warn => p.Warn,
            BadgeKind.Error => p.Error,
            BadgeKind.Accent => p.Accent,
            _ => p.Secondary,
        };
        TextRenderer.DrawText(g, Text, Font, ClientRectangle,
            color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    public void OnThemeApplied() => Invalidate();
}

/// <summary>Sidebar navigation button with a Lucide glyph and active highlight.</summary>
public sealed class NavButton : Button, IThemedControl, IAutoHeight
{
    public string Glyph { get; set; } = "";
    public bool IsActive { get; set; }
    private bool _hover;

    public int MeasureHeight(int width) => Math.Max(36, MinimumSize.Height);

    public NavButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        TextAlign = ContentAlignment.MiddleLeft;
        AutoSize = false;
        Height = 36;
        Margin = new Padding(0, 0, 0, 3);
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
        TabStop = true;
        BackColor = Color.Transparent;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var bgBrush = new SolidBrush(p.Surface))
            g.FillRectangle(bgBrush, ClientRectangle);
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 4f);
        if (IsActive)
        {
            using var fill = new SolidBrush(Theme.Blend(p.Surface, p.Accent, 0.10));
            using var pen = new Pen(Theme.Blend(p.Surface, p.Accent, 0.35), 1f);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
        else if (_hover)
        {
            using var fill = new SolidBrush(Theme.Blend(p.Surface, p.Accent, 0.06));
            g.FillPath(fill, path);
        }

        var iconColor = IsActive ? p.Accent : Theme.Blend(p.Secondary, p.Muted, 0.35);
        if (!string.IsNullOrEmpty(Glyph))
            Theme.DrawGlyph(g, Glyph, Theme.IconFont(10.5f), new Rectangle(11, 0, 20, Height), iconColor,
                ContentAlignment.MiddleLeft);
        var textColor = IsActive ? (Theme.Mode == ThemeMode.Dark ? p.AccentHover : p.Accent) : p.Secondary;
        var font = Theme.UI(9.25f, semibold: true);
        TextRenderer.DrawText(g, Text, font, new Rectangle(36, 0, Math.Max(10, Width - 42), Height),
            textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    public void OnThemeApplied() => Invalidate();
}

/// <summary>Compact segmented selector that sizes to its content (used for the FPS cap).</summary>
public sealed class SegmentedControl : Control, IAutoHeight, IThemedControl
{
    private readonly List<string> _items = new();
    private int _selectedIndex = -1;
    private int _hoverIndex = -1;
    public event EventHandler? SelectedIndexChanged;
    public int SegmentHeight { get; set; } = 32;

    public SegmentedControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public IReadOnlyList<string> Items => _items;

    public void AddRange(IEnumerable<string> items)
    {
        _items.AddRange(items);
        Invalidate();
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int next = value >= 0 && value < _items.Count ? value : -1;
            if (next == _selectedIndex) return;
            _selectedIndex = next;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string? SelectedItem => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null;

    private int[] SegmentWidths()
    {
        var font = Theme.UI(8.75f, semibold: true);
        var widths = new int[_items.Count];
        for (int i = 0; i < _items.Count; i++)
        {
            var sz = TextRenderer.MeasureText(_items[i], font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            widths[i] = Math.Max(34, sz.Width + 22);
        }
        return widths;
    }

    public int PreferredWidth
    {
        get
        {
            int total = 2;
            foreach (var w in SegmentWidths()) total += w;
            return total;
        }
    }

    public override Size GetPreferredSize(Size proposedSize) => new(PreferredWidth, SegmentHeight);

    public int MeasureHeight(int width) => SegmentHeight;

    private int HitSegment(int x, int[] widths)
    {
        int cx = 1;
        for (int i = 0; i < widths.Length; i++)
        {
            if (x >= cx && x < cx + widths[i]) return i;
            cx += widths[i];
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = HitSegment(e.X, SegmentWidths());
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverIndex = -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int idx = HitSegment(e.X, SegmentWidths());
        if (idx >= 0) SelectedIndex = idx;
    }

    protected override bool IsInputKey(Keys keyData) => keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_items.Count == 0) return;
        if (e.KeyCode == Keys.Left) SelectedIndex = Math.Max(0, _selectedIndex - 1);
        else if (e.KeyCode == Keys.Right) SelectedIndex = Math.Min(_items.Count - 1, _selectedIndex + 1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var outer = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using (var outerPath = Ui.RoundRect(outer, 4f))
        using (var fill = new SolidBrush(p.Ink))
        using (var pen = new Pen(p.Border, 1f))
        {
            g.FillPath(fill, outerPath);
            g.DrawPath(pen, outerPath);
        }

        var widths = SegmentWidths();
        var font = Theme.UI(8.75f, semibold: true);
        int x = 1;
        for (int i = 0; i < _items.Count && i < widths.Length; i++)
        {
            var seg = new Rectangle(x, 1, widths[i], Height - 2);
            if (i == _selectedIndex)
            {
                using var highlight = Ui.RoundRect(new RectangleF(seg.X + 1, seg.Y + 1, seg.Width - 2, seg.Height - 2), 3f);
                using var brush = new SolidBrush(p.Accent);
                g.FillPath(brush, highlight);
            }
            else if (i == _hoverIndex)
            {
                using var highlight = Ui.RoundRect(new RectangleF(seg.X + 1, seg.Y + 1, seg.Width - 2, seg.Height - 2), 3f);
                using var brush = new SolidBrush(Theme.Blend(p.Ink, p.Accent, 0.10));
                g.FillPath(brush, highlight);
            }
            if (i > 0)
            {
                using var pen = new Pen(p.Border, 1f);
                g.DrawLine(pen, seg.Left, 5, seg.Left, Height - 6);
            }
            var color = i == _selectedIndex ? p.AccentText : p.Secondary;
            TextRenderer.DrawText(g, _items[i], font, seg, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            x += widths[i];
        }
    }

    public void OnThemeApplied() => Invalidate();
}

/// <summary>Collapsible block used for advanced form sections.</summary>
public sealed class Disclosure : Panel, IAutoHeight, IThemedControl
{
    private readonly Panel _header;
    private readonly StackPanel _content = new();
    private bool _expanded;
    private bool _inLayout;
    public int HeaderHeight { get; set; } = 42;
    public Padding ContentPadding { get; set; } = new Padding(14, 0, 14, 14);

    public StackPanel Content => _content;

    public bool Expanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value) return;
            _expanded = value;
            Invalidate(true);
            Ui.Reflow(this);
        }
    }

    public Disclosure(string title, bool expanded = false)
    {
        Text = title;
        _expanded = expanded;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        _content.Spacing = 10;
        _content.Visible = expanded;
        _header = new Panel
        {
            Cursor = Cursors.Hand,
            BackColor = Color.Transparent,
            AccessibleName = title,
            TabStop = false,
        };
        _header.MouseDown += (_, _) => Expanded = !Expanded;
        _header.Paint += (_, e) => PaintHeader(e.Graphics);
        Controls.Add(_header);
        Controls.Add(_content);
    }

    private void PaintHeader(Graphics g)
    {
        var p = Theme.Current;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 4f);
        using var pen = new Pen(p.Border, 1f);
        g.DrawPath(pen, path);

        var chevronFont = Theme.IconFont(9.5f);
        var state = g.Save();
        // rotate the chevron 90 degrees when expanded
        float cx = 15f, cy = _header.Height / 2f;
        if (_expanded) g.TranslateTransform(cx, cy);
        if (_expanded) g.RotateTransform(90f);
        if (_expanded) g.TranslateTransform(-cx, -cy);
        Theme.DrawGlyph(g, IconGlyph.ChevronRight, chevronFont,
            new Rectangle(7, 0, 18, _header.Height), p.Accent, ContentAlignment.MiddleCenter);
        g.Restore(state);

        TextRenderer.DrawText(g, Text, Theme.UI(9f, semibold: true),
            new Rectangle(30, 0, Math.Max(10, _header.Width - 38), _header.Height), p.Secondary,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    public int MeasureHeight(int width)
    {
        if (!_expanded) return HeaderHeight;
        int inner = Math.Max(0, width - ContentPadding.Horizontal);
        return HeaderHeight + ContentPadding.Bottom + _content.MeasureHeight(inner);
    }

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        if (_inLayout) return;
        _inLayout = true;
        try
        {
            _content.Visible = _expanded;
            _header.SetBounds(0, 0, ClientSize.Width, HeaderHeight);
            int inner = Math.Max(0, ClientSize.Width - ContentPadding.Horizontal);
            int bodyH = _expanded ? _content.MeasureHeight(inner) : 0;
            if (_expanded)
                _content.SetBounds(ContentPadding.Left, HeaderHeight, inner, bodyH);
            int total = HeaderHeight + (_expanded ? bodyH + ContentPadding.Bottom : 0);
            if (Dock == DockStyle.Top && Height != total)
                Height = total;
        }
        finally
        {
            _inLayout = false;
        }
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        int w = proposedSize.Width > 0 ? proposedSize.Width : 420;
        return new Size(w, MeasureHeight(w));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 4f);
        using var fill = new SolidBrush(p.Surface);
        g.FillPath(fill, path);
        if (_expanded)
        {
            using var pen = new Pen(p.Border, 1f);
            g.DrawLine(pen, 1, HeaderHeight, Width - 1, HeaderHeight);
        }
    }

    public void OnThemeApplied() => Invalidate(true);
}

/// <summary>Selectable profile card used in Graphics &amp; FPS settings.</summary>
public sealed class ProfileCard : Control, IAutoHeight, IThemedControl
{
    private bool _hover;
    private bool _active;
    public string Summary { get; set; } = "";
    public string ActiveText { get; set; } = "ACTIVE";
    public bool Active
    {
        get => _active;
        set { _active = value; Invalidate(); }
    }

    public ProfileCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        TabStop = true;
        Size = new Size(220, 94);
        Margin = new Padding(0, 0, 8, 8);
    }

    public int MeasureHeight(int width) => Height;
    public override Size GetPreferredSize(Size proposedSize) => new(Width, Height);

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 5f);
        var bg = _active ? Theme.Blend(p.Surface, p.Accent, 0.10)
            : _hover ? Theme.Blend(p.Surface, p.Accent, 0.05) : p.Surface;
        using var fill = new SolidBrush(bg);
        using var pen = new Pen(_active ? Theme.Blend(p.BorderStrong, p.Accent, 0.55) : p.Border, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        if (Focused)
        {
            using var focusPen = new Pen(p.Accent, 1f) { DashStyle = DashStyle.Dot };
            g.DrawPath(focusPen, path);
        }

        var titleFont = Theme.UI(9.25f, semibold: true);
        int right = Width - 12;
        if (_active)
        {
            var activeFont = Theme.Mono(7.5f, semibold: true);
            var size = TextRenderer.MeasureText(ActiveText, activeFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            var tagRect = new Rectangle(Width - size.Width - 20, 10, size.Width + 10, size.Height + 5);
            using var tagPath = Ui.RoundRect(new RectangleF(tagRect.X + 0.5f, tagRect.Y + 0.5f, tagRect.Width - 1f, tagRect.Height - 1f), 3f);
            using var tagFill = new SolidBrush(Theme.Blend(p.Ink, p.Accent, 0.16));
            using var tagPen = new Pen(Theme.Blend(p.Ink, p.Accent, 0.5f), 1f);
            g.FillPath(tagFill, tagPath);
            g.DrawPath(tagPen, tagPath);
            TextRenderer.DrawText(g, ActiveText, activeFont, tagRect, p.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            right = tagRect.Left - 6;
        }
        TextRenderer.DrawText(g, Text, titleFont,
            new Rectangle(12, 8, Math.Max(20, right - 12), 22), p.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        var sumFont = Theme.UI(8.25f);
        TextRenderer.DrawText(g, Summary, sumFont,
            new Rectangle(12, 34, Math.Max(20, Width - 24), Height - 42), p.Muted,
            TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }

    public void OnThemeApplied() => Invalidate();
}

/// <summary>Wrapping flow panel whose preferred height is computed for a proposed width.</summary>
public sealed class WrapFlow : FlowLayoutPanel, IAutoHeight
{
    public int Spacing { get; set; } = 8;

    public WrapFlow()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        AutoSize = false;
        BackColor = Color.Transparent;
        TabStop = false;
    }

    public int MeasureHeight(int width)
    {
        if (Controls.Count == 0) return 0;
        int x = Padding.Left;
        int y = Padding.Top;
        int lineH = 0;
        int maxW = Math.Max(10, width - Padding.Horizontal);
        int bottom = Padding.Top;
        foreach (Control c in Controls)
        {
            if (!c.Visible) continue;
            int w = Math.Max(1, c.Width > 0 ? c.Width : c.GetPreferredSize(Size.Empty).Width);
            var pref = c.GetPreferredSize(Size.Empty);
            if (pref.Width > w && c is not Button) w = pref.Width;
            int h = Math.Max(c.MinimumSize.Height, c.GetPreferredSize(new Size(w, 0)).Height);
            if (WrapContents && x > Padding.Left && x + w > Padding.Left + maxW)
            {
                x = Padding.Left;
                y += lineH + Spacing;
                lineH = 0;
            }
            x += w + Spacing;
            lineH = Math.Max(lineH, h);
            bottom = Math.Max(bottom, y + h);
        }
        return bottom + Padding.Bottom;
    }
}

/// <summary>Panel with a painted bottom/right/top hairline border and one of the theme surface colours.</summary>
public sealed class EdgePanel : Panel, IThemedControl
{
    public string SurfaceRole { get; set; } = Roles.Surface;
    public bool BorderTop { get; set; }
    public bool BorderBottom { get; set; }
    public bool BorderRight { get; set; }

    public EdgePanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var bg = SurfaceRole switch
        {
            Roles.Header => p.Header,
            Roles.Ink => p.Ink,
            Roles.Window => p.Window,
            Roles.Surface => p.Surface,
            Roles.Sidebar => p.Surface,
            Roles.Footer => p.Surface,
            _ => p.Surface,
        };
        using (var fill = new SolidBrush(bg))
            e.Graphics.FillRectangle(fill, ClientRectangle);
        using var pen = new Pen(p.Border, 1f);
        if (BorderTop) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        if (BorderBottom) e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        if (BorderRight) e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
    }

    public void OnThemeApplied()
    {
        BackColor = SurfaceRole switch
        {
            Roles.Header => Theme.Current.Header,
            Roles.Ink => Theme.Current.Ink,
            Roles.Window => Theme.Current.Window,
            _ => Theme.Current.Surface,
        };
        Invalidate(true);
    }
}

/// <summary>Framed surface host for table/card content that fills remaining space (unlike auto-height CardPanel).</summary>
public sealed class CardBox : Panel, IThemedControl
{
    public int CornerRadius { get; set; } = 5;
    public string SurfaceRole { get; set; } = Roles.Surface;

    public CardBox()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, CornerRadius);
        var bg = SurfaceRole switch
        {
            Roles.Ink => p.Ink,
            Roles.Window => p.Window,
            Roles.Sidebar => p.Surface,
            _ => p.Surface,
        };
        using var fill = new SolidBrush(bg);
        using var pen = new Pen(p.Border, 1f);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }

    public void OnThemeApplied() => Invalidate(true);
}

/// <summary>Fixed-height host for list/input controls that do not report a useful auto-height.</summary>
public sealed class FixedHost : Panel, IAutoHeight
{
    public FixedHost(Control child, int height, Padding? padding = null)
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Tag = Roles.Transparent;
        BackColor = Color.Transparent;
        Padding = padding ?? Padding.Empty;
        Height = height;
        MinimumSize = new Size(0, height);
        child.Dock = DockStyle.Fill;
        Controls.Add(child);
    }

    public int MeasureHeight(int width) => Math.Max(Height, MinimumSize.Height);

    public override Size GetPreferredSize(Size proposedSize) =>
        new(proposedSize.Width > 0 ? proposedSize.Width : 200, Math.Max(Height, MinimumSize.Height));
}

/// <summary>Single-glyph icon view (for inline Lucide icons in labels).</summary>
public sealed class GlyphBox : Control, IThemedControl, IAutoHeight
{
    public GlyphBox(string glyph = "", float size = 10f)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        TabStop = false;
        Font = Theme.IconFont(size);
        Text = glyph;
        Size = new Size((int)Math.Ceiling(size * 96f / 72f) + 4, 18);
    }

    public int MeasureHeight(int width) => Height;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        var p = Theme.Current;
        var color = (Tag as string) switch
        {
            Roles.Secondary => p.Secondary,
            Roles.Muted => p.Muted,
            Roles.Accent => p.Accent,
            Roles.Ok => p.Ok,
            Roles.Warn => p.Warn,
            Roles.Error => p.Error,
            Roles.OnHeader => p.OnHeader,
            Roles.OnHeaderMuted => p.OnHeaderMuted,
            _ => p.Text,
        };
        Theme.DrawGlyph(e.Graphics, Text, Font, ClientRectangle, color, ContentAlignment.MiddleCenter);
    }

    public void OnThemeApplied() => Invalidate();
}

/// <summary>Square owner-drawn button showing only a Lucide glyph.</summary>
public sealed class IconGlyphButton : Button, IThemedControl, IAutoHeight
{
    private bool _hover;
    private bool _down;

    public IconGlyphButton()
    {
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        TabStop = true;
        Font = Theme.IconFont(11f);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
    }

    public int MeasureHeight(int width) => Height;
    public override Size GetPreferredSize(Size proposedSize) =>
        new(Math.Max(MinimumSize.Width, 32), Math.Max(MinimumSize.Height, 32));

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bg = !Enabled ? Theme.Blend(p.Surface, p.Border, 0.4)
            : _down ? Theme.Blend(p.Surface, p.Accent, 0.14)
            : _hover ? Theme.Blend(p.Surface, p.Accent, 0.08)
            : p.Surface;
        var fg = !Enabled ? p.Muted : _hover || _down ? p.Text : p.Secondary;
        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 4f);
        using var fill = new SolidBrush(bg);
        g.FillPath(fill, path);
        using var pen = new Pen(Focused ? Theme.Blend(p.Border, p.Accent, 0.7) : p.Border, 1f);
        g.DrawPath(pen, path);
        Theme.DrawGlyph(g, Text, Font, ClientRectangle, fg, ContentAlignment.MiddleCenter);
    }

    public void OnThemeApplied() => Invalidate();
}

/// <summary>Owner-drawn button with a Lucide glyph plus label. Sizes itself to its content.</summary>
public sealed class GlyphButton : Button, IThemedControl, IAutoHeight
{
    private bool _hover;
    private bool _down;
    public string Glyph { get; }
    public bool Primary { get; }
    public bool Ghost { get; }
    public bool Danger { get; }
    public bool Small { get; }

    public GlyphButton(string glyph, string text, bool primary = false, bool ghost = false,
        bool danger = false, bool small = false, int height = 0)
    {
        Glyph = glyph ?? "";
        Primary = primary;
        Ghost = ghost;
        Danger = danger;
        Small = small;
        Text = text ?? "";
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        AutoSize = false;
        Margin = Padding.Empty;
        Cursor = Cursors.Hand;
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        UpdateSize(height);
    }

    public int MeasureHeight(int width) => Height;

    private Font TextFont => Theme.UI(Small ? 8.5f : 9f, semibold: true);
    private Font GlyphFont => Theme.IconFont(Small ? 9.5f : 10.5f);
    private int PadX => Small ? 10 : 14;
    private int Gap => string.IsNullOrEmpty(Glyph) ? 0 : 6;

    private int MeasureWidth()
    {
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        int tw = TextRenderer.MeasureText(Text, TextFont, new Size(int.MaxValue, int.MaxValue), flags).Width;
        int gw = string.IsNullOrEmpty(Glyph)
            ? 0
            : TextRenderer.MeasureText(Glyph, GlyphFont, new Size(int.MaxValue, int.MaxValue), flags).Width;
        return PadX * 2 + gw + (string.IsNullOrEmpty(Glyph) ? 0 : Gap) + tw + 2;
    }

    public void SetText(string text)
    {
        Text = text ?? "";
        UpdateSize(Height);
    }

    public void UpdateSize(int height = 0)
    {
        int h = height > 0 ? height : (Small ? 28 : 32);
        Height = h;
        MinimumSize = new Size(0, h);
        Width = Math.Max(MinimumSize.Width, MeasureWidth());
    }

    public override Size GetPreferredSize(Size proposedSize) => new(MeasureWidth(), Height);

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; _down = false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _down = true; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }

    private Color ParentBackground()
    {
        Control? cur = Parent;
        while (cur != null && cur.BackColor.A == 0) cur = cur.Parent;
        return cur?.BackColor ?? Theme.Current.Surface;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var parentBg = ParentBackground();
        Color bg, border, fg;
        if (!Enabled)
        {
            bg = Ghost ? parentBg : Theme.Blend(p.Surface, parentBg, 0.5);
            border = Ghost ? parentBg : p.Border;
            fg = Theme.Blend(p.Muted, bg, 0.35);
        }
        else if (Primary)
        {
            bg = _down ? Theme.Blend(p.Accent, Color.Black, 0.14) : _hover ? p.AccentHover : p.Accent;
            border = bg;
            fg = p.AccentText;
        }
        else if (Danger)
        {
            bg = Theme.Blend(p.Surface, p.Error, _down ? 0.24 : _hover ? 0.16 : 0.08);
            border = Theme.Blend(p.Surface, p.Error, 0.45);
            fg = p.Error;
        }
        else if (Ghost)
        {
            bg = _hover || _down ? Theme.Blend(parentBg, p.Accent, _down ? 0.14 : 0.08) : parentBg;
            border = bg;
            fg = _hover || _down ? p.Text : p.Secondary;
        }
        else
        {
            bg = Theme.Blend(p.Surface, p.Accent, _down ? 0.14 : _hover ? 0.07 : 0);
            border = p.BorderStrong;
            fg = p.Text;
        }

        var rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1.5f), Math.Max(1, Height - 1.5f));
        using var path = Ui.RoundRect(rect, 4f);
        using var fill = new SolidBrush(bg);
        g.FillPath(fill, path);
        if (border != bg)
        {
            using var pen = new Pen(border, 1f);
            g.DrawPath(pen, path);
        }
        if (Focused && Enabled)
        {
            using var focusPen = new Pen(Theme.Blend(border, p.Accent, 0.7), 1f) { DashStyle = DashStyle.Dot };
            using var inner = Ui.RoundRect(new RectangleF(2.5f, 2.5f, Math.Max(1, Width - 5.5f), Math.Max(1, Height - 5.5f)), 3f);
            g.DrawPath(focusPen, inner);
        }

        int x = PadX;
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        if (!string.IsNullOrEmpty(Glyph))
        {
            int gw = TextRenderer.MeasureText(Glyph, GlyphFont, new Size(int.MaxValue, int.MaxValue), flags).Width;
            Theme.DrawGlyph(g, Glyph, GlyphFont, new Rectangle(x, 0, Math.Max(1, gw), Height), fg,
                ContentAlignment.MiddleLeft);
            x += gw + Gap;
        }
        var textRect = new Rectangle(x, 0, Math.Max(1, Width - x - PadX), Height);
        TextRenderer.DrawText(g, Text, TextFont, textRect, fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
    }

    public void OnThemeApplied() => Invalidate();
}

/// <summary>Small numbered circle used in step-by-step guidance lists.</summary>
public sealed class StepNumber : Control, IThemedControl, IAutoHeight
{
    public int Number { get; set; } = 1;

    public int MeasureHeight(int width) => 24;
    public override Size GetPreferredSize(Size proposedSize) => new(24, 24);

    public StepNumber()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(24, 24);
        Font = Theme.Mono(8f, semibold: true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var p = Theme.Current;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(1f, 1f, 22f, 22f);
        using var fill = new SolidBrush(Theme.Blend(p.Surface, p.Accent, 0.14));
        using var pen = new Pen(Theme.Blend(p.Surface, p.Accent, 0.45), 1f);
        g.FillEllipse(fill, rect);
        g.DrawEllipse(pen, rect);
        TextRenderer.DrawText(g, Number.ToString(), Font, new Rectangle(0, 0, Width, Height),
            p.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    public void OnThemeApplied() => Invalidate();
}

