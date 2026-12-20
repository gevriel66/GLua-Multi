"""Fase 0: probe perilaku singleton guard RobloxPlayerBeta.exe.

Menguji dua skenario:
  A) tanpa holder  -> apakah instance ke-2 langsung keluar?
  B) dengan holder -> proses kita memegang ROBLOX_singletonMutex + ROBLOX_singletonEvent,
     apakah instance ke-2 tetap jalan?

Hanya memakai API Win32 via ctypes. Tidak menyentuh file client.
"""
import ctypes
import ctypes.wintypes as wt
import subprocess
import sys
import time

CLIENT = os.path.join(os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox"), "RobloxPlayerBeta.exe")

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
u32 = ctypes.WinDLL("user32", use_last_error=True)

ERROR_ALREADY_EXISTS = 183
SYNCHRONIZE = 0x00100000

k32.CreateMutexW.restype = wt.HANDLE
k32.CreateMutexW.argtypes = [wt.LPVOID, wt.BOOL, wt.LPCWSTR]
k32.CreateEventW.restype = wt.HANDLE
k32.CreateEventW.argtypes = [wt.LPVOID, wt.BOOL, wt.BOOL, wt.LPCWSTR]
k32.OpenMutexW.restype = wt.HANDLE
k32.OpenMutexW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]
k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]


def object_exists(kind: str, name: str) -> bool:
    if kind == "mutex":
        h = k32.OpenMutexW(SYNCHRONIZE, False, name)
    else:
        h = k32.OpenEventW(SYNCHRONIZE, False, name)
    if h:
        k32.CloseHandle(h)
        return True
    return False


def snapshot() -> dict:
    return {
        "mutex": object_exists("mutex", "ROBLOX_singletonMutex"),
        "event": object_exists("event", "ROBLOX_singletonEvent"),
    }


def launch(tag: str) -> subprocess.Popen:
    p = subprocess.Popen([CLIENT], cwd=CLIENT.rsplit("\\", 1)[0])
    print(f"  [{tag}] pid={p.pid}")
    return p


def wait_and_report(procs, seconds: float):
    deadline = time.time() + seconds
    while time.time() < deadline:
        for tag, p in procs:
            if p.poll() is not None and not getattr(p, "_reported", False):
                p._reported = True
                print(f"  [{tag}] EXITED code={p.returncode} after {seconds - (deadline - time.time()):.1f}s")
        time.sleep(0.5)
    alive = [(t, p) for t, p in procs if p.poll() is None]
    for t, p in procs:
        if p.poll() is None:
            print(f"  [{t}] STILL RUNNING pid={p.pid}")
    return alive


def kill_all(procs):
    for _, p in procs:
        if p.poll() is None:
            try:
                subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"],
                               capture_output=True, timeout=15)
            except Exception as e:
                print("  kill fail:", e)
    time.sleep(2)


def main():
    print("== objects sebelum tes ==", snapshot())

    print("\n== SKENARIO A: tanpa holder ==")
    a = [("A1", launch("A1"))]
    wait_and_report(a, 6)
    a.append(("A2", launch("A2")))
    alive = wait_and_report(a, 10)
    print(f"  -> hasil A: {len(alive)} proses hidup")
    kill_all(a)
    print("  objects setelah cleanup:", snapshot())

    print("\n== SKENARIO B: dengan holder (mutex+event dipegang) ==")
    m = k32.CreateMutexW(None, True, "ROBLOX_singletonMutex")
    e = k32.CreateEventW(None, True, False, "ROBLOX_singletonEvent")
    print(f"  holder mutex={m} event={e} lastErr={ctypes.get_last_error()}")
    print("  objects sekarang:", snapshot())
    b = [("B1", launch("B1"))]
    wait_and_report(b, 6)
    b.append(("B2", launch("B2")))
    alive = wait_and_report(b, 12)
    print(f"  -> hasil B: {len(alive)} proses hidup")
    kill_all(b)
    if m:
        k32.CloseHandle(m)
    if e:
        k32.CloseHandle(e)


if __name__ == "__main__":
    main()
