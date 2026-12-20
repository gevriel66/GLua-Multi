"""Cari objek named yang dipakai bareng antara instance lama (orig) dan baru (hardlink slot)."""
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
from enum_handles import enumerate_for_pids  # noqa: E402

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOT2 = os.path.join(CWD, "RobloxPlayerBeta_s2.exe")

SKIP = ("DirectInput", "TermSrvReady", "MaximumCommit", "SM0:", "Wil", "Theme",
        "windows_shell", "ControlAPIEvent", "REGISTRY", "KnownDll", "\\REGISTRY")


def clean(items):
    out = set()
    for typ, name in items:
        if typ not in ("Mutant", "Event", "Section", "Semaphore"):
            continue
        if any(s.lower() in name.lower() for s in SKIP):
            continue
        out.add((typ, name))
    return out


def main():
    p1 = subprocess.Popen([CLIENT], cwd=CWD)
    time.sleep(9)
    print("old pid", p1.pid, "alive", p1.poll() is None)
    o = clean(enumerate_for_pids([p1.pid]))
    print("\n-- objek milik instance lama --")
    for t, n in sorted(o, key=lambda x: (x[0], x[1])):
        print(f"   [{t:8}] {n}")

    p2 = subprocess.Popen([SLOT2], cwd=CWD)
    print("\nnew pid", p2.pid)
    for delay in (1.0, 2.0, 3.0):
        time.sleep(delay if delay == 1.0 else 1.0)
        if p2.poll() is not None:
            print(f"  t~{delay}s: new exited")
            break
        n = clean(enumerate_for_pids([p2.pid]))
        inter = sorted(o & n)
        newonly = sorted(n - o)
        print(f"\n-- t~{delay}s: shared={len(inter)} new_only={len(newonly)} old_alive={p1.poll() is None} --")
        for t, nm in inter:
            print(f"   SHARED [{t:8}] {nm}")
        for t, nm in newonly:
            print(f"   NEW    [{t:8}] {nm}")

    time.sleep(4)
    print("\nfinal: old alive=", p1.poll() is None, " new alive=", p2.poll() is None)
    for p in (p1, p2):
        if p.poll() is None:
            subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)


if __name__ == "__main__":
    if not os.path.exists(SLOT2):
        os.link(CLIENT, SLOT2)
    try:
        main()
    finally:
        if os.path.exists(SLOT2):
            os.remove(SLOT2)
