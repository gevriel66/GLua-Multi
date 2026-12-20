"""Cari jeda aman antar-launch: apakah instance lama bertahan tergantung spacing?"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import sys
import time

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOTS = [os.path.join(CWD, f"RobloxPlayerBeta_s{i}.exe") for i in (2, 3, 4)]


def test(spacing: float):
    print(f"\n=== spacing {spacing}s ===")
    procs = []
    p = subprocess.Popen([CLIENT], cwd=CWD)
    procs.append(("orig", p))
    for i, s in enumerate(SLOTS[:2], start=1):
        time.sleep(spacing)
        print(f"  after {time.time():.0f}: {procs[0][0]} alive={procs[0][1].poll() is None}")
        p = subprocess.Popen([s], cwd=CWD)
        procs.append((f"slot{i+1}", p))
    time.sleep(15)
    for name, p in procs:
        print(f"  {name}: alive={p.poll() is None} exit={p.poll()}")
    for _, p in procs:
        if p.poll() is None:
            subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
    time.sleep(2)


def main():
    for s in SLOTS:
        if not os.path.exists(s):
            os.link(CLIENT, s)
    try:
        for spacing in (5, 8, 12):
            test(spacing)
    finally:
        for s in SLOTS:
            if os.path.exists(s):
                os.remove(s)


if __name__ == "__main__":
    main()
