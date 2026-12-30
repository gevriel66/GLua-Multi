using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using GLuaMulti.UI;

namespace GLuaMulti.Core;

public enum ThemeMode
{
    Dark,
    Light,
}

/// <summary>Semantic tags read by <see cref="Theme"/> when it repaints a control tree.</summary>
public static class Roles
{
    public const string Header = "header";
    public const string Alt = "alt";
    public const string Surface = "surface";
    public const string Ink = "ink";
    public const string Window = "window";
    public const string Line = "line";
    public const string Raised = "raised";
    public const string Transparent = "transparent";
    public const string Sidebar = "sidebar";
    public const string Footer = "footer";
    public const string StatusBar = "status-bar";
    public const string Title = "title";
    public const string Secondary = "secondary";
    public const string Muted = "muted";
    public const string OnHeader = "on-header";
    public const string OnHeaderMuted = "on-header-muted";
    public const string Accent = "accent";
    public const string Ok = "ok";
    public const string Warn = "warn";
    public const string Error = "error";
    public const string AccentButton = "accent-button";
    public const string SecondaryButton = "secondary-button";
    public const string GhostButton = "ghost-button";
    public const string DangerButton = "danger-button";
    public const string IconButton = "icon-button";
}

/// <summary>Lucide glyph code points (from the embedded Lucide icon font).</summary>
public static class IconGlyph
{
    public const string Play = "\uE13F";
    public const string Zap = "\uE1B3";
    public const string Wrench = "\uE1B0";
    public const string Moon = "\uE121";
    public const string Sun = "\uE17B";
    public const string Settings = "\uE157";
    public const string Folder = "\uE0DC";
    public const string Sliders = "\uE299";
    public const string Layout = "\uE1C0";
    public const string Monitor = "\uE120";
    public const string Gauge = "\uE1BE";
    public const string Rotate = "\uE14B";
    public const string Shield = "\uE15B";
    public const string ShieldCheck = "\uE1FE";
    public const string Mail = "\uE112";
    public const string ArrowRight = "\uE04D";
    public const string BookOpen = "\uE063";
    public const string Book = "\uE062";
    public const string ChevronDown = "\uE071";
    public const string ChevronRight = "\uE073";
    public const string Check = "\uE070";
    public const string X = "\uE1B1";
    public const string Plus = "\uE140";
    public const string Refresh = "\uE148";
    public const string Trash = "\uE18D";
    public const string Power = "\uE143";
    public const string CirclePlay = "\uE085";
    public const string Save = "\uE150";
    public const string Download = "\uE0B6";
    public const string Upload = "\uE19D";
    public const string Info = "\uE0FE";
    public const string Alert = "\uE192";
    public const string Clock = "\uE08B";
    public const string User = "\uE19E";
    public const string Users = "\uE1A3";
    public const string Search = "\uE154";
    public const string List = "\uE10B";
    public const string Gamepad = "\uE0E2";
    public const string HardDrive = "\uE0F0";
    public const string Cpu = "\uE0AD";
    public const string Memory = "\uE449";
}

public sealed class Palette
{
    public Color Window { get; init; } = Color.Empty;
    public Color Ink { get; init; } = Color.Empty;
    public Color Surface { get; init; } = Color.Empty;
    public Color Raised { get; init; } = Color.Empty;
    public Color Alt { get; init; } = Color.Empty;
    public Color Header { get; init; } = Color.Empty;
    public Color Input { get; init; } = Color.Empty;
    public Color Border { get; init; } = Color.Empty;
    public Color BorderStrong { get; init; } = Color.Empty;
    public Color Text { get; init; } = Color.Empty;
    public Color Secondary { get; init; } = Color.Empty;
    public Color Muted { get; init; } = Color.Empty;
    public Color OnHeader { get; init; } = Color.Empty;
    public Color OnHeaderMuted { get; init; } = Color.Empty;
    public Color Accent { get; init; } = Color.Empty;
    public Color AccentHover { get; init; } = Color.Empty;
    public Color AccentText { get; init; } = Color.Empty;
    public Color Ok { get; init; } = Color.Empty;
    public Color Warn { get; init; } = Color.Empty;
    public Color Error { get; init; } = Color.Empty;
    public Color Idle { get; init; } = Color.Empty;
    public Color Exited { get; init; } = Color.Empty;
}

