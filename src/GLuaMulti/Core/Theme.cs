using System.Runtime.InteropServices;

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
    public const string Transparent = "transparent";
    public const string Title = "title";
    public const string Muted = "muted";
    public const string OnHeader = "on-header";
    public const string OnHeaderMuted = "on-header-muted";
    public const string Accent = "accent";
    public const string AccentButton = "accent-button";
    public const string Ok = "ok";
    public const string Warn = "warn";
    public const string Error = "error";
}

public sealed class Palette
{
    public Color Window { get; init; } = Color.Empty;
    public Color Surface { get; init; } = Color.Empty;
    public Color Alt { get; init; } = Color.Empty;
    public Color Header { get; init; } = Color.Empty;
    public Color Border { get; init; } = Color.Empty;
    public Color Text { get; init; } = Color.Empty;
    public Color Muted { get; init; } = Color.Empty;
    public Color OnHeader { get; init; } = Color.Empty;
    public Color OnHeaderMuted { get; init; } = Color.Empty;
    public Color Accent { get; init; } = Color.Empty;
    public Color AccentText { get; init; } = Color.Empty;
    public Color Ok { get; init; } = Color.Empty;
    public Color Warn { get; init; } = Color.Empty;
    public Color Error { get; init; } = Color.Empty;
    public Color Idle { get; init; } = Color.Empty;
    public Color Exited { get; init; } = Color.Empty;
}

/// <summary>
/// Runtime theme switcher. Controls are styled from their <see cref="Control.Tag"/> role so a
/// theme change only needs a single walk over the form tree.
/// </summary>
public static class Theme
{
    private static readonly Palette DarkPalette = new()
    {
        Window = Color.FromArgb(21, 24, 30),
        Surface = Color.FromArgb(28, 32, 39),
        Alt = Color.FromArgb(38, 43, 52),
        Header = Color.FromArgb(16, 19, 26),
        Border = Color.FromArgb(52, 59, 70),
        Text = Color.FromArgb(230, 234, 242),
        Muted = Color.FromArgb(154, 164, 178),
        OnHeader = Color.FromArgb(240, 243, 248),
        OnHeaderMuted = Color.FromArgb(148, 158, 174),
        Accent = Color.FromArgb(76, 141, 255),
        AccentText = Color.White,
        Ok = Color.FromArgb(74, 222, 128),
        Warn = Color.FromArgb(251, 191, 36),
        Error = Color.FromArgb(248, 113, 113),
        Idle = Color.FromArgb(125, 211, 252),
        Exited = Color.FromArgb(120, 128, 140),
    };

    private static readonly Palette LightPalette = new()
    {
        Window = Color.FromArgb(244, 246, 249),
        Surface = Color.White,
        Alt = Color.FromArgb(238, 241, 246),
        Header = Color.FromArgb(32, 39, 56),
        Border = Color.FromArgb(214, 220, 229),
        Text = Color.FromArgb(27, 34, 48),
        Muted = Color.FromArgb(93, 103, 121),
        OnHeader = Color.White,
        OnHeaderMuted = Color.FromArgb(190, 205, 220),
        Accent = Color.FromArgb(37, 99, 235),
        AccentText = Color.White,
        Ok = Color.FromArgb(21, 128, 61),
        Warn = Color.FromArgb(180, 83, 9),
        Error = Color.FromArgb(185, 28, 28),
        Idle = Color.FromArgb(29, 78, 216),
        Exited = Color.Gray,
    };

    private static readonly HashSet<Control> Hooked = new(ReferenceEqualityComparer.Instance);

    public static ThemeMode Mode { get; private set; } = ThemeMode.Dark;
    public static Palette Current { get; private set; } = DarkPalette;
    public static event Action? Changed;

    public static void SetMode(ThemeMode mode)
    {
        Mode = mode;
        Current = mode == ThemeMode.Dark ? DarkPalette : LightPalette;
        Changed?.Invoke();
    }

    public static void SetMode(string? name) =>
        SetMode(string.Equals(name, "Light", StringComparison.OrdinalIgnoreCase) ? ThemeMode.Light : ThemeMode.Dark);

    public static void Apply(Control root)
    {
        Walk(root);
        if (root is Form form)
        {
            form.BackColor = Current.Window;
            form.ForeColor = Current.Text;
            HookTitleBar(form);
        }
    }

    private static readonly HashSet<Form> TitleBars = new(ReferenceEqualityComparer.Instance);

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
        foreach (Control child in control.Controls) Walk(child);
    }

    private static void Style(Control control)
    {
        var p = Current;
        var role = control.Tag as string;

        switch (control)
        {
            case Form form:
                form.BackColor = p.Window;
                form.ForeColor = p.Text;
                break;

            case ListView list:
                list.BackColor = p.Surface;
                list.ForeColor = p.Text;
                list.BorderStyle = BorderStyle.FixedSingle;
                HookNativeTheme(list);
                break;

            case ListBox listBox:
                listBox.BackColor = p.Alt;
                listBox.ForeColor = p.Text;
                listBox.BorderStyle = BorderStyle.FixedSingle;
                HookNativeTheme(listBox);
                break;

            case Button button:
                var accent = role == Roles.AccentButton;
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 1;
                button.FlatAppearance.BorderColor = accent ? p.Accent : p.Border;
                button.FlatAppearance.MouseOverBackColor = accent ? Blend(p.Accent, Color.White, 0.12) : Blend(p.Alt, p.Text, 0.08);
                button.FlatAppearance.MouseDownBackColor = accent ? Blend(p.Accent, Color.Black, 0.12) : Blend(p.Alt, p.Text, 0.16);
                button.BackColor = accent ? p.Accent : p.Alt;
                button.ForeColor = accent ? p.AccentText : p.Text;
                button.UseVisualStyleBackColor = false;
                break;

            case TextBox text:
                text.BackColor = p.Alt;
                text.ForeColor = p.Text;
                text.BorderStyle = BorderStyle.FixedSingle;
                break;

            case ComboBox combo:
                combo.BackColor = p.Alt;
                combo.ForeColor = p.Text;
                combo.FlatStyle = FlatStyle.Flat;
                break;

            case NumericUpDown numeric:
                numeric.BackColor = p.Alt;
                numeric.ForeColor = p.Text;
                numeric.BorderStyle = BorderStyle.FixedSingle;
                break;

            case CheckBox check:
                var parentBack = check.Parent?.BackColor ?? p.Surface;
                check.BackColor = role == Roles.Transparent || parentBack == Color.Transparent
                    ? (role == Roles.Transparent ? Color.Transparent : p.Surface)
                    : parentBack;
                check.ForeColor = p.Text;
                check.FlatStyle = FlatStyle.Standard;
                break;

            case RadioButton radio:
                radio.BackColor = p.Surface;
                radio.ForeColor = p.Text;
                break;

            case Label label:
                label.UseMnemonic = false;
                label.BackColor = Color.Transparent;
                label.ForeColor = role switch
                {
                    Roles.Title => p.Text,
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
                split.Panel1.BackColor = p.Surface;
                split.Panel2.BackColor = p.Surface;
                break;

            case TabControl tabs:
                tabs.BackColor = p.Window;
                tabs.ForeColor = p.Text;
                break;

            case TabPage page:
                page.BackColor = p.Surface;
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
                    Roles.Transparent => Color.Transparent,
                    _ => p.Surface,
                };
                break;
        }
    }

    public static Color Blend(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));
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
