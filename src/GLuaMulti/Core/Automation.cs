using System.Runtime.InteropServices;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>
/// App-side input helpers (no DLL injection, no process memory writes): posts window messages
/// for Anti-AFK, Auto Tap, Input Clone and Macro playback, and provides low-level input hooks
/// for the recorder / clone source. Higher ban risk — disabled by default.
/// </summary>
public static class Automation
{
    public const int WM_KEYDOWN = 0x0100;
    public const int WM_KEYUP = 0x0101;
    public const int WM_MOUSEMOVE = 0x0200;
    public const int WM_LBUTTONDOWN = 0x0201;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_RBUTTONDOWN = 0x0204;
    public const int WM_RBUTTONUP = 0x0205;
    public const int WM_MOUSEWHEEL = 0x020A;
    public const int VK_SPACE = 0x20;

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT
    {
        public int X, Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out Native.RECT rect);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hWnd, ref POINT pt);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern uint GetPixel(IntPtr hdc, int x, int y);

    private static bool Valid(IntPtr hwnd) => hwnd != IntPtr.Zero && Native.IsWindow(hwnd);

    private static bool IsExtendedKey(int vk) =>
        vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28
            or 0x2D or 0x2E or 0x5B or 0x5C or 0x5D or 0x90 or 0x91
            or >= 0x70 and <= 0x87; // media keys

    private static IntPtr KeyLParam(int vk, bool up)
    {
        long scan = MapVirtualKeyW((uint)vk, 0) & 0xFF;
        long lp = 1 | (scan << 16);
        if (IsExtendedKey(vk)) lp |= 0x01000000L;
        if (up) lp |= 0xC0000000L;
        return new IntPtr(lp);
    }

    public static void PostKeyDown(IntPtr hwnd, int vk)
    {
        if (!Valid(hwnd)) return;
        PostMessageW(hwnd, WM_KEYDOWN, new IntPtr(vk), KeyLParam(vk, false));
    }

    public static void PostKeyUp(IntPtr hwnd, int vk)
    {
        if (!Valid(hwnd)) return;
        PostMessageW(hwnd, WM_KEYUP, new IntPtr(vk), KeyLParam(vk, true));
    }

    public static void PostKey(IntPtr hwnd, int vk)
    {
        if (!Valid(hwnd)) return;
        PostKeyDown(hwnd, vk);
        Thread.Sleep(15);
        PostKeyUp(hwnd, vk);
    }

    private static IntPtr MakeMouseLParam(int x, int y) =>
        new((y << 16) | (x & 0xFFFF));

    private static int DownMessage(string button) =>
        string.Equals(button, "Right", StringComparison.OrdinalIgnoreCase) ? WM_RBUTTONDOWN : WM_LBUTTONDOWN;

    private static int UpMessage(string button) =>
        string.Equals(button, "Right", StringComparison.OrdinalIgnoreCase) ? WM_RBUTTONUP : WM_LBUTTONUP;

    private static int ButtonState(string button) =>
        string.Equals(button, "Right", StringComparison.OrdinalIgnoreCase) ? 0x0002 : 0x0001;

    public static void PostMouseDown(IntPtr hwnd, int x, int y, string button = "Left")
    {
        if (!Valid(hwnd)) return;
        var lp = MakeMouseLParam(x, y);
        PostMessageW(hwnd, WM_MOUSEMOVE, IntPtr.Zero, lp);
        PostMessageW(hwnd, (uint)DownMessage(button), new IntPtr(ButtonState(button)), lp);
    }

    public static void PostMouseUp(IntPtr hwnd, int x, int y, string button = "Left")
    {
        if (!Valid(hwnd)) return;
        PostMessageW(hwnd, (uint)UpMessage(button), IntPtr.Zero, MakeMouseLParam(x, y));
    }

    public static void PostClickPercent(IntPtr hwnd, double xPercent, double yPercent, string button = "Left",
        int holdMs = 20)
    {
        if (!Valid(hwnd)) return;
        if (!GetClientRect(hwnd, out var rc) || rc.Width <= 0 || rc.Height <= 0) return;
        int x = Math.Clamp((int)Math.Round(rc.Width * (xPercent / 100.0)), 0, rc.Width - 1);
        int y = Math.Clamp((int)Math.Round(rc.Height * (yPercent / 100.0)), 0, rc.Height - 1);
        PostMouseDown(hwnd, x, y, button);
        Thread.Sleep(Math.Clamp(holdMs, 0, 5000));
        PostMouseUp(hwnd, x, y, button);
    }

    public static void PostWheel(IntPtr hwnd, int delta, double xPercent = 50, double yPercent = 50)
    {
        if (!Valid(hwnd)) return;
        if (!GetClientRect(hwnd, out var rc) || rc.Width <= 0 || rc.Height <= 0) return;
        var pt = new POINT
        {
            X = (int)(rc.Width * (xPercent / 100.0)),
            Y = (int)(rc.Height * (yPercent / 100.0)),
        };
        ClientToScreen(hwnd, ref pt);
        long wp = ((long)(delta & 0xFFFF) << 16);
        long lp = ((long)(pt.Y & 0xFFFF) << 16) | (uint)(pt.X & 0xFFFF);
        PostMessageW(hwnd, WM_MOUSEWHEEL, new IntPtr(wp), new IntPtr(lp));
    }

    public static int ClientWidth(IntPtr hwnd) =>
        GetClientRect(hwnd, out var rc) ? Math.Max(0, rc.Width) : 0;

    public static int ClientHeight(IntPtr hwnd) =>
        GetClientRect(hwnd, out var rc) ? Math.Max(0, rc.Height) : 0;

    /// <summary>Converts a screen point to window-client percent coordinates.</summary>
    public static (double XPercent, double YPercent) ScreenToClientPercent(IntPtr hwnd, int screenX, int screenY)
    {
        if (!Valid(hwnd) || !GetClientRect(hwnd, out var rc) || rc.Width <= 0 || rc.Height <= 0) return (50, 50);
        var pt = new POINT { X = screenX, Y = screenY };
        if (!ScreenToClient(hwnd, ref pt)) return (50, 50);
        double x = Math.Clamp(pt.X * 100.0 / rc.Width, 0, 100);
        double y = Math.Clamp(pt.Y * 100.0 / rc.Height, 0, 100);
        return (x, y);
    }

    public static void AntiAfkPulse(IntPtr hwnd, string action)
    {
        if (!Valid(hwnd)) return;
        if (string.Equals(action, "MicroClick", StringComparison.OrdinalIgnoreCase))
        {
            // Small movement + click near the center, slightly offset so it is not a fixed spot.
            double x = 50 + (Random.Shared.NextDouble() * 2 - 1);
            double y = 50 + (Random.Shared.NextDouble() * 2 - 1);
            PostClickPercent(hwnd, x, y, "Left");
        }
        else
        {
            PostKey(hwnd, VK_SPACE);
        }
    }

    public static void AutoTap(IntPtr hwnd, int xPercent, int yPercent, string button, int jitterPercent,
        int holdMs = 20)
    {
        if (!Valid(hwnd)) return;
        double x = xPercent;
        double y = yPercent;
        if (jitterPercent > 0)
        {
            x += (Random.Shared.NextDouble() * 2 - 1) * jitterPercent;
            y += (Random.Shared.NextDouble() * 2 - 1) * jitterPercent;
        }
        PostClickPercent(hwnd, Math.Clamp(x, 0, 100), Math.Clamp(y, 0, 100), button, holdMs);
    }

    private static uint ReadScreenPixel(int x, int y)
    {
        var dc = GetDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) return 0xFFFFFFFF;
        try { return GetPixel(dc, x, y); }
        finally { ReleaseDC(IntPtr.Zero, dc); }
    }

    private static bool PixelMatches(int x, int y, int rgb, int tolerance)
    {
        uint pixel = ReadScreenPixel(x, y);
        if (pixel == 0xFFFFFFFF) return false;
        int r = (int)(pixel & 0xFF);
        int g = (int)((pixel >> 8) & 0xFF);
        int b = (int)((pixel >> 16) & 0xFF);
        int er = (rgb >> 16) & 0xFF;
        int eg = (rgb >> 8) & 0xFF;
        int eb = rgb & 0xFF;
        return Math.Abs(r - er) <= tolerance && Math.Abs(g - eg) <= tolerance && Math.Abs(b - eb) <= tolerance;
    }

    /// <summary>Plays macro steps to every target window. WaitColor steps poll the absolute screen pixel.</summary>
    public static async Task PlayMacroAsync(MacroDefinition macro, IReadOnlyList<IntPtr> targets,
        CancellationToken ct = default)
    {
        var valid = targets.Where(t => t != IntPtr.Zero).Distinct().ToList();
        if (valid.Count == 0) return;

        foreach (var step in macro.Steps)
        {
            ct.ThrowIfCancellationRequested();
            int delay = Math.Clamp(step.DelayMs, 0, 600_000);
            if (delay > 0) await Task.Delay(delay, ct).ConfigureAwait(false);

            switch (step.Type)
            {
                case "Key":
                    foreach (var h in valid) PostKeyDown(h, step.Vk);
                    break;
                case "KeyUp":
                    foreach (var h in valid) PostKeyUp(h, step.Vk);
                    break;
                case "MouseDown":
                    foreach (var h in valid)
                    {
                        if (!Valid(h) || !GetClientRect(h, out var rc) || rc.Width <= 0 || rc.Height <= 0) continue;
                        int x = Math.Clamp((int)Math.Round(rc.Width * step.XPercent / 100.0), 0, rc.Width - 1);
                        int y = Math.Clamp((int)Math.Round(rc.Height * step.YPercent / 100.0), 0, rc.Height - 1);
                        PostMouseDown(h, x, y, step.Button);
                    }
                    break;
                case "MouseUp":
                    foreach (var h in valid)
                    {
                        if (!Valid(h) || !GetClientRect(h, out var rc) || rc.Width <= 0 || rc.Height <= 0) continue;
                        int x = Math.Clamp((int)Math.Round(rc.Width * step.XPercent / 100.0), 0, rc.Width - 1);
                        int y = Math.Clamp((int)Math.Round(rc.Height * step.YPercent / 100.0), 0, rc.Height - 1);
                        PostMouseUp(h, x, y, step.Button);
                    }
                    break;
                case "Wheel":
                    foreach (var h in valid) PostWheel(h, step.WheelDelta, step.XPercent, step.YPercent);
                    break;
                case "WaitColor":
                    if (step.ScreenX == 0 && step.ScreenY == 0) break;
                    var timeout = Math.Clamp(step.TimeoutMs, 100, 600_000);
                    var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
                    while (DateTime.UtcNow < deadline)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (PixelMatches(step.ScreenX, step.ScreenY, step.Color, Math.Max(0, step.Tolerance))) break;
                        await Task.Delay(100, ct).ConfigureAwait(false);
                    }
                    break;
            }
        }
    }
}