/// <summary>
/// Runtime theme switcher and design tokens. Controls are styled from their
/// <see cref="Control.Tag"/> role so a theme change only needs a single walk over the form tree.
/// Warm ink + gold dark palette and warm parchment light palette matching glua.app.
/// </summary>
public static class Theme
{
    private static readonly Palette DarkPalette = new()
    {
        Window = Color.FromArgb(26, 24, 23),       // #1A1817
        Ink = Color.FromArgb(19, 17, 16),          // #131110
        Surface = Color.FromArgb(34, 30, 26),      // #221E1A
        Raised = Color.FromArgb(45, 32, 20),       // #2D2014
        Alt = Color.FromArgb(19, 17, 16),
        Header = Color.FromArgb(34, 30, 26),
        Input = Color.FromArgb(19, 17, 16),
        Border = Color.FromArgb(58, 50, 42),       // #3A322A
        BorderStrong = Color.FromArgb(90, 73, 55), // #5A4937
        Text = Color.FromArgb(224, 213, 193),      // #E0D5C1
        Secondary = Color.FromArgb(198, 172, 132), // #C6AC84
        Muted = Color.FromArgb(138, 122, 99),      // #8A7A63
        OnHeader = Color.FromArgb(224, 213, 193),
        OnHeaderMuted = Color.FromArgb(138, 122, 99),
        Accent = Color.FromArgb(252, 196, 105),    // #FCC469
        AccentHover = Color.FromArgb(255, 217, 138), // #FFD98A
        AccentText = Color.FromArgb(26, 24, 23),
        Ok = Color.FromArgb(46, 204, 113),         // #2ECC71
        Warn = Color.FromArgb(243, 156, 18),       // #F39C12
        Error = Color.FromArgb(231, 76, 60),       // #E74C3C
        Idle = Color.FromArgb(198, 172, 132),
        Exited = Color.FromArgb(138, 122, 99),
    };

    private static readonly Palette LightPalette = new()
    {
        Window = Color.FromArgb(245, 239, 227),    // #F5EFE3
        Ink = Color.FromArgb(237, 228, 211),       // #EDE4D3
        Surface = Color.FromArgb(251, 247, 238),   // #FBF7EE
        Raised = Color.FromArgb(255, 249, 236),    // #FFF9EC
        Alt = Color.FromArgb(237, 228, 211),
        Header = Color.FromArgb(251, 247, 238),
        Input = Color.FromArgb(255, 249, 236),
        Border = Color.FromArgb(216, 201, 174),    // #D8C9AE
        BorderStrong = Color.FromArgb(185, 161, 124), // #B9A17C
        Text = Color.FromArgb(36, 31, 26),         // #241F1A
        Secondary = Color.FromArgb(94, 81, 66),    // #5E5142
        Muted = Color.FromArgb(133, 117, 95),      // #85755F
        OnHeader = Color.FromArgb(36, 31, 26),
        OnHeaderMuted = Color.FromArgb(133, 117, 95),
        Accent = Color.FromArgb(180, 123, 30),     // #B47B1E
        AccentHover = Color.FromArgb(143, 94, 16), // #8F5E10
        AccentText = Color.FromArgb(251, 247, 238),
        Ok = Color.FromArgb(30, 142, 78),          // #1E8E4E
        Warn = Color.FromArgb(178, 106, 0),        // #B26A00
        Error = Color.FromArgb(192, 57, 43),       // #C0392B
        Idle = Color.FromArgb(94, 81, 66),
        Exited = Color.FromArgb(133, 117, 95),
    };

    private static readonly HashSet<Control> Hooked = new(ReferenceEqualityComparer.Instance);
    private static readonly HashSet<Form> TitleBars = new(ReferenceEqualityComparer.Instance);

    // Font handling: embedded Archivo (body), JetBrains Mono (code/status) and Lucide (icons).
    private static readonly List<IntPtr> FontMemory = new();
    private static readonly List<PrivateFontCollection> FontCollections = new();
    private static FontFamily? _bodyRegular, _bodySemi, _bodyBold, _monoRegular, _monoSemi, _iconFamily;
    private static readonly Dictionary<(string Kind, float Size), Font> FontCache = new();
    private static bool _fontsLoaded;

    public static ThemeMode Mode { get; private set; } = ThemeMode.Dark;
    public static Palette Current { get; private set; } = DarkPalette;
    public static event Action? Changed;

