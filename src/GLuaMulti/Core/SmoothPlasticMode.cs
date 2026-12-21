using System.Text.Json;

namespace GLuaMulti.Core;

/// <summary>
/// "Smooth Plastic" / heavy texture removal. Moves .png/.dds texture files from the client's
/// content\textures and PlatformContent\pc\textures folders into a local backup folder and
/// restores them on demand. Always preserves brdfLUT.dds, wangIndex.dds and the ui folder.
/// Only touches files inside the supplied client folder; nothing is deleted permanently.
/// </summary>
public static class SmoothPlasticMode
{
    public const string BackupFolderName = ".gluamulti-smooth-plastic";
    private const string ManifestName = "manifest.json";
    private static readonly string[] PreservedNames = { "brdfLUT.dds", "wangIndex.dds" };
    private static readonly string[] TextureRoots = { @"content\textures", @"PlatformContent\pc\textures" };

    private sealed class Manifest
    {
        public DateTime CapturedUtc { get; set; }
        public List<string> Files { get; set; } = new();
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static bool IsApplied(string? clientFolder)
    {
        if (string.IsNullOrWhiteSpace(clientFolder)) return false;
        var backup = Path.Combine(clientFolder!, BackupFolderName);
        return File.Exists(Path.Combine(backup, ManifestName));
    }

    public static string? BackupRoot(string? clientFolder) =>
        string.IsNullOrWhiteSpace(clientFolder) ? null : Path.Combine(clientFolder!, BackupFolderName);

    public static bool IsPreserved(string relativePath)
    {
        var rel = relativePath.Replace('/', '\\').TrimStart('\\');
        var name = Path.GetFileName(rel);
        if (PreservedNames.Any(p => p.Equals(name, StringComparison.OrdinalIgnoreCase))) return true;
        var parts = rel.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Any(p => p.Equals("ui", StringComparison.OrdinalIgnoreCase))) return true;
        return false;
    }

    /// <summary>Counts candidate heavy texture files that would be moved (for previews/tests).</summary>
    public static int CountCandidates(string? clientFolder)
    {
        if (string.IsNullOrWhiteSpace(clientFolder) || !Directory.Exists(clientFolder)) return 0;
        int count = 0;
        foreach (var root in TextureRoots)
        {
            var dir = Path.Combine(clientFolder!, root);
            if (!Directory.Exists(dir)) continue;
            foreach (var file in EnumerateTextures(dir))
            {
                var rel = Path.GetRelativePath(clientFolder!, file);
                if (!IsPreserved(rel)) count++;
            }
        }
        return count;
    }

