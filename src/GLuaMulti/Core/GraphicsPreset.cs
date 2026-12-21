using System.Text.Json;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>
/// Writes Roblox Fast Flags for the graphics presets. Only allowlisted flags are used
/// (devforum.roblox.com "Allowlist for local client configuration via Fast Flags", Sep 2025);
/// unlisted ones are silently ignored by the client anyway.
/// </summary>
public static class GraphicsPreset
{
    public const string Default = "Default";
    public const string Low = "Low";
    public const string Minimal = "Minimal";
    public const string Custom = "Custom";

    public static readonly string[] Presets = { Default, Low, Minimal, Custom };
    public static readonly string[] Renderers = { "Auto", "D3D11", "Vulkan", "OpenGL" };
    /// <summary>Lowered frame caps only; 0 = off/default. Never an unlocker.</summary>
    public static readonly int[] FpsCaps = { 0, 8, 10, 15, 30, 60 };

    public static int NormalizeFpsCap(int cap) => FpsCaps.Contains(cap) ? cap : 0;

    public static string Signature(AppSettings s) => string.Join("|", s.GraphicsPreset, s.GraphicsRenderer,
        s.GraphicsDisableDpiScale, s.CustomRenderQuality, s.CustomTextureLowest, s.CustomDisableMsaa,
        s.CustomDisableGrass, s.CustomPauseVoxelizer, s.CustomGraySky, s.CustomReduceCsgDetail,
        NormalizeFpsCap(s.FpsCap), s.CustomSkipMips, s.CustomDisablePostFx, s.CustomSkipHighResMips,
        s.CustomDisableShadows, s.CustomDisableWind);

    private const string Marker = "_GLuaMultiPreset";
    private const string BackupSuffix = ".gluamulti.bak";

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static (bool Ok, string Detail) Apply(AppSettings settings, ClientContext client)
    {
        var flags = BuildFlags(settings);
        var parts = new List<string>();
        bool allOk = true;

        foreach (var path in TargetPaths(client))
        {
            try
            {
                if (flags.Count == 0) Restore(path);
                else Write(path, flags);
                parts.Add($"{(flags.Count == 0 ? "default" : settings.GraphicsPreset)} -> {path}");
            }
            catch (Exception ex)
            {
                allOk = false;
                parts.Add($"failed: {path} ({ex.Message})");
            }
        }

        return (allOk, string.Join("\n", parts));
    }

    public static Dictionary<string, object> BuildFlags(AppSettings s)
    {
        var flags = new Dictionary<string, object>();
        var preset = LaunchPolicy.NormalizePreset(s.GraphicsPreset);

        if (preset == Low || preset == Minimal)
        {
            AddLowFlags(flags);
            if (preset == Minimal) AddMinimalFlags(flags);
        }
        else if (preset == Custom)
        {
            AddCustomFlags(flags, s);
        }

        switch (s.GraphicsRenderer)
        {
            case "D3D11": flags["FFlagDebugGraphicsPreferD3D11"] = "True"; break;
            case "Vulkan": flags["FFlagDebugGraphicsPreferVulkan"] = "True"; break;
            case "OpenGL": flags["FFlagDebugGraphicsPreferOpenGL"] = "True"; break;
        }

        if (s.GraphicsDisableDpiScale) flags["DFFlagDisableDPIScale"] = "True";
        int fpsCap = NormalizeFpsCap(s.FpsCap);
        if (fpsCap > 0) flags["DFIntTaskSchedulerTargetFps"] = fpsCap.ToString();
        if (flags.Count > 0) flags[Marker] = preset;
        return flags;
    }

    private static void AddLowFlags(Dictionary<string, object> flags)
    {
        flags["DFIntDebugFRMQualityLevelOverride"] = "1";
        flags["DFFlagTextureQualityOverrideEnabled"] = "True";
        flags["DFIntTextureQualityOverride"] = "0";
        flags["FIntDebugForceMSAASamples"] = "0";
        flags["FIntFRMMinGrassDistance"] = "0";
        flags["FIntFRMMaxGrassDistance"] = "0";
        flags["FIntGrassMovementReducedMotionFactor"] = "0";
    }

