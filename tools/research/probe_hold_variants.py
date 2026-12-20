"""Tes kombinasi: holder (event / mutex / keduanya) + hardlink slot, observasi 16 detik."""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOT2 = os.path.join(CWD, "RobloxPlayerBeta_s2.exe")

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.CreateMutexW.restype = wt.HANDLE
k32.CreateMutexW.argtypes = [wt.LPVOID, wt.BOOL, wt.LPCWSTR]
k32.CreateEventW.restype = wt.HANDLE
k32.CreateEventW.argtypes = [wt.LPVOID, wt.BOOL, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]


def variant(label, hold_mutex, hold_event):
    print(f"\n== {label} ==")
    h = []
    if hold_mutex:
        h.append(k32.CreateMutexW(None, False, "ROBLOX_singletonMutex"))
    if hold_event:
        h.append(k32.CreateEventW(None, True, False, "ROBLOX_singletonEvent"))
    p1 = subprocess.Popen([CLIENT], cwd=CWD)
    time.sleep(8)
    print(f"  after 8s: inst1 alive={p1.poll() is None}")
    p2 = subprocess.Popen([SLOT2], cwd=CWD)
    row = []
    for i in range(8):
        time.sleep(2)
        row.append(f"{(i+1)*2}s:[{int(p1.poll() is None)}{int(p2.poll() is None)}]")
    print("  " + " ".join(row) + "   (format 1=alive 0=dead; [inst1,inst2])")
    for p in (p1, p2):
        if p.poll() is None:
            subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
    for x in h:
        k32.CloseHandle(x)
    time.sleep(2)


if __name__ == "__main__":
    if not os.path.exists(SLOT2):
        os.link(CLIENT, SLOT2)
    try:
        variant("V-E: event only held", False, True)
        variant("V-M: mutex only held", True, False)
        variant("V-ME: mutex+event held", True, True)
        variant("V-0: tanpa holder", False, False)
    finally:
        if os.path.exists(SLOT2):
            os.remove(SLOT2)
