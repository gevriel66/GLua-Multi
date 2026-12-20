using System.Diagnostics;

namespace GLuaMulti.Core;

/// <summary>
/// Client folder + per-slot directory junctions. The client keys its NoReload objects on the
/// full exe path (&lt;path&gt;.mtx / &lt;path&gt;.shm), so every instance needs a different path.
/// Renamed hardlinks are flagged by anti-tamper ("ClientBlockedImage: Blocked DLL" after ~13s),
/// so each slot is a junction to the same folder and keeps the original exe name.
/// </summary>
public sealed class ClientContext
{
    public string Folder { get; }
    public string OriginalExe => Path.Combine(Folder, "RobloxPlayerBeta.exe");
    public bool IsValid => !string.IsNullOrWhiteSpace(Folder) && File.Exists(OriginalExe);

    private static string SlotsRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GLuaMulti", "slots");

    public ClientContext(string folder)
    {
        Folder = (folder ?? "").TrimEnd('\\', '/');
    }

    public string SlotDir(int slot) => Path.Combine(SlotsRoot, $"slot{slot}");

    public string SlotExePath(int slot) => Path.Combine(SlotDir(slot), "RobloxPlayerBeta.exe");

    public string ClientVersion
    {
        get
        {
            if (!IsValid) return "";
            try { return FileVersionInfo.GetVersionInfo(OriginalExe).FileVersion ?? ""; }
            catch { return ""; }
        }
    }

    /// <summary>Ensures the slot junction points at the current client folder and returns the exe path through it.</summary>
    public string EnsureSlot(int slot)
    {
        if (!IsValid) throw new InvalidOperationException("Client folder is not valid (RobloxPlayerBeta.exe not found).");

        var linkDir = SlotDir(slot);
        var linkExe = SlotExePath(slot);
        var targetFolder = Path.GetFullPath(Folder);

        if (Directory.Exists(linkDir))
        {
            var attr = File.GetAttributes(linkDir);
            bool isReparse = (attr & FileAttributes.ReparsePoint) != 0;
            if (isReparse && File.Exists(linkExe) && IsSameFile(linkExe, OriginalExe))
                return linkExe;

            if (!isReparse)
                throw new InvalidOperationException($"Slot path '{linkDir}' exists and is not a junction. Move or delete it first.");

            // stale junction (client folder moved or updated) -> recreate
            RemoveJunction(linkDir);
        }

        Directory.CreateDirectory(SlotsRoot);
        CreateJunction(linkDir, targetFolder);

        if (!File.Exists(linkExe))
            throw new IOException($"Slot junction {slot} was created but '{linkExe}' was not found. Check the client folder.");

        return linkExe;
    }

    private static void CreateJunction(string linkDir, string targetDir)
    {
        // mklink /J is a cmd builtin; junctions need no admin rights.
        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.ArgumentList.Add("/c");
        psi.ArgumentList.Add("mklink");
        psi.ArgumentList.Add("/J");
        psi.ArgumentList.Add(linkDir);
        psi.ArgumentList.Add(targetDir);

        using var p = Process.Start(psi) ?? throw new IOException("Could not run cmd to create the junction.");
        string stdout = p.StandardOutput.ReadToEnd();
        string stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(15000);
        if (p.ExitCode != 0 || !Directory.Exists(linkDir))
            throw new IOException($"Could not create slot junction ('{linkDir}' -> '{targetDir}'): {stdout} {stderr}".Trim());
    }

    private static void RemoveJunction(string linkDir)
    {
        // rmdir on a junction only removes the reparse point; the target folder is untouched.
        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.ArgumentList.Add("/c");
        psi.ArgumentList.Add("rmdir");
        psi.ArgumentList.Add(linkDir);
        using var p = Process.Start(psi);
        if (p != null)
        {
            p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            p.WaitForExit(10000);
        }
        if (Directory.Exists(linkDir))
            throw new IOException($"Could not remove the old junction '{linkDir}'.");
    }

    private static bool IsSameFile(string a, string b)
    {
        if (!Native.TryGetFileId(a, out var va, out var ia)) return false;
        if (!Native.TryGetFileId(b, out var vb, out var ib)) return false;
        return va == vb && ia == ib;
    }
}