    private static IEnumerable<string> EnumerateTextures(string dir)
    {
        IEnumerable<string> files;
        try { files = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories); }
        catch { yield break; }
        foreach (var file in files)
        {
            string ext;
            try { ext = Path.GetExtension(file); } catch { continue; }
            if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".dds", StringComparison.OrdinalIgnoreCase))
                yield return file;
        }
    }

    public static (bool Ok, string Detail) Apply(string? clientFolder, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(clientFolder))
            return (false, "Client folder is not set.");
        try
        {
            return enabled ? Enable(clientFolder!) : Restore(clientFolder!);
        }
        catch (Exception ex)
        {
            return (false, "Smooth Plastic failed: " + ex.Message);
        }
    }

    private static (bool Ok, string Detail) Enable(string clientFolder)
    {
        var backupRoot = Path.Combine(clientFolder, BackupFolderName);
        int moved = 0, failed = 0;
        Directory.CreateDirectory(backupRoot);
        var manifest = new Manifest { CapturedUtc = DateTime.UtcNow };
        var manifestPath = Path.Combine(backupRoot, ManifestName);
        bool hadManifest = File.Exists(manifestPath);
        if (hadManifest)
        {
            try
            {
                var prior = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath));
                if (prior != null)
                {
                    manifest = prior;
                    manifest.Files ??= new List<string>();
                }
            }
            catch { manifest.Files = new List<string>(); }
        }
        var already = new HashSet<string>(manifest.Files, StringComparer.OrdinalIgnoreCase);

        foreach (var root in TextureRoots)
        {
            var dir = Path.Combine(clientFolder, root);
            if (!Directory.Exists(dir)) continue;
            foreach (var file in EnumerateTextures(dir))
            {
                var rel = Path.GetRelativePath(clientFolder, file);
                if (IsPreserved(rel)) continue;
                var dest = Path.Combine(backupRoot, rel);
                try
                {
                    if (!File.Exists(file)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    if (File.Exists(dest)) File.Delete(dest);
                    File.Move(file, dest);
                    moved++;
                    if (already.Add(rel)) manifest.Files.Add(rel);
                }
                catch
                {
                    failed++;
                }
            }
        }

        // Remove now-empty texture subdirectories (never the preserved ui folder or its parents).
        foreach (var root in TextureRoots)
        {
            var dir = Path.Combine(clientFolder, root);
            if (Directory.Exists(dir)) PruneEmptyDirs(dir, clientFolder);
        }

        if (moved == 0 && failed > 0 && !hadManifest)
        {
            // Nothing could be moved (files locked); leave no manifest so the next launch retries.
            try
            {
                if (Directory.Exists(backupRoot) && !Directory.EnumerateFileSystemEntries(backupRoot).Any())
                    Directory.Delete(backupRoot);
            }
            catch { /* ignore */ }
            return (false, $"Smooth Plastic: {failed} texture file(s) are in use; close running clients and try again.");
        }

        manifest.CapturedUtc = DateTime.UtcNow;
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOpts));
        string detail = moved == 0 && failed == 0
            ? "Smooth Plastic: no heavy texture files to remove (already applied or client layout differs)."
            : $"Smooth Plastic: moved {moved} heavy texture file(s) to {BackupFolderName}" +
              (failed > 0 ? $" ({failed} locked/failed)" : "") + "; brdfLUT.dds, wangIndex.dds and ui kept.";
        return (failed == 0 || moved > 0, detail);
    }

    private static void PruneEmptyDirs(string dir, string stopAt)
    {
        try
        {
            foreach (var sub in Directory.EnumerateDirectories(dir, "*", SearchOption.AllDirectories)
                         .OrderByDescending(p => p.Length))
            {
                var name = Path.GetFileName(sub);
                if (name.Equals("ui", StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.EnumerateFileSystemEntries(sub).Any()) continue;
                Directory.Delete(sub);
            }
        }
        catch { /* best effort */ }
    }

    public static (bool Ok, string Detail) Restore(string? clientFolder)
    {
        if (string.IsNullOrWhiteSpace(clientFolder))
            return (false, "Client folder is not set.");
        var backupRoot = Path.Combine(clientFolder!, BackupFolderName);
        if (!Directory.Exists(backupRoot))
            return (true, "Smooth Plastic not active.");

        int restored = 0, failed = 0;
        var manifestPath = Path.Combine(backupRoot, ManifestName);
        var rels = new List<string>();
        if (File.Exists(manifestPath))
        {
            try
            {
                var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath));
                if (manifest?.Files != null) rels.AddRange(manifest.Files);
            }
            catch { /* fall back to walking the backup tree */ }
        }
        if (rels.Count == 0)
        {
            foreach (var file in Directory.EnumerateFiles(backupRoot, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(backupRoot, file);
                if (rel.Equals(ManifestName, StringComparison.OrdinalIgnoreCase)) continue;
                rels.Add(rel);
            }
        }

        foreach (var rel in rels)
        {
            var src = Path.Combine(backupRoot, rel);
            var dest = Path.Combine(clientFolder!, rel);
            try
            {
                if (!File.Exists(src)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                if (!File.Exists(dest)) File.Copy(src, dest, overwrite: false);
                File.Delete(src);
                restored++;
            }
            catch
            {
                failed++;
            }
        }

        if (failed == 0)
        {
            try
            {
                foreach (var file in Directory.EnumerateFiles(backupRoot, "*", SearchOption.AllDirectories))
                {
                    var rel = Path.GetRelativePath(backupRoot, file);
                    if (rel.Equals(ManifestName, StringComparison.OrdinalIgnoreCase)) continue;
                    File.Delete(file);
                }
                Directory.Delete(backupRoot, recursive: true);
            }
            catch { /* left-over empty folders are harmless */ }
        }

        return (failed == 0,
            $"Smooth Plastic restored {restored} texture file(s)" + (failed > 0 ? $" ({failed} failed)" : "") + ".");
    }
}