/// <summary>Low-level keyboard + mouse hooks on the installing thread (needs a message loop).</summary>
public sealed class InputHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int LLKHF_INJECTED = 0x10;
    private const int LLMHF_INJECTED = 0x01;

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public Automation.POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookExW(int idHook, LowLevelProc lpfn, IntPtr hMod, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? name);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    private readonly LowLevelProc _keyboardProc;
    private readonly LowLevelProc _mouseProc;
    private IntPtr _kbHook;
    private IntPtr _mouseHook;
    private readonly int _ownPid = Environment.ProcessId;
    private bool _disposed;

    /// <summary>(vk, isDown) — global hotkeys F6..F10 are filtered out.</summary>
    public event Action<int, bool>? KeyEvent;
    /// <summary>(screenX, screenY, button: 1 left / 2 right, isDown)</summary>
    public event Action<int, int, int, bool>? MouseEvent;

    public bool Installed => _kbHook != IntPtr.Zero || _mouseHook != IntPtr.Zero;

    public InputHook()
    {
        _keyboardProc = KeyboardProc;
        _mouseProc = MouseProc;
    }

    public void Install()
    {
        if (_disposed) return;
        var mod = GetModuleHandleW(null);
        if (_kbHook == IntPtr.Zero) _kbHook = SetWindowsHookExW(WH_KEYBOARD_LL, _keyboardProc, mod, 0);
        if (_mouseHook == IntPtr.Zero) _mouseHook = SetWindowsHookExW(WH_MOUSE_LL, _mouseProc, mod, 0);
    }

    public void Uninstall()
    {
        if (_kbHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_kbHook);
            _kbHook = IntPtr.Zero;
        }
        if (_mouseHook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
    }

    private bool OwnWindowFocused()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return true;
        GetWindowThreadProcessId(fg, out var pid);
        return pid == _ownPid;
    }

    private IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int vk = (int)info.vkCode;
                bool injected = (info.flags & LLKHF_INJECTED) != 0;
                bool hotkey = vk is >= 0x75 and <= 0x79; // F6..F10
                if (!injected && !hotkey && !OwnWindowFocused())
                {
                    if (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN)
                        KeyEvent?.Invoke(vk, true);
                    else if (wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP)
                        KeyEvent?.Invoke(vk, false);
                }
            }
            catch { /* never break the hook chain */ }
        }
        return CallNextHookEx(_kbHook, nCode, wParam, lParam);
    }

    private IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            try
            {
                var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                bool injected = (info.flags & LLMHF_INJECTED) != 0;
                if (!injected && !OwnWindowFocused())
                {
                    int msg = wParam.ToInt32();
                    if (msg == WM_LBUTTONDOWN) MouseEvent?.Invoke(info.pt.X, info.pt.Y, 1, true);
                    else if (msg == WM_LBUTTONUP) MouseEvent?.Invoke(info.pt.X, info.pt.Y, 1, false);
                    else if (msg == WM_RBUTTONDOWN) MouseEvent?.Invoke(info.pt.X, info.pt.Y, 2, true);
                    else if (msg == WM_RBUTTONUP) MouseEvent?.Invoke(info.pt.X, info.pt.Y, 2, false);
                }
            }
            catch { /* never break the hook chain */ }
        }
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Uninstall();
    }
}

