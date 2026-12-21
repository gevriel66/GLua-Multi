using System.Runtime.InteropServices;
using System.Text;

namespace GLuaMulti.Core;

/// <summary>
/// App-side window helpers: borderless toggle, taskbar hiding, ghost/Turn Off Screen,
/// quick zoom, hung-window checks and the stored original window state for clean restore.
/// </summary>
public static class WindowTools
{
    public const int GWL_STYLE = -16;
    public const uint WS_CAPTION = 0x00C00000;
    public const uint WS_THICKFRAME = 0x00040000;
    public const uint SWP_FRAMECHANGED = 0x0020;
    public const int SW_HIDE = 0;
    public const int SW_SHOWNA = 8;
    public const uint SMTO_ABORTIFHUNG = 0x0002;
    public const uint SMTO_BLOCK = 0x0001;
    public const int DWMWA_CLOAK = 13;
    public const uint WM_NULL = 0x0000;

    private sealed class SavedState
    {
        public IntPtr OriginalStyle;
        public bool Borderless;
        public bool Ghosted;
        public Native.RECT? RestoreRect;
        public bool Compact;
        public string CornerMode = "";
        public bool TurboCompact;
        public bool MicroStamp;
    }

    private static readonly object Gate = new();
    private static readonly Dictionary<IntPtr, SavedState> States = new();
    private static bool _taskbarHidden;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowW(string? className, string? windowName);

