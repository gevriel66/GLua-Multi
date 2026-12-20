"""Cek ukuran minimum window Roblox via SetWindowPos."""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
from verify_two import windows_of  # noqa: E402

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")

u32 = ctypes.WinDLL("user32", use_last_error=True)
u32.SetWindowPos.argtypes = [wt.HWND, wt.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_uint]
u32.GetWindowRect.argtypes = [wt.HWND, ctypes.POINTER(wt.RECT)]

subprocess.run(["powershell", "-NoProfile", "-Command",
                "Get-Process -Name RobloxPlayerBeta*,RobloxCrashHandler -ErrorAction SilentlyContinue | Stop-Process -Force"], capture_output=True)
time.sleep(1)

p = subprocess.Popen([CLIENT], cwd=CWD)
hwnd = None
t0 = time.time()
while time.time() - t0 < 15 and not hwnd:
    ws = windows_of(p.pid)
    for t, c, h in ws:
        if c == "WINDOWSCLIENT":
            hwnd = h
    time.sleep(0.3)
print("pid", p.pid, "hwnd", hex(hwnd) if hwnd else None)
time.sleep(1)

for (x, y, cx, cy) in [(0, 0, 960, 516), (960, 0, 640, 516), (0, 0, 640, 400), (0, 0, 500, 300),
                       (0, 0, 816, 516), (0, 0, 960, 638), (0, 0, 1920, 1032), (0, 0, 400, 300)]:
    u32.SetWindowPos(hwnd, None, x, y, cx, cy, 0x0004 | 0x0010 | 0x0040)
    time.sleep(0.4)
    r = wt.RECT()
    ok = u32.GetWindowRect(hwnd, ctypes.byref(r))
    print(f"  req ({x},{y},{cx}x{cy}) -> ok={ok} rect=({r.left},{r.top},{r.right},{r.bottom}) size={r.right-r.left}x{r.bottom-r.top}")

subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
time.sleep(1)
subprocess.run(["powershell", "-NoProfile", "-Command",
                "Get-Process -Name RobloxPlayerBeta*,RobloxCrashHandler -ErrorAction SilentlyContinue | Stop-Process -Force"], capture_output=True)