    private static void AddMinimalFlags(Dictionary<string, object> flags)
    {
        flags["DFFlagDebugPauseVoxelizer"] = "True";
        flags["FFlagDebugSkyGray"] = "True";
        flags["DFIntCSGLevelOfDetailSwitchingDistance"] = "0";
        flags["DFIntCSGLevelOfDetailSwitchingDistanceL12"] = "0";
        flags["DFIntCSGLevelOfDetailSwitchingDistanceL23"] = "0";
        flags["DFIntCSGLevelOfDetailSwitchingDistanceL34"] = "0";
    }

    private static void AddCustomFlags(Dictionary<string, object> flags, AppSettings s)
    {
        flags["DFIntDebugFRMQualityLevelOverride"] = Math.Clamp(s.CustomRenderQuality, 1, 10).ToString();
        if (s.CustomTextureLowest)
        {
            flags["DFFlagTextureQualityOverrideEnabled"] = "True";
            flags["DFIntTextureQualityOverride"] = "0";
        }
        if (s.CustomDisableMsaa) flags["FIntDebugForceMSAASamples"] = "0";
        if (s.CustomDisableGrass)
        {
            flags["FIntFRMMinGrassDistance"] = "0";
            flags["FIntFRMMaxGrassDistance"] = "0";
            flags["FIntGrassMovementReducedMotionFactor"] = "0";
        }
        if (s.CustomPauseVoxelizer) flags["DFFlagDebugPauseVoxelizer"] = "True";
        if (s.CustomGraySky) flags["FFlagDebugSkyGray"] = "True";
        if (s.CustomReduceCsgDetail)
        {
            flags["DFIntCSGLevelOfDetailSwitchingDistance"] = "0";
            flags["DFIntCSGLevelOfDetailSwitchingDistanceL12"] = "0";
            flags["DFIntCSGLevelOfDetailSwitchingDistanceL23"] = "0";
            flags["DFIntCSGLevelOfDetailSwitchingDistanceL34"] = "0";
        }
        if (s.CustomSkipMips) flags["FIntDebugTextureManagerSkipMips"] = "4";
        if (s.CustomDisablePostFx) flags["FFlagDisablePostFx"] = "True";
        if (s.CustomSkipHighResMips)
        {
            flags["DFFlagSkipHighResolutiontextureMipsOnLowMemoryDevices"] = "True";
            flags["DFFlagSkipHighResolutiontextureMipsOnLowMemoryDevices2"] = "True";
        }
        if (s.CustomDisableShadows) flags["FIntRenderShadowIntensity"] = "0";
        if (s.CustomDisableWind) flags["FFlagGlobalWindRendering"] = "False";
    }

    private static IEnumerable<string> TargetPaths(ClientContext client)
    {
        if (client.IsValid)
            yield return Path.Combine(client.Folder, "ClientSettings", "ClientAppSettings.json");

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(local, "Roblox", "ClientSettings", "ClientAppSettings.json");
    }

    private static void Write(string path, Dictionary<string, object> flags)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Back up a user's own file once; never back up a file this app generated itself.
        if (File.Exists(path) && !File.Exists(path + BackupSuffix) &&
            !File.ReadAllText(path).Contains(Marker, StringComparison.Ordinal))
            File.Copy(path, path + BackupSuffix);
        File.WriteAllText(path, JsonSerializer.Serialize(flags, JsonOpts));
    }

    /// <summary>Restores the user's original file (or removes the file we created).</summary>
    private static void Restore(string path)
    {
        var backup = path + BackupSuffix;
        if (File.Exists(backup))
        {
            File.Copy(backup, path, overwrite: true);
            File.Delete(backup);
            return;
        }
        if (File.Exists(path) && File.ReadAllText(path).Contains(Marker, StringComparison.Ordinal))
            File.Delete(path);
    }
}