    [DllImport("user32.dll")]
    private static extern bool IsHungAppWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    public static bool IsMinimized(IntPtr hwnd) => hwnd != IntPtr.Zero && IsIconic(hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageTimeoutW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam,
        uint flags, uint timeout, out IntPtr result);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("dwmapi.dll")]
    public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);

    [DllImport("dwmapi.dll")]
    public static extern int DwmUnregisterThumbnail(IntPtr thumb);

    [DllImport("dwmapi.dll")]
    public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES props);

    [StructLayout(LayoutKind.Sequential)]
    public struct DWM_THUMBNAIL_PROPERTIES
    {
        public uint dwFlags;
        public Native.RECT rcDestination;
        public Native.RECT rcSource;
        public byte opacity;
        public bool fVisible;
        public bool fSourceClientAreaOnly;
    }

    public const uint DWM_TNP_RECTDESTINATION = 0x1;
    public const uint DWM_TNP_RECTSOURCE = 0x2;
    public const uint DWM_TNP_OPACITY = 0x4;
    public const uint DWM_TNP_VISIBLE = 0x8;
    public const uint DWM_TNP_SOURCECLIENTAREAONLY = 0x10;

    private static SavedState For(IntPtr hwnd)
    {
        if (!States.TryGetValue(hwnd, out var st))
        {
            st = new SavedState { OriginalStyle = GetWindowLongPtr(hwnd, GWL_STYLE) };
            States[hwnd] = st;
        }
        return st;
    }

    // ------------------------------------------------------------------ borderless

    public static bool ToggleBorderless(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return false;
        lock (Gate)
        {
            var st = For(hwnd);
            var style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
            if (!st.Borderless)
            {
                long next = style & ~((long)WS_CAPTION | WS_THICKFRAME);
                SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(next));
                st.Borderless = true;
            }
            else
            {
                SetWindowLongPtr(hwnd, GWL_STYLE, st.OriginalStyle);
                st.Borderless = false;
            }
            Native.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | SWP_FRAMECHANGED);
            return st.Borderless;
        }
    }

    public static bool IsBorderless(IntPtr hwnd)
    {
        lock (Gate) return States.TryGetValue(hwnd, out var st) && st.Borderless;
    }

    // ------------------------------------------------------------------ taskbar

    public static bool SetTaskbarHidden(bool hidden)
    {
        try
        {
            foreach (var cls in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            {
                var h = FindWindowW(cls, null);
                if (h != IntPtr.Zero) Native.ShowWindow(h, hidden ? SW_HIDE : 5 /* SW_SHOW */);
            }
            _taskbarHidden = hidden;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TaskbarHidden
    {
        get { lock (Gate) return _taskbarHidden; }
    }

    // ------------------------------------------------------------------ ghost / turn off screen

    public static bool SetGhost(IntPtr hwnd, bool ghost)
    {
        if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return false;
        lock (Gate)
        {
            var st = For(hwnd);
            if (ghost == st.Ghosted) return st.Ghosted;
            if (ghost)
            {
                // Capture the current rectangle so unghosting restores the original layout.
                if (Native.GetWindowRect(hwnd, out var r)) st.RestoreRect ??= r;
                int on = 1;
                try { DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref on, sizeof(int)); } catch { /* best effort */ }
                Native.ShowWindow(hwnd, SW_HIDE);
                st.Ghosted = true;
            }
            else
            {
                int off = 0;
                try { DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref off, sizeof(int)); } catch { /* best effort */ }
                Native.ShowWindow(hwnd, SW_SHOWNA);
                uint flags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE;
                if (Native.GetWindowRect(hwnd, out var cur) && cur.Width <= Math.Max(WindowLayout.MinWidth, 1) &&
                    (cur.Width < WindowLayout.MinWidth || cur.Height < WindowLayout.MinHeight))
                {
                    var restore = st.RestoreRect ?? new Native.RECT
                    {
                        Left = 40, Top = 40, Right = 40 + WindowLayout.MinWidth, Bottom = 40 + WindowLayout.MinHeight,
                    };
                    Native.SetWindowPos(hwnd, IntPtr.Zero, restore.Left, restore.Top, restore.Width, restore.Height,
                        flags | Native.SWP_SHOWWINDOW | Native.SWP_NOSENDCHANGING);
                }
                st.Ghosted = false;
            }
            return st.Ghosted;
        }
    }

    public static bool IsGhosted(IntPtr hwnd)
    {
        lock (Gate) return States.TryGetValue(hwnd, out var st) && st.Ghosted;
    }

    // ------------------------------------------------------------------ quick zoom / micro stamp / turbo compact

    private static bool ToggleCornerMode(IntPtr hwnd, Rectangle workArea, string mode, int targetW, int targetH)
    {
        if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return false;
        lock (Gate)
        {
            var st = For(hwnd);
            int w = Math.Max(120, Math.Min(targetW, Math.Max(120, workArea.Width - 16)));
            int h = Math.Max(100, Math.Min(targetH, Math.Max(100, workArea.Height - 16)));
            bool same = st.CornerMode.Equals(mode, StringComparison.Ordinal);
            if (!same)
            {
                if (st.CornerMode.Length == 0 && Native.GetWindowRect(hwnd, out var cur)) st.RestoreRect = cur;
                int x = workArea.Right - w - 8;
                int y = workArea.Bottom - h - 8;
                Native.ShowWindow(hwnd, 5);
                Native.SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h,
                    Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOSENDCHANGING);
                st.CornerMode = mode;
            }
            else
            {
                var r = st.RestoreRect ?? new Native.RECT
                {
                    Left = workArea.Left + 40, Top = workArea.Top + 40,
                    Right = workArea.Left + 40 + Math.Max(WindowLayout.CompactWidth, w),
                    Bottom = workArea.Top + 40 + Math.Max(WindowLayout.CompactHeight, h),
                };
                Native.ShowWindow(hwnd, 5);
                Native.SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top,
                    Math.Max(WindowLayout.MinWidth, r.Width), Math.Max(WindowLayout.MinHeight, r.Height),
                    Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOSENDCHANGING);
                st.CornerMode = "";
            }
            st.Compact = st.CornerMode == "compact";
            st.TurboCompact = st.CornerMode == "turbo";
            st.MicroStamp = st.CornerMode == "micro";
            return !same;
        }
    }

    public static bool ToggleCompact(IntPtr hwnd, Rectangle workArea) =>
        ToggleCornerMode(hwnd, workArea, "compact", WindowLayout.CompactWidth, WindowLayout.CompactHeight);

    /// <summary>Micro Stamp: scales the window to a tiny 240x150 corner stamp (app-side window resize).</summary>
    public static bool ToggleMicroStamp(IntPtr hwnd, Rectangle workArea) =>
        ToggleCornerMode(hwnd, workArea, "micro", WindowLayout.MicroWidth, WindowLayout.MicroHeight);

    /// <summary>Turbo compact: 320x180 corner window for dense monitoring.</summary>
    public static bool ToggleTurboCompact(IntPtr hwnd, Rectangle workArea) =>
        ToggleCornerMode(hwnd, workArea, "turbo", WindowLayout.TurboWidth, WindowLayout.TurboHeight);

    public static bool IsMicroStamp(IntPtr hwnd)
    {
        lock (Gate) return States.TryGetValue(hwnd, out var st) && st.MicroStamp;
    }

    public static bool IsTurboCompact(IntPtr hwnd)
    {
        lock (Gate) return States.TryGetValue(hwnd, out var st) && st.TurboCompact;
    }

    public static string CornerMode(IntPtr hwnd)
    {
        lock (Gate) return States.TryGetValue(hwnd, out var st) ? st.CornerMode : "";
    }

    // ------------------------------------------------------------------ health / restore

    public static bool IsHung(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !Native.IsWindow(hwnd)) return false;
        try
        {
            if (IsHungAppWindow(hwnd)) return true;
            SendMessageTimeoutW(hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG | SMTO_BLOCK, 700, out _);
            return false;
        }
        catch
        {
            return false;
        }
    }

    public static void Forget(IntPtr hwnd)
    {
        lock (Gate) States.Remove(hwnd);
    }

    /// <summary>Restores taskbar, borderless styles, un-ghosts every tracked window before app exit.</summary>
    public static void RestoreAll()
    {
        lock (Gate)
        {
            foreach (var kv in States.ToList())
            {
                var hwnd = kv.Key;
                var st = kv.Value;
                if (!Native.IsWindow(hwnd)) continue;
                try
                {
                    if (st.Ghosted)
                    {
                        int off = 0;
                        try { DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref off, sizeof(int)); } catch { /* best effort */ }
                        Native.ShowWindow(hwnd, SW_SHOWNA);
                    }
                    if (st.Borderless) SetWindowLongPtr(hwnd, GWL_STYLE, st.OriginalStyle);
                    if (st.Borderless)
                        Native.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                            Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | SWP_FRAMECHANGED);
                }
                catch { /* best effort */ }
            }
            States.Clear();
        }
        if (_taskbarHidden) SetTaskbarHidden(false);
    }
}
