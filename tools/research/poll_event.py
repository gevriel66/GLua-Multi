"""Poll cepat 20ms: apakah event di-recreate setelah deny (status denied -> accessible berulang)?"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
from probe_dacl import deny_all_on  # noqa: E402

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
SLOT1 = os.path.join(CWD, "RobloxPlayerBeta_slot1.exe")
if not os.path.exists(SLOT1):
    os.link(os.path.join(CWD, "RobloxPlayerBeta.exe"), SLOT1)

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]


def status():
    h = k32.OpenEventW(0x1F0003, False, "ROBLOX_singletonEvent")
    if h:
        k32.CloseHandle(h)
        return "ACC"
    return {2: "none", 5: "deny"}.get(ctypes.get_last_error(), "err")


p = subprocess.Popen([SLOT1], cwd=CWD)
t0 = time.time()
while time.time() - t0 < 10:
    if status() == "ACC":
        break
    time.sleep(0.05)
print("event pertama muncul t=", round(time.time() - t0, 2))
print("deny:", deny_all_on("ROBLOX_singletonEvent"))
last = None
t1 = time.time()
while time.time() - t1 < 5:
    s = status()
    if s != last:
        print(f"  t={time.time()-t1:5.2f} -> {s}")
        last = s
        if s == "ACC":
            deny_all_on("ROBLOX_singletonEvent")
            print("      (di-deny lagi)")
    time.sleep(0.02)
print("proc alive:", p.poll() is None)
subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