/// <summary>Records key + mouse click steps relative to a target Roblox window.</summary>
public sealed class MacroRecorder : IDisposable
{
    private readonly InputHook _hook = new();
    private readonly IntPtr _target;
    private readonly List<MacroStep> _steps = new();
    private DateTime _lastUtc;

    public bool Active { get; private set; }
    public IntPtr TargetHwnd => _target;
    public int StepCount => _steps.Count;

    public MacroRecorder(IntPtr targetHwnd)
    {
        _target = targetHwnd;
    }

    public void Start()
    {
        if (Active) return;
        _steps.Clear();
        _lastUtc = DateTime.UtcNow;
        _hook.KeyEvent += OnKey;
        _hook.MouseEvent += OnMouse;
        _hook.Install();
        Active = _hook.Installed;
    }

    public MacroDefinition Stop(string name)
    {
        if (!Active) return new MacroDefinition { Name = name, Steps = new List<MacroStep>() };
        Active = false;
        _hook.KeyEvent -= OnKey;
        _hook.MouseEvent -= OnMouse;
        _hook.Uninstall();

        if (_steps.Count > 0)
        {
            // The last key may be a key-down whose key-up arrives after Stop; keep data as recorded.
        }
        return new MacroDefinition
        {
            Id = Guid.NewGuid(),
            Name = string.IsNullOrWhiteSpace(name) ? "Macro " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") : name,
            UpdatedUtc = DateTime.UtcNow,
            Steps = _steps.Select(CloneStep).ToList(),
        };
    }

