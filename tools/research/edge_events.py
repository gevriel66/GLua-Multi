"""Apakah Roblox membuat ulang ROBLOX_singletonEvent setelah di-deny? Pantau status tiap 200ms."""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
from probe_dacl import deny_all_on  # noqa: E402

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOT1 = os.path.join(CWD, "RobloxPlayerBeta_slot1.exe")
if not os.path.exists(SLOT1):
    os.link(CLIENT, SLOT1)

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]


def probe():
    h = k32.OpenEventW(0x1F0003, False, "ROBLOX_singletonEvent")  # EVENT_ALL_ACCESS
    if h:
        k32.CloseHandle(h)
        return "ACCESSIBLE"
    err = ctypes.get_last_error()
    return {2: "notfound", 5: "denied"}.get(err, f"err{err}")


def monitor(seconds):
    t0 = time.time()
    last = None
    while time.time() - t0 < seconds:
        st = probe()
        if st != last:
            print(f"    t={time.time()-t0:5.2f}s -> {st}")
            last = st
        time.sleep(0.15)
    return last


for cycle in (1, 2):
    print(f"\n=== siklus {cycle} ===")
    p = subprocess.Popen([SLOT1], cwd=CWD)
    t0 = time.time()
    first = None
    while time.time() - t0 < 10:
        st = probe()
        if st == "ACCESSIBLE":
            first = time.time() - t0
            print(f"  event muncul (accessible) t={first:.2f}s")
            break
        time.sleep(0.1)
    if first is None:
        print("  event tidak muncul"); p.kill(); continue
    ok = deny_all_on("ROBLOX_singletonEvent")
    print(f"  deny: {ok}")
    final = monitor(6)
    print(f"  status akhir: {final}, proc alive={p.poll() is None}")
    subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
    time.sleep(2.5)
    print(f"  setelah kill: {probe()}")
