"""Verifikasi: 2 instance (path asli + hardlink) benar-benar punya window & log startup penuh."""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOTS = [os.path.join(CWD, f"RobloxPlayerBeta_s{i}.exe") for i in (2, 3)]

u32 = ctypes.WinDLL("user32", use_last_error=True)
u32.EnumWindows.argtypes = [ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM), wt.LPARAM]
u32.GetWindowThreadProcessId.argtypes = [wt.HWND, ctypes.POINTER(wt.DWORD)]
u32.GetWindowTextW.argtypes = [wt.HWND, wt.LPWSTR, ctypes.c_int]
u32.GetClassNameW.argtypes = [wt.HWND, wt.LPWSTR, ctypes.c_int]
u32.IsWindowVisible.argtypes = [wt.HWND]


def windows_of(pid):
    out = []

    @ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)
    def cb(hwnd, _):
        p = wt.DWORD()
        u32.GetWindowThreadProcessId(hwnd, ctypes.byref(p))
        if p.value == pid and u32.IsWindowVisible(hwnd):
            t = ctypes.create_unicode_buffer(256)
            c = ctypes.create_unicode_buffer(256)
            u32.GetWindowTextW(hwnd, t, 256)
            u32.GetClassNameW(hwnd, c, 256)
            out.append((t.value, c.value, hwnd))
        return True

    u32.EnumWindows(cb, 0)
    return out


def log_snapshot():
    d = os.path.join(os.environ["LOCALAPPDATA"], "Roblox", "logs")
    return {f: os.path.getsize(os.path.join(d, f)) for f in os.listdir(d) if f.endswith(".log")}


def main():
    for s in SLOTS:
        if not os.path.exists(s):
            os.link(CLIENT, s)
    before = log_snapshot()

    p1 = subprocess.Popen([CLIENT], cwd=CWD)
    time.sleep(4)
    p2 = subprocess.Popen([SLOTS[0]], cwd=CWD)
    time.sleep(4)
    p3 = subprocess.Popen([SLOTS[1]], cwd=CWD)
    time.sleep(14)

    for name, p in [("orig", p1), ("slot2", p2), ("slot3", p3)]:
        print(f"\n[{name}] pid={p.pid} alive={p.poll() is None} exit={p.poll()}")
        for t, c, h in windows_of(p.pid):
            print(f"    hwnd=0x{h:X} class={c!r} title={t!r}")

    time.sleep(1)
    after = log_snapshot()
    new = [(f, sz) for f, sz in after.items() if f not in before or sz != before[f]]
    print("\nlog baru/berubah:")
    for f, sz in sorted(new, key=lambda x: x[0]):
        print(f"   {sz:>7}  {f}")

    for p in (p1, p2, p3):
        if p.poll() is None:
            subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
    time.sleep(2)
    for s in SLOTS:
        if os.path.exists(s):
            os.remove(s)


if __name__ == "__main__":
    main()
