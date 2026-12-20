"""Eksperimen: directory junction per slot (nama exe tetap RobloxPlayerBeta.exe, path beda).

Cek: (a) apakah junction lolos dari ClientBlockedImage, (b) apakah NoReload detector terpisah,
(c) apakah dua instance (asli + junction) hidup berdampingan setelah deny DACL.
"""
import ctypes
import ctypes.wintypes as wt
import os
import shutil
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
from probe_dacl import deny_all_on  # noqa: E402
from verify_two import windows_of  # noqa: E402

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
LINKS = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), ".slotlinks")
LINK2 = os.path.join(LINKS, "slot2")
LINK2_EXE = os.path.join(LINK2, "RobloxPlayerBeta.exe")

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]


def has_event():
    h = k32.OpenEventW(0x0002, False, "ROBLOX_singletonEvent")
    if h:
        k32.CloseHandle(h)
        return True
    return False


def kill(p):
    if p.poll() is None:
        subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)


def kill_all():
    subprocess.run(["powershell", "-NoProfile", "-Command",
                    "Get-Process -Name RobloxPlayerBeta*,RobloxCrashHandler -ErrorAction SilentlyContinue | Stop-Process -Force"],
                   capture_output=True)


os.makedirs(LINKS, exist_ok=True)
if os.path.isdir(LINK2):
    # hapus junction (rmdir pada junction tidak menghapus target)
    subprocess.run(["cmd", "/c", "rmdir", LINK2], capture_output=True)
if not os.path.exists(LINK2_EXE):
    r = subprocess.run(["cmd", "/c", "mklink", "/J", LINK2, CWD], capture_output=True, text=True)
    print("mklink /J:", r.returncode, r.stdout.strip(), r.stderr.strip())
print("junction exe ada:", os.path.exists(LINK2_EXE))

kill_all()
time.sleep(1)
logdir = os.path.join(os.environ["LOCALAPPDATA"], "Roblox", "logs")
t_start = time.time()

print("\n== launch 1: exe asli ==")
p1 = subprocess.Popen([CLIENT], cwd=CWD)
t0 = time.time()
appeared = False
while time.time() - t0 < 12:
    if has_event():
        appeared = True
        break
    time.sleep(0.1)
print("  event muncul:", appeared, "di", round(time.time() - t0, 2))
print("  deny:", deny_all_on("ROBLOX_singletonEvent"))

print("== launch 2: lewat junction ==")
p2 = subprocess.Popen([LINK2_EXE], cwd=LINK2)
print("  pids:", p1.pid, p2.pid)

for t in (5, 10, 15, 20, 25, 30):
    time.sleep(5)
    w1 = windows_of(p1.pid)
    w2 = windows_of(p2.pid)
    print(f"  t+{t:2d}s orig alive={p1.poll() is None} win={len(w1)} | junction alive={p2.poll() is None} win={len(w2)}")

print("\n== log baru (ClientBlockedImage / NoReload / error) ==")
for fn in sorted(os.listdir(logdir)):
    fp = os.path.join(logdir, fn)
    if not fn.endswith(".log") or os.path.getmtime(fp) < t_start - 1:
        continue
    try:
        txt = open(fp, encoding="utf-8", errors="replace").read().splitlines()
    except OSError:
        continue
    hits = [l for l in txt if any(k in l for k in ("ClientBlockedImage", "NoReload", "Blocked", "singleton", "App No"))]
    if hits:
        print(" ", fn)
        for l in hits[-5:]:
            print("    ", l[:200])

kill(p1)
kill(p2)
time.sleep(1.5)
kill_all()
print("selesai. event masih ada:", has_event())
