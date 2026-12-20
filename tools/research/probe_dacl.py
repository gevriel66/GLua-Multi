"""Tes: deny akses ke ROBLOX_singletonEvent (DACL kosong) setelah instance lama jalan,
lalu launch hardlink slot -> apakah instance baru gagal sinyal tutup & keduanya hidup?"""
import ctypes
import ctypes.wintypes as wt
import os
import subprocess
import time

CWD = os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox")
CLIENT = os.path.join(CWD, "RobloxPlayerBeta.exe")
SLOT2 = os.path.join(CWD, "RobloxPlayerBeta_s2.exe")

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
adv = ctypes.WinDLL("advapi32", use_last_error=True)

k32.OpenEventW.restype = wt.HANDLE
k32.OpenEventW.argtypes = [wt.DWORD, wt.BOOL, wt.LPCWSTR]
k32.CloseHandle.argtypes = [wt.HANDLE]
k32.CreateEventW.restype = wt.HANDLE
k32.CreateEventW.argtypes = [wt.LPVOID, wt.BOOL, wt.BOOL, wt.LPCWSTR]

adv.InitializeAcl.argtypes = [ctypes.c_void_p, wt.DWORD, wt.DWORD]
adv.InitializeSecurityDescriptor.argtypes = [ctypes.c_void_p, wt.DWORD]
adv.SetSecurityDescriptorDacl.argtypes = [ctypes.c_void_p, wt.BOOL, ctypes.c_void_p, wt.BOOL]
adv.SetKernelObjectSecurity.argtypes = [wt.HANDLE, wt.DWORD, ctypes.c_void_p]

EVENT_ALL_ACCESS = 0x1F0003
WRITE_DAC = 0x00040000
READ_CONTROL = 0x00020000
DACL_SECURITY_INFORMATION = 0x00000004
SE_KERNEL_OBJECT = 6
ACL_REVISION = 2


def deny_all_on(name):
    h = k32.OpenEventW(WRITE_DAC | READ_CONTROL, False, name)
    if not h:
        print(f"  OpenEvent(WIN_DAC) gagal err={ctypes.get_last_error()}")
        return None
    acl = ctypes.create_string_buffer(64)
    if not adv.InitializeAcl(acl, 64, ACL_REVISION):
        print("  InitializeAcl gagal", ctypes.get_last_error()); return None
    sd = ctypes.create_string_buffer(64)
    if not adv.InitializeSecurityDescriptor(sd, 1):
        print("  InitSD gagal", ctypes.get_last_error()); return None
    if not adv.SetSecurityDescriptorDacl(sd, True, ctypes.cast(acl, ctypes.c_void_p), False):
        print("  SetSDDacl gagal", ctypes.get_last_error()); return None
    ok = adv.SetKernelObjectSecurity(h, DACL_SECURITY_INFORMATION, sd)
    err = ctypes.get_last_error()
    k32.CloseHandle(h)
    print(f"  SetKernelObjectSecurity ok={bool(ok)} err={err}")
    return ok


def can_open(name):
    h = k32.OpenEventW(0x0002, False, name)  # EVENT_MODIFY_STATE
    if h:
        k32.CloseHandle(h)
        return True
    return f"gagal err={ctypes.get_last_error()}"


def main():
    p1 = subprocess.Popen([CLIENT], cwd=CWD)
    time.sleep(9)
    print("inst1 alive:", p1.poll() is None)
    print("sebelum: OpenEvent(EVENT_MODIFY_STATE) =", can_open("ROBLOX_singletonEvent"))
    deny_all_on("ROBLOX_singletonEvent")
    print("sesudah: OpenEvent(EVENT_MODIFY_STATE) =", can_open("ROBLOX_singletonEvent"))

    p2 = subprocess.Popen([SLOT2], cwd=CWD)
    print("slot2 launched, observing 18s...")
    row = []
    for i in range(9):
        time.sleep(2)
        row.append(f"{(i+1)*2}s:[{int(p1.poll() is None)}{int(p2.poll() is None)}]")
    print("  " + " ".join(row), " (inst1, inst2)")
    print("  inst1 exit=", p1.poll(), " inst2 exit=", p2.poll())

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