    static Theme()
    {
        LoadFonts();
    }

    public static void SetMode(ThemeMode mode)
    {
        Mode = mode;
        Current = mode == ThemeMode.Dark ? DarkPalette : LightPalette;
        Changed?.Invoke();
    }

    public static void SetMode(string? name) =>
        SetMode(string.Equals(name, "Light", StringComparison.OrdinalIgnoreCase) ? ThemeMode.Light : ThemeMode.Dark);

    // ------------------------------------------------------------------ fonts

    private static void LoadFonts()
    {
        if (_fontsLoaded) return;
        _fontsLoaded = true;
        try
        {
            _bodyRegular = LoadFamily("GLuaMulti.Assets.Fonts.Archivo-Regular.ttf");
            _bodySemi = LoadFamily("GLuaMulti.Assets.Fonts.Archivo-SemiBold.ttf");
            _bodyBold = LoadFamily("GLuaMulti.Assets.Fonts.Archivo-Bold.ttf");
            _monoRegular = LoadFamily("GLuaMulti.Assets.Fonts.JetBrainsMono-Regular.ttf");
            _monoSemi = LoadFamily("GLuaMulti.Assets.Fonts.JetBrainsMono-SemiBold.ttf");
            _iconFamily = LoadFamily("GLuaMulti.Assets.Fonts.lucide.ttf");
        }
        catch
        {
            // fall through to system fonts
        }
    }

