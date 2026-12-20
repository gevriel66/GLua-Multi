"""Fase 0 lanjutan: matriks variasi holder.

Varian:
  C) hanya ROBLOX_singletonMutex
  D) hanya ROBLOX_singletonEvent
  E) hanya mutex, dibuat tanpa ownership (bInitialOwner=False)
  F) tanpa holder, tapi instance-1 di-launch dengan -app (cek apakah argumen mengubah perilaku)
"""
import ctypes
import ctypes.wintypes as wt
import subprocess
import time

CLIENT = os.path.join(os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox"), "RobloxPlayerBeta.exe")
CWD = CLIENT.rsplit("\\", 1)[0]

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.CreateMutexW.restype = wt.HANDLE
k32.CreateMutexW.argtypes = [wt.LPVOID, wt.BOOL, wt.LPCWSTR]
k32.CreateEventW.restype = wt.HANDLE
k32.CreateEventW.argtypes = [wt.LPVOID, wt.BOOL, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]
k32.OpenMutexW.restype = wt.HANDLE
k32.OpenMutexW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
SYNCHRONIZE = 0x00100000


def exists_mutex():
    h = k32.OpenMutexW(SYNCHRONIZE, False, "ROBLOX_singletonMutex")
    if h:
        k32.CloseHandle(h)
        return True
    return False


def exists_event():
    h = k32.OpenEventW(SYNCHRONIZE, False, "ROBLOX_singletonEvent")
    if h:
        k32.CloseHandle(h)
        return True
    return False


def kill_pid(pid):
    subprocess.run(["taskkill", "/PID", str(pid), "/T", "/F"], capture_output=True)


def scenario(label, mk_mutex, mk_event, mutex_owner=True):
    print(f"\n== {label} ==")
    handles = []
    if mk_mutex:
        h = k32.CreateMutexW(None, mutex_owner, "ROBLOX_singletonMutex")
        handles.append(h)
    if mk_event:
        h = k32.CreateEventW(None, True, False, "ROBLOX_singletonEvent")
        handles.append(h)
    print(f"  objects: mutex={exists_mutex()} event={exists_event()}")

    procs = []
    p1 = subprocess.Popen([CLIENT], cwd=CWD)
    procs.append(("1", p1))
    time.sleep(5)
    p2 = subprocess.Popen([CLIENT], cwd=CWD)
    procs.append(("2", p2))
    time.sleep(6)
    print(f"  inst1 alive={p1.poll() is None} code={p1.poll()}")
    print(f"  inst2 alive={p2.poll() is None} code={p2.poll()}")
    for _, p in procs:
        if p.poll() is None:
            kill_pid(p.pid)
    for h in handles:
        k32.CloseHandle(h)
    time.sleep(2)
    print(f"  after cleanup: mutex={exists_mutex()} event={exists_event()}")


if __name__ == "__main__":
    scenario("C: mutex only (owned)", True, False)
    scenario("D: event only", False, True)
    scenario("E: mutex only (not owned)", True, False, mutex_owner=False)
