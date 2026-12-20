using System.Text;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>Finds the log file of an instance and tails new lines.</summary>
public static class RobloxLogs
{
    public static string LogsDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");

    private static readonly object Gate = new();
    private static readonly HashSet<string> Assigned = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Drops every prior assignment (called when starting fresh).</summary>
    public static void ResetAssignments(IEnumerable<LiveInstance> live)
    {
        lock (Gate)
        {
            Assigned.Clear();
            foreach (var i in live)
                if (!string.IsNullOrEmpty(i.LogFile)) Assigned.Add(i.LogFile!);
        }
    }

    /// <summary>
    /// Finds the player log created right after <paramref name="startedUtc"/> that is not assigned yet.
    /// Name pattern: &lt;ver&gt;_&lt;timestamp&gt;_Player_&lt;hash&gt;_last.log
    /// </summary>
    public static string? FindLogFor(DateTime startedUtc, int slot = 0)
    {
        try
        {
            var dir = LogsDir;
            if (!Directory.Exists(dir)) return null;

            lock (Gate)
            {
                var candidates = Directory.EnumerateFiles(dir, "*_Player_*.log")
                    .Where(f => !f.Contains("CrashHandler", StringComparison.OrdinalIgnoreCase))
                    .Select(f => new FileInfo(f))
                    .Where(fi => fi.LastWriteTimeUtc >= startedUtc.AddSeconds(-2) &&
                                 fi.CreationTimeUtc >= startedUtc.AddSeconds(-4))
                    .Where(fi => !Assigned.Contains(fi.FullName))
                    .OrderBy(fi => Math.Abs((fi.CreationTimeUtc - startedUtc).TotalMilliseconds))
                    .ToList();

                // Logs created in the same second are told apart by the slot path they mention.
                var best = (slot > 0 ? candidates.FirstOrDefault(fi => MentionsSlot(fi.FullName, slot)) : null)
                           ?? candidates.FirstOrDefault();
                if (best == null) return null;
                Assigned.Add(best.FullName);
                return best.FullName;
            }
        }
        catch
        {
            return null;
        }
    }

    private static bool MentionsSlot(string path, int slot)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var buffer = new byte[Math.Min(fs.Length, 16384)];
            int read = fs.Read(buffer, 0, buffer.Length);
            var text = Encoding.UTF8.GetString(buffer, 0, read);
            return text.Contains($@"\slots\slot{slot}\", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Reads complete new lines since <see cref="LiveInstance.LogOffset"/> and advances the offset.</summary>
    public static List<string> ReadNewLines(LiveInstance inst)
    {
        var result = new List<string>();
        var path = inst.LogFile;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return result;

        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length < inst.LogOffset) inst.LogOffset = 0;       // file truncated/rotated
            if (fs.Length == inst.LogOffset) return result;

            var count = (int)(fs.Length - inst.LogOffset);
            fs.Seek(inst.LogOffset, SeekOrigin.Begin);
            var buf = new byte[count];
            int read = 0;
            while (read < count)
            {
                int n = fs.Read(buf, read, count - read);
                if (n <= 0) break;
                read += n;
            }
            if (read == 0) return result;

            // Only consume up to the last newline; the final line may still be written.
            int lastNl = Array.LastIndexOf(buf, (byte)'\n', read - 1);
            if (lastNl < 0) return result;

            var text = Encoding.UTF8.GetString(buf, 0, lastNl + 1);
            inst.LogOffset += lastNl + 1;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length > 0) result.Add(line);
            }
        }
        catch
        {
            // file locked or removed -> retry on the next tick
        }
        return result;
    }
}