    private static FontFamily? LoadFamily(string resourceName)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName);
            if (stream == null) return null;
            var data = new byte[stream.Length];
            int read = 0;
            while (read < data.Length)
            {
                int n = stream.Read(data, read, data.Length - read);
                if (n <= 0) break;
                read += n;
            }
            var ptr = Marshal.AllocCoTaskMem(data.Length);
            Marshal.Copy(data, 0, ptr, data.Length);
            FontMemory.Add(ptr);
            var pfc = new PrivateFontCollection();
            pfc.AddMemoryFont(ptr, data.Length);
            FontCollections.Add(pfc);
            return pfc.Families.Length > 0 ? pfc.Families[0] : null;
        }
        catch
        {
            return null;
        }
    }

    private static Font MakeBody(float size, string kind)
    {
        var family = kind switch
        {
            "semibold" => _bodySemi ?? SafeFamily("Segoe UI Semibold"),
            "bold" => _bodyBold ?? SafeFamily("Segoe UI"),
            _ => _bodyRegular ?? SafeFamily("Segoe UI"),
        };
        var style = kind == "bold" && _bodyBold == null ? FontStyle.Bold : FontStyle.Regular;
        return new Font(family, size, style, GraphicsUnit.Point);
    }

    private static Font MakeMono(float size, bool semibold)
    {
        var family = semibold ? _monoSemi ?? SafeFamily("Consolas") : _monoRegular ?? SafeFamily("Consolas");
        return new Font(family, size, FontStyle.Regular, GraphicsUnit.Point);
    }

    private static FontFamily SafeFamily(string name)
    {
        try { return new FontFamily(name); }
        catch { return FontFamily.GenericSansSerif; }
    }

    /// <summary>Archivo UI font. Sizes are in points.</summary>
    public static Font UI(float size = 9.5f, bool semibold = false, bool bold = false)
    {
        var kind = bold ? "bold" : semibold ? "semibold" : "regular";
        var key = ("ui:" + kind, size);
        if (FontCache.TryGetValue(key, out var cached)) return cached;
        var font = MakeBody(size, kind);
        FontCache[key] = font;
        return font;
    }

    /// <summary>JetBrains Mono for status text, IDs and code-like values.</summary>
    public static Font Mono(float size = 8.5f, bool semibold = false)
    {
        var key = ("mono:" + (semibold ? "s" : "r"), size);
        if (FontCache.TryGetValue(key, out var cached)) return cached;
        var font = MakeMono(size, semibold);
        FontCache[key] = font;
        return font;
    }

    /// <summary>Lucide icon font.</summary>
    public static Font IconFont(float size = 11f)
    {
        var key = ("icon", size);
        if (FontCache.TryGetValue(key, out var cached)) return cached;
        var family = _iconFamily ?? SafeFamily("Segoe MDL2 Assets");
        var font = new Font(family, size, FontStyle.Regular, GraphicsUnit.Point);
        FontCache[key] = font;
        return font;
    }

    /// <summary>
    /// Draws a Lucide glyph. GDI+ is required here: GDI's TextRenderer cannot select glyphs
    /// from a memory-loaded private font collection and renders missing-glyph boxes instead.
    /// </summary>
    public static void DrawGlyph(Graphics g, string glyph, Font font, Rectangle bounds, Color color,
        ContentAlignment align = ContentAlignment.MiddleCenter)
    {
        if (string.IsNullOrEmpty(glyph)) return;
        var h = align is ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight
            ? StringAlignment.Near
            : align is ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight
                ? StringAlignment.Far
                : StringAlignment.Center;
        var v = align is ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight
            ? StringAlignment.Near
            : align is ContentAlignment.BottomLeft or ContentAlignment.BottomCenter or ContentAlignment.BottomRight
                ? StringAlignment.Far
                : StringAlignment.Center;
        using var format = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = h,
            LineAlignment = v,
            FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip,
        };
        using var brush = new SolidBrush(color);
        g.DrawString(glyph, font, brush, new RectangleF(bounds.X, bounds.Y, bounds.Width, bounds.Height), format);
    }

    // ------------------------------------------------------------------ apply

    public static void Apply(Control root)
    {
        if (root is Form form)
        {
            form.Font = UI(9.5f);
            form.BackColor = Current.Window;
            form.ForeColor = Current.Text;
            HookTitleBar(form);
        }
        Walk(root);
    }

    private static void HookTitleBar(Form form)
    {
        if (TitleBars.Add(form) && !form.IsHandleCreated)
            form.HandleCreated += (sender, _) => ApplyTitleBar((Form)sender!);
        if (form.IsHandleCreated) ApplyTitleBar(form);
    }

    private static void ApplyTitleBar(Form form)
    {
        try
        {
            if (!form.IsHandleCreated) return;
            int dark = Mode == ThemeMode.Dark ? 1 : 0;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE on current Windows builds, 19 on older ones.
            if (DwmSetWindowAttribute(form.Handle, 20, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(form.Handle, 19, ref dark, sizeof(int));
        }
        catch
        {
            // dwmapi is best-effort; the title bar just keeps the system colour.
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private static void Walk(Control control)
    {
        Style(control);
        if (control.ContextMenuStrip != null) StyleMenu(control.ContextMenuStrip);
        foreach (Control child in control.Controls) Walk(child);
    }

    private static Color ParentBackground(Control control, Palette p)
    {
        for (var cur = control.Parent; cur != null; cur = cur.Parent)
        {
            if (cur is CardPanel) return p.Surface;
            if (cur is CardBox box)
                return box.SurfaceRole switch
                {
                    Roles.Ink => p.Ink,
                    Roles.Window => p.Window,
                    Roles.Sidebar => p.Surface,
                    _ => p.Surface,
                };
            if (cur is NoticePanel) return p.Surface;
            if (cur is EdgePanel edge)
                return edge.SurfaceRole switch
                {
                    Roles.Header => p.Header,
                    Roles.Ink => p.Ink,
                    Roles.Window => p.Window,
                    _ => p.Surface,
                };
            if (cur is Disclosure or ProfileCard) return p.Surface;
            var c = cur.BackColor;
            if (c.A == 255) return c;
        }
        return p.Surface;
    }

    private static void Style(Control control)
    {
        var p = Current;
        var role = control.Tag as string;
        var parentBack = ParentBackground(control, p);
        if (parentBack.A == 0) parentBack = p.Surface;

        switch (control)
        {
            case Form form:
                form.BackColor = p.Window;
                form.ForeColor = p.Text;
                break;

            case CardPanel card:
                card.OnThemeApplied();
                break;

            case NoticePanel notice:
                notice.OnThemeApplied();
                break;

            case NavButton nav:
                nav.OnThemeApplied();
                break;

            case SegmentedControl segmented:
                segmented.OnThemeApplied();
                break;

            case Badge badge:
                badge.OnThemeApplied();
                break;

            case Disclosure disclosure:
                disclosure.OnThemeApplied();
                break;

            case ProfileCard profileCard:
                profileCard.OnThemeApplied();
                break;

            case GlyphButton glyphButton:
                glyphButton.OnThemeApplied();
                break;

            case IconGlyphButton iconGlyphButton:
                iconGlyphButton.OnThemeApplied();
                break;

            case GlyphBox glyphBox:
                glyphBox.OnThemeApplied();
                break;

            case CardBox cardBox:
                cardBox.OnThemeApplied();
                break;

            case EdgePanel edge:
                edge.OnThemeApplied();
                break;

            case StepNumber step:
                step.OnThemeApplied();
                break;

            case StackPanel:
            case Row:
                break;

            case ListView list:
                list.BackColor = p.Surface;
                list.ForeColor = p.Text;
                list.BorderStyle = BorderStyle.None;
                HookNativeTheme(list);
                break;

            case ListBox listBox:
                listBox.BackColor = p.Input;
                listBox.ForeColor = p.Text;
                listBox.BorderStyle = BorderStyle.FixedSingle;
                HookNativeTheme(listBox);
                break;

            case Button button:
                if (role == Roles.IconButton)
                {
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderSize = 1;
                    button.FlatAppearance.BorderColor = p.Border;
                    button.FlatAppearance.MouseOverBackColor = Theme.Blend(p.Surface, p.Accent, 0.08);
                    button.FlatAppearance.MouseDownBackColor = Theme.Blend(p.Surface, p.Accent, 0.14);
                    button.BackColor = p.Surface;
                    button.ForeColor = p.Secondary;
                    button.Font = IconFont(11f);
                    button.UseVisualStyleBackColor = false;
                    break;
                }
                var accent = role == Roles.AccentButton;
                var ghost = role == Roles.GhostButton;
                var danger = role == Roles.DangerButton;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 1;
                button.Font = UI(9f, semibold: true);
                button.FlatAppearance.BorderColor = accent ? p.Accent
                    : danger ? Blend(p.Surface, p.Error, 0.45)
                    : ghost ? parentBack
                    : p.BorderStrong;
                button.FlatAppearance.MouseOverBackColor = accent ? p.AccentHover
                    : danger ? Blend(p.Surface, p.Error, 0.16)
                    : ghost ? Blend(parentBack, p.Accent, 0.08)
                    : Blend(p.Surface, p.Accent, 0.07);
                button.FlatAppearance.MouseDownBackColor = accent ? Blend(p.Accent, Color.Black, 0.12)
                    : danger ? Blend(p.Surface, p.Error, 0.24)
                    : Blend(p.Surface, p.Accent, 0.14);
                button.BackColor = accent ? p.Accent
                    : danger ? Blend(p.Surface, p.Error, 0.08)
                    : ghost ? parentBack
                    : p.Surface;
                button.ForeColor = accent ? p.AccentText
                    : danger ? p.Error
                    : ghost ? p.Secondary
                    : p.Text;
                button.UseVisualStyleBackColor = false;
                break;

            case TextBox text:
                text.BackColor = p.Input;
                text.ForeColor = p.Text;
                text.BorderStyle = BorderStyle.FixedSingle;
                break;

            case RichTextBox rich:
                rich.BackColor = role == Roles.Ink ? p.Ink : p.Surface;
                rich.ForeColor = p.Text;
                rich.BorderStyle = BorderStyle.None;
                break;

            case ComboBox combo:
                combo.BackColor = p.Input;
                combo.ForeColor = p.Text;
                combo.FlatStyle = FlatStyle.Flat;
                break;

            case NumericUpDown numeric:
                numeric.BackColor = p.Input;
                numeric.ForeColor = p.Text;
                numeric.BorderStyle = BorderStyle.FixedSingle;
                break;

            case CheckBox check:
                check.BackColor = role == Roles.Transparent ? Color.Transparent : parentBack;
                check.ForeColor = p.Text;
                check.FlatStyle = FlatStyle.Standard;
                check.Cursor = Cursors.Hand;
                break;

            case RadioButton radio:
                radio.BackColor = parentBack;
                radio.ForeColor = p.Text;
                break;

            case Label label:
                label.UseMnemonic = false;
                label.BackColor = Color.Transparent;
                label.ForeColor = role switch
                {
                    Roles.Title => p.Text,
                    Roles.Secondary => p.Secondary,
                    Roles.Muted => p.Muted,
                    Roles.OnHeader => p.OnHeader,
                    Roles.OnHeaderMuted => p.OnHeaderMuted,
                    Roles.Accent => p.Accent,
                    Roles.Ok => p.Ok,
                    Roles.Warn => p.Warn,
                    Roles.Error => p.Error,
                    _ => p.Text,
                };
                break;

            case SplitContainer split:
                split.BackColor = p.Border;
                split.Panel1.BackColor = p.Window;
                split.Panel2.BackColor = p.Window;
                break;

            case TabControl tabs:
                tabs.BackColor = p.Window;
                tabs.ForeColor = p.Text;
                break;

            case TabPage page:
                page.BackColor = p.Window;
                page.ForeColor = p.Text;
                break;

            case GroupBox group:
                group.BackColor = p.Surface;
                group.ForeColor = p.Text;
                break;

            case Panel panel:
                panel.BackColor = role switch
                {
                    Roles.Header => p.Header,
                    Roles.Alt => p.Alt,
                    Roles.Surface => p.Surface,
                    Roles.Ink => p.Ink,
                    Roles.Window => p.Window,
                    Roles.Raised => p.Raised,
                    Roles.Sidebar => p.Surface,
                    Roles.Footer => p.Surface,
                    Roles.StatusBar => p.Ink,
                    Roles.Line => p.Border,
                    Roles.Transparent => parentBack == Color.Transparent ? Color.Transparent : parentBack,
                    _ => p.Surface,
                };
                break;
        }

        if (control is IThemedControl themed) themed.OnThemeApplied();
    }

    public static Color Blend(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));
    }

    /// <summary>Applies the palette to a context/dropdown menu (menus are not in the control tree).</summary>
    public static void StyleMenu(ToolStrip menu)
    {
        if (menu == null) return;
        var p = Current;
        menu.Renderer = new ToolStripProfessionalRenderer(new ThemedColorTable(p))
        {
            RoundedEdges = false,
        };
        menu.BackColor = p.Surface;
        menu.ForeColor = p.Text;
        foreach (ToolStripItem item in menu.Items) StyleMenuItem(item, p);
    }

    private static void StyleMenuItem(ToolStripItem item, Palette p)
    {
        item.ForeColor = item.Enabled ? p.Text : p.Muted;
        item.BackColor = Color.Transparent;
        if (item is ToolStripDropDownItem drop)
        {
            foreach (ToolStripItem child in drop.DropDownItems) StyleMenuItem(child, p);
        }
    }

    private sealed class ThemedColorTable : ProfessionalColorTable
    {
        private readonly Palette _p;
        public ThemedColorTable(Palette p) { _p = p; UseSystemColors = false; }
        public override Color MenuBorder => _p.BorderStrong;
        public override Color MenuItemBorder => _p.Accent;
        public override Color MenuItemSelected => Blend(_p.Surface, _p.Accent, 0.14);
        public override Color MenuItemSelectedGradientBegin => Blend(_p.Surface, _p.Accent, 0.14);
        public override Color MenuItemSelectedGradientEnd => Blend(_p.Surface, _p.Accent, 0.14);
        public override Color MenuItemPressedGradientBegin => _p.Raised;
        public override Color MenuItemPressedGradientEnd => _p.Raised;
        public override Color ToolStripDropDownBackground => _p.Surface;
        public override Color ImageMarginGradientBegin => _p.Surface;
        public override Color ImageMarginGradientMiddle => _p.Surface;
        public override Color ImageMarginGradientEnd => _p.Surface;
        public override Color SeparatorDark => _p.Border;
        public override Color SeparatorLight => _p.Border;
    }

    private static void HookNativeTheme(Control control)
    {
        if (Hooked.Add(control) && !control.IsHandleCreated)
            control.HandleCreated += (sender, _) => ApplyNativeTheme((Control)sender!);
        if (control.IsHandleCreated) ApplyNativeTheme(control);
    }

    private static void ApplyNativeTheme(Control control)
    {
        try
        {
            if (!control.IsHandleCreated) return;
            var dark = Mode == ThemeMode.Dark;
            if (control is ListView)
            {
                SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : null, null);
                var header = SendMessage(control.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                if (header != IntPtr.Zero)
                    SetWindowTheme(header, dark ? "DarkMode_Explorer" : null, null);
            }
            else if (control is ListBox)
            {
                SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : null, null);
            }
            else
            {
                SetWindowTheme(control.Handle, dark ? "DarkMode_CFD" : null, null);
            }
        }
        catch
        {
            // uxtheme is best-effort; the app still works with the default header colours.
        }
    }

    private const int LVM_GETHEADER = 0x101F;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string? subApp, string? subId);
}
