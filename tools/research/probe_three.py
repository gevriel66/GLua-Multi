"""Tes 3 instance dengan teknik deny-DACL pada ROBLOX_singletonEvent + verifikasi window."""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
from probe_dacl import deny_all_on, can_open  # noqa: E402
from verify_two import windows_of  # noqa: E402

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOTS = [os.path.join(CWD, f"RobloxPlayerBeta_s{i}.exe") for i in (2, 3)]

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]


def wait_event(seconds=12):
    t0 = time.time()
    while time.time() - t0 < seconds:
        h = k32.OpenEventW(0x0002, False, "ROBLOX_singletonEvent")  # EVENT_MODIFY_STATE
        if h:
            k32.CloseHandle(h)
            return time.time() - t0
        time.sleep(0.25)
    return None


def main():
    procs = []
    p1 = subprocess.Popen([CLIENT], cwd=CWD)
    procs.append(("orig", p1))
    dt = wait_event()
    print(f"event muncul setelah {dt:.2f}s" if dt is not None else "event TIDAK muncul")
    time.sleep(2.5)  # biar singleton init kelar
    print("deny:", deny_all_on("ROBLOX_singletonEvent"))
    print("cek akses:", can_open("ROBLOX_singletonEvent"))

    time.sleep(1)
    p2 = subprocess.Popen([SLOTS[0]], cwd=CWD); procs.append(("slot2", p2))
    time.sleep(5)
    print("setelah slot2: inst1 alive=", p1.poll() is None)
    p3 = subprocess.Popen([SLOTS[1]], cwd=CWD); procs.append(("slot3", p3))
    time.sleep(10)

    print("\n== hasil setelah 10s ==")
    for name, p in procs:
        ws = windows_of(p.pid)
        print(f"  {name}: pid={p.pid} alive={p.poll() is None} exit={p.poll()} windows={len(ws)}")
        for t, c, h in ws:
            if t or c in ("WINDOWSCLIENT", "Roblox"):
                print(f"      title={t!r} class={c!r}")

    for _, p in procs:
        if p.poll() is None:
            subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
    time.sleep(2)
    print("\nsetelah kill all: cek event =", can_open("ROBLOX_singletonEvent"))


if __name__ == "__main__":
    for s in SLOTS:
        if not os.path.exists(s):
            os.link(CLIENT, s)
    try:
        main()
    finally:
        for s in SLOTS:
            if os.path.exists(s):
                os.remove(s)