    private static MacroStep CloneStep(MacroStep s) => new()
    {
        DelayMs = s.DelayMs, Type = s.Type, Vk = s.Vk, XPercent = s.XPercent, YPercent = s.YPercent,
        Button = s.Button, WheelDelta = s.WheelDelta, ScreenX = s.ScreenX, ScreenY = s.ScreenY,
        Color = s.Color, Tolerance = s.Tolerance, TimeoutMs = s.TimeoutMs,
    };

    private int NextDelay()
    {
        var now = DateTime.UtcNow;
        int delay = (int)Math.Clamp((now - _lastUtc).TotalMilliseconds, 0, 600_000);
        _lastUtc = now;
        return delay;
    }

    private void OnKey(int vk, bool down)
    {
        if (!Active) return;
        _steps.Add(new MacroStep
        {
            DelayMs = NextDelay(),
            Type = down ? "Key" : "KeyUp",
            Vk = vk,
        });
    }

    private void OnMouse(int screenX, int screenY, int button, bool down)
    {
        if (!Active) return;
        var (xp, yp) = Automation.ScreenToClientPercent(_target, screenX, screenY);
        _steps.Add(new MacroStep
        {
            DelayMs = NextDelay(),
            Type = down ? "MouseDown" : "MouseUp",
            XPercent = xp,
            YPercent = yp,
            Button = button == 2 ? "Right" : "Left",
            ScreenX = screenX,
            ScreenY = screenY,
        });
    }

    public void Dispose()
    {
        _hook.Dispose();
        Active = false;
    }
}

/// <summary>Broadcasts key presses made in the focused Roblox client to all other active clients.</summary>
public sealed class InputClone : IDisposable
{
    private readonly InputHook _hook = new();
    private readonly Func<IReadOnlyList<IntPtr>> _targets;

    public bool Active { get; private set; }
    public int LastBroadcastCount { get; private set; }

    public InputClone(Func<IReadOnlyList<IntPtr>> targets)
    {
        _targets = targets;
        _hook.KeyEvent += OnKey;
    }

    public void Start()
    {
        if (Active) return;
        _hook.Install();
        Active = _hook.Installed;
    }

    public void Stop()
    {
        if (!Active) return;
        _hook.Uninstall();
        Active = false;
    }

    private void OnKey(int vk, bool down)
    {
        if (!Active) return;
        var targets = _targets();
        if (targets.Count == 0) return;
        foreach (var h in targets)
        {
            if (!Native.IsWindow(h)) continue;
            if (down) Automation.PostKeyDown(h, vk);
            else Automation.PostKeyUp(h, vk);
        }
        LastBroadcastCount = targets.Count;
    }

    public void Dispose()
    {
        _hook.Dispose();
        Active = false;
    }
}
