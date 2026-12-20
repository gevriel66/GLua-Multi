using System.Runtime.InteropServices;

namespace GLuaMulti.Core;

public enum LockResult
{
    /// <summary>Event locked (DACL cleared) by this call.</summary>
    Acquired,
    /// <summary>Event is no longer accessible -> already locked.</summary>
    AlreadyLocked,
    /// <summary>Event does not exist yet (no instance has started).</summary>
    NotFound,
    Error,
}

/// <summary>
/// Multi-instance lock. ROBLOX_singletonEvent is how a new instance asks the old one to close
/// (log: "Received close main window request"). Clearing the event's DACL makes every later
/// instance fail to open it (ACCESS_DENIED), so the handoff never happens.
/// </summary>
public static class SingletonLock
{
    public const string EventName = "ROBLOX_singletonEvent";

    public static string LastDetail { get; private set; } = "";

    public static LockResult TryLock()
    {
        // Must open with EVENT_ALL_ACCESS. The object owner always keeps implicit READ_CONTROL and
        // WRITE_DAC even with an empty DACL, so opening with just those rights always succeeds and
        // the lock would never be detected.
        var h = Native.OpenEventW(Native.EVENT_ALL_ACCESS, false, EventName);
        if (h == IntPtr.Zero)
        {
            var err = Marshal.GetLastWin32Error();
            LastDetail = $"open failed err={err}";
            return err switch
            {
                2 => LockResult.NotFound,      // ERROR_FILE_NOT_FOUND
                5 => LockResult.AlreadyLocked, // ERROR_ACCESS_DENIED -> locked
                _ => LockResult.Error,
            };
        }

        try
        {
            var ok = ApplyDenyAll(h);
            var err = ok ? 0 : Marshal.GetLastWin32Error();
            LastDetail = $"open OK, deny={ok}, err={err}";
            return ok ? LockResult.Acquired : LockResult.Error;
        }
        finally
        {
            Native.CloseHandle(h);
        }
    }

    private static bool ApplyDenyAll(IntPtr eventHandle)
    {
        // Empty DACL = no allow ACE -> every access is denied, including the same user.
        var acl = Marshal.AllocHGlobal(64);
        var sd = Marshal.AllocHGlobal(64);
        try
        {
            if (!Native.InitializeAcl(acl, 64, Native.ACL_REVISION)) return false;
            if (!Native.InitializeSecurityDescriptor(sd, Native.SD_REVISION)) return false;
            if (!Native.SetSecurityDescriptorDacl(sd, true, acl, false)) return false;
            return Native.SetKernelObjectSecurity(eventHandle, Native.DACL_SECURITY_INFORMATION, sd);
        }
        finally
        {
            Marshal.FreeHGlobal(acl);
            Marshal.FreeHGlobal(sd);
        }
    }
}
