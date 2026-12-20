using System.Runtime.InteropServices;
using System.Text;

namespace GLuaMulti.Core;

/// <summary>Cookie encryption via Windows DPAPI (current-user scope).</summary>
public static class Dpapi
{
    private const uint CRYPTPROTECT_UI_FORBIDDEN = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DATA_BLOB pDataIn, string? szDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref DATA_BLOB pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, uint dwFlags, out DATA_BLOB pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    public static string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        var input = Encoding.UTF8.GetBytes(plain);
        using var pin = new PinnedBuffer(input);
        var blobIn = new DATA_BLOB { cbData = input.Length, pbData = pin.Ptr };
        DATA_BLOB blobOut = default;
        try
        {
            if (!CryptProtectData(ref blobIn, "GLuaMulti.Cookie", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    CRYPTPROTECT_UI_FORBIDDEN, out blobOut))
                throw new InvalidOperationException("DPAPI Protect failed (err " + Marshal.GetLastWin32Error() + ")");
            return Convert.ToBase64String(CopyOut(blobOut));
        }
        finally
        {
            if (blobOut.pbData != IntPtr.Zero) LocalFree(blobOut.pbData);
        }
    }

    public static string Unprotect(string cipherBase64)
    {
        if (string.IsNullOrEmpty(cipherBase64)) return "";
        byte[] cipher;
        try { cipher = Convert.FromBase64String(cipherBase64); }
        catch { return ""; }

        using var pin = new PinnedBuffer(cipher);
        var blobIn = new DATA_BLOB { cbData = cipher.Length, pbData = pin.Ptr };
        DATA_BLOB blobOut = default;
        try
        {
            if (!CryptUnprotectData(ref blobIn, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    CRYPTPROTECT_UI_FORBIDDEN, out blobOut))
                return "";
            return Encoding.UTF8.GetString(CopyOut(blobOut));
        }
        finally
        {
            if (blobOut.pbData != IntPtr.Zero) LocalFree(blobOut.pbData);
        }
    }

    private static byte[] CopyOut(DATA_BLOB blob)
    {
        var result = new byte[blob.cbData];
        Marshal.Copy(blob.pbData, result, 0, blob.cbData);
        return result;
    }

    private sealed class PinnedBuffer : IDisposable
    {
        private readonly GCHandle _handle;
        public IntPtr Ptr { get; }

        public PinnedBuffer(byte[] data)
        {
            _handle = GCHandle.Alloc(data, GCHandleType.Pinned);
            Ptr = _handle.AddrOfPinnedObject();
        }

        public void Dispose() => _handle.Free();
    }
}
