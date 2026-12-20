"""Enumerasi named kernel objects (mutex/event/section/etc) milik RobloxPlayerBeta.

Teknik: NtQuerySystemInformation(SystemExtendedHandleInformation=64) -> ambil handle
milik PID Roblox -> DuplicateHandle ke proses kita -> NtQueryObject(ObjectNameInformation).
"""
import ctypes
import ctypes.wintypes as wt
import subprocess
import sys
import time

CLIENT = os.path.join(os.environ.get("GLUA_MULTI_CLIENT_FOLDER", r"C:\Roblox"), "RobloxPlayerBeta.exe")
CWD = CLIENT.rsplit("\\", 1)[0]

ntdll = ctypes.WinDLL("ntdll", use_last_error=True)
k32 = ctypes.WinDLL("kernel32", use_last_error=True)

ntdll.NtQuerySystemInformation.restype = ctypes.c_uint32
ntdll.NtQuerySystemInformation.argtypes = [wt.ULONG, ctypes.c_void_p, wt.ULONG, ctypes.POINTER(wt.ULONG)]
ntdll.NtQueryObject.restype = ctypes.c_uint32
ntdll.NtQueryObject.argtypes = [wt.HANDLE, wt.ULONG, ctypes.c_void_p, wt.ULONG, ctypes.POINTER(wt.ULONG)]
ntdll.RtlNtStatusToDosError.argtypes = [ctypes.c_uint32]

STATUS_INFO_LENGTH_MISMATCH = 0xC0000004
SystemExtendedHandleInformation = 64
PROCESS_DUP_HANDLE = 0x40
DUPLICATE_SAME_ACCESS = 0x2
ObjectNameInformation = 1
ObjectTypeInformation = 2


class UNICODE_STRING(ctypes.Structure):
    _fields_ = [("Length", wt.USHORT), ("MaximumLength", wt.USHORT), ("Buffer", ctypes.c_void_p)]


class HANDLE_ENTRY(ctypes.Structure):
    _fields_ = [
        ("Object", ctypes.c_void_p),
        ("UniqueProcessId", ctypes.c_size_t),
        ("HandleValue", ctypes.c_size_t),
        ("GrantedAccess", wt.ULONG),
        ("CreatorBackTraceIndex", wt.USHORT),
        ("ObjectTypeIndex", wt.USHORT),
        ("HandleAttributes", wt.ULONG),
        ("Reserved", wt.ULONG),
    ]


def query_handles():
    size = 1 << 20
    buf = ctypes.create_string_buffer(size)
    while True:
        retlen = wt.ULONG(0)
        st = ntdll.NtQuerySystemInformation(SystemExtendedHandleInformation, buf,
                                            size, ctypes.byref(retlen))
        if st == STATUS_INFO_LENGTH_MISMATCH:
            size *= 2
            buf = ctypes.create_string_buffer(size)
            continue
        if st != 0:
            raise OSError(f"NtQuerySystemInformation failed 0x{st:08X} (size={size})")
        break
    count = ctypes.c_size_t.from_buffer(buf, 0).value
    entries = (ctypes.c_byte * (count * ctypes.sizeof(HANDLE_ENTRY))).from_buffer(buf, 16)
    arr = (HANDLE_ENTRY * count).from_buffer(entries)
    return arr


def query_name(handle):
    # Coba beberapa ukuran buffer; NtQueryObject bisa balikin STATUS_INFO_LENGTH_MISMATCH.
    for size in (512, 1024, 4096):
        buf = ctypes.create_string_buffer(size)
        ret = wt.ULONG(0)
        st = ntdll.NtQueryObject(handle, ObjectNameInformation, buf, size, ctypes.byref(ret))
        if st == 0:
            us = UNICODE_STRING.from_buffer(buf)
            if us.Length and us.Buffer:
                return ctypes.wstring_at(us.Buffer, us.Length // 2)
            return ""
        # status pendek-pendek untuk pipe/device: anggap tidak ada nama
    return None


def query_type(handle):
    buf = ctypes.create_string_buffer(1024)
    ret = wt.ULONG(0)
    st = ntdll.NtQueryObject(handle, ObjectTypeInformation, buf, 1024, ctypes.byref(ret))
    if st != 0:
        return "?"
    # OBJECT_TYPE_INFORMATION: UNICODE_STRING TypeName di offset 0
    us = UNICODE_STRING.from_buffer(buf)
    if us.Length and us.Buffer:
        return ctypes.wstring_at(us.Buffer, us.Length // 2)
    return "?"


def enumerate_for_pids(pids):
    k32.OpenProcess.restype = wt.HANDLE
    k32.OpenProcess.argtypes = [wt.DWORD, wt.BOOL, wt.DWORD]
    k32.DuplicateHandle.argtypes = [wt.HANDLE, wt.HANDLE, wt.HANDLE, ctypes.POINTER(wt.HANDLE),
                                    wt.DWORD, wt.BOOL, wt.DWORD]
    k32.CloseHandle.argtypes = [wt.HANDLE]
    my = k32.GetCurrentProcess()

    procs = {}
    for pid in pids:
        h = k32.OpenProcess(PROCESS_DUP_HANDLE, False, pid)
        if h:
            procs[pid] = h
        else:
            print(f"  open process {pid} failed err={ctypes.get_last_error()}")

    arr = query_handles()
    seen = set()
    results = []
    for e in arr:
        pid = e.UniqueProcessId
        if pid not in procs:
            continue
        dup = wt.HANDLE()
        if not k32.DuplicateHandle(procs[pid], e.HandleValue, my, ctypes.byref(dup), 0, False,
                                   DUPLICATE_SAME_ACCESS):
            continue
        name = query_name(dup)
        typ = query_type(dup)
        k32.CloseHandle(dup)
        if name:
            key = (typ, name)
            if key not in seen:
                seen.add(key)
                results.append(key)
    for h in procs.values():
        k32.CloseHandle(h)
    return results


def main():
    p = subprocess.Popen([CLIENT], cwd=CWD)
    print("launched pid", p.pid)
    time.sleep(8)
    if p.poll() is not None:
        print("exited early", p.returncode)
        return
    print("\n== named objects (mutex/event/section/semaphore) ==")
    for typ, name in sorted(enumerate_for_pids([p.pid]), key=lambda x: (x[0], x[1])):
        if typ in ("Mutant", "Event", "Section", "Semaphore", "SymbolicLink", "Directory", "Key"):
            if typ in ("Directory",) and not name.count("\\") > 2:
                continue
            print(f"  [{typ:10}] {name}")
    subprocess.run(["taskkill", "/PID", str(p.pid), "/T", "/F"], capture_output=True)


if __name__ == "__main__":
    main()
