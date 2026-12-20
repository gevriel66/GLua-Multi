using System.Text.RegularExpressions;

namespace GLuaMulti.Core;

public sealed record RobloxErrorDef(int Code, string Title, bool AutoRejoin, bool KickRelated = false);

/// <summary>
/// Reference catalog of common Roblox disconnect/error codes (best effort, log text changes between
/// client versions) plus a parser for "Error Code 268" style log lines.
/// </summary>
public static class ErrorCatalog
{
    private static readonly RobloxErrorDef[] Defs =
    {
        new(256, "Unknown error", true),
        new(257, "Server connection closed", true),
        new(258, "Connection timed out", true),
        new(259, "Failed to connect to the experience", true),
        new(260, "Disconnected by the server", true),
        new(261, "Experience instance unavailable", true),
        new(262, "Teleport failed", true),
        new(263, "Game is shutting down", true),
        new(264, "Network error", true),
        new(265, "Reconnect requested", true),
        new(266, "Lost connection to the experience", true),
        new(267, "Kicked from the experience", true, KickRelated: true),
        new(268, "Disconnected unexpectedly", true, KickRelated: true),
        new(269, "Rate limited by Roblox", true),
        new(270, "Instance full", true),
        new(271, "Place not available", true),
        new(272, "Update required", false),
        new(273, "Account restricted", false),
        new(274, "Account moderated", false),
        new(275, "Authentication failed", false),
        new(276, "Session expired", true),
        new(277, "Kicked by game script", true, KickRelated: true),
        new(278, "Disconnected for inactivity", true),
        new(279, "Slow connection", true),
        new(280, "Server region blocked", false),
        new(281, "Experience join denied", false),
        new(282, "Client anti-cheat disconnect", false),
        new(283, "Too many connections", true),
        new(284, "Parental controls block", false),
        new(285, "Voice/chat connection lost", true),
        new(286, "Teleport destination unavailable", true),
        new(287, "Server maintenance", true),
    };

    public static IReadOnlyList<RobloxErrorDef> All => Defs;

    public static RobloxErrorDef? Find(int code)
    {
        foreach (var d in Defs)
            if (d.Code == code) return d;
        return null;
    }

    private static readonly Regex[] ParsePatterns =
    {
        new(@"(?:error\s*code|disconnect(?:ed)?\s*(?:code|reason)?|error)\D{0,20}(\d{3})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\bID\s*=\s*(\d{3})\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
    };

    /// <summary>Extracts a 3-digit Roblox error code from a log line, when present.</summary>
    public static int? TryParse(string? line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        if (!line.Contains("error", StringComparison.OrdinalIgnoreCase) &&
            !line.Contains("disconnect", StringComparison.OrdinalIgnoreCase) &&
            !line.Contains("kicked", StringComparison.OrdinalIgnoreCase) &&
            !line.Contains("ID =", StringComparison.Ordinal))
            return null;
        foreach (var rx in ParsePatterns)
        {
            var m = rx.Match(line);
            if (m.Success && int.TryParse(m.Groups[1].Value, out var code) && code >= 200 && code <= 399)
                return code;
        }
        return null;
    }

    public static bool ShouldAutoRejoin(int code, bool rejoinOnKick, bool retryUnexpected = true)
    {
        var def = Find(code);
        if (def == null) return true;
        if (!def.AutoRejoin) return false;
        if (def.KickRelated) return code == 268 ? retryUnexpected : rejoinOnKick;
        return true;
    }

    public static string Describe(int code)
    {
        var def = Find(code);
        return def == null ? $"Error {code} (unknown)" : $"Error {code}: {def.Title}";
    }
}
