"""Fase 0 lanjutan: apakah NoReload detector di-key oleh path exe?

Hipotesis: instance ke-2 keluar karena ketemu <exe-path>.mtx / .shm milik instance 1.
Tes: hardlink exe dengan nama lain (path beda -> objek beda), launch berdampingan.
"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
ALT = os.path.join(CWD, "RobloxPlayerBeta_slot2.exe")

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.CreateMutexW.restype = wt.HANDLE
k32.CreateMutexW.argtypes = [wt.LPVOID, wt.BOOL, wt.LPCWSTR]
k32.CreateEventW.restype = wt.HANDLE
k32.CreateEventW.argtypes = [wt.LPVOID, wt.BOOL, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]


def launch(exe):
    return subprocess.Popen([exe], cwd=CWD)


def kill(procs):
    for p in procs:
        if p.poll() is None:
            subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
    time.sleep(2)


def run(label, use_alt, hold=False):
    print(f"\n== {label} ==")
    handles = []
    if hold:
        handles.append(k32.CreateMutexW(None, True, "ROBLOX_singletonMutex"))
        handles.append(k32.CreateEventW(None, True, False, "ROBLOX_singletonEvent"))

    p1 = launch(CLIENT)
    time.sleep(6)
    print(f"  inst1 alive={p1.poll() is None} code={p1.poll()}")

    p2 = launch(ALT if use_alt else CLIENT)
    time.sleep(9)
    print(f"  inst2 ({'hardlink' if use_alt else 'path sama'}) alive={p2.poll() is None} code={p2.poll()}")

    if p1.poll() is None and p2.poll() is None:
        # cek apakah dua-duanya benar-benar punya window
        out = subprocess.run(
            ["powershell", "-NoProfile", "-Command",
             "Get-Process RobloxPlayerBeta -ErrorAction SilentlyContinue | "
             "Select-Object Id,MainWindowTitle,@{n='WS_MB';e={[int]($_.WorkingSet64/1MB)}} | Format-Table -AutoSize"],
            capture_output=True, text=True)
        print(out.stdout.strip())

    kill([p1, p2])
    for h in handles:
        k32.CloseHandle(h)


if __name__ == "__main__":
    if not os.path.exists(ALT):
        os.link(CLIENT, ALT)
        print("hardlink dibuat:", ALT)
    try:
        run("T1: inst1 path asli, inst2 hardlink, tanpa holder", True, hold=False)
        run("T2: inst1 path asli, inst2 hardlink, dengan holder mutex+event", True, hold=True)
    finally:
        if os.path.exists(ALT):
            os.remove(ALT)
            print("hardlink dihapus")
