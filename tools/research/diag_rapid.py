"""Diagnosa: launch beruntun (tanpa jeda) slot2 & slot3, lihat proses & window setelah 12 dtk."""
import ctypes
import os
import subprocess
import sys
import time

sys.path.insert(0, os.path.dirname(__file__))
from probe_dacl import deny_all_on  # noqa: E402
from verify_two import windows_of  # noqa: E402
import ctypes.wintypes as wt

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOTS = [os.path.join(CWD, f"RobloxPlayerBeta_slot{i}.exe") for i in (2, 3)]

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]

# pastikan hardlink ada
for s in SLOTS:
    if not os.path.exists(s):
        os.link(CLIENT, s)

p1 = subprocess.Popen([CLIENT], cwd=CWD)
t0 = time.time()
while time.time() - t0 < 10:
    h = k32.OpenEventW(0x0002, False, "ROBLOX_singletonEvent")
    if h:
        k32.CloseHandle(h)
        break
    time.sleep(0.1)
print("event muncul di", round(time.time() - t0, 2))
time.sleep(0.4)
print("deny:", deny_all_on("ROBLOX_singletonEvent"))
p2 = subprocess.Popen([SLOTS[0]], cwd=CWD)
p3 = subprocess.Popen([SLOTS[1]], cwd=CWD)
print("pids:", p1.pid, p2.pid, p3.pid)

for t in (4, 8, 12):
    time.sleep(4)
    print(f"\n== t+{t}s ==")
    for nm, p in [("orig", p1), ("slot2", p2), ("slot3", p3)]:
        ws = windows_of(p.pid)
        print(f"  {nm} pid={p.pid} alive={p.poll() is None} windows={len(ws)}", [(t, c) for t, c, h in ws][:3])

print("\n== semua proses RobloxPlayerBeta* ==")
ps = subprocess.run(["powershell", "-NoProfile", "-Command",
                     "Get-Process | Where-Object { $_.ProcessName -like 'RobloxPlayerBeta*' } | "
                     "Select-Object Id,ProcessName,MainWindowHandle,MainWindowTitle | Format-Table -AutoSize | Out-String -Width 200"],
                    capture_output=True, text=True)
print(ps.stdout)

for p in (p1, p2, p3):
    subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)
