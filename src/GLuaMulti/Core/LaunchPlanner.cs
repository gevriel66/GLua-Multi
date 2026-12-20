using System.Text.RegularExpressions;

namespace GLuaMulti.Core;

public enum PrivateSplitMode
{
    Balanced,
    MaxPerServer,
    OnePerLine,
}

public sealed record ParsedTarget(long? PlaceId, string? JobId, string? PrivateServerLink, string? FollowUserId);

/// <summary>Pure planning helpers for Play Hub: target parsing, multi-private split, and launch waves.</summary>
public static class LaunchPlanner
{
    public const string SplitBalanced = "Balanced";
    public const string SplitMaxPerServer = "MaxPerServer";
    public const string SplitOnePerLine = "OnePerLine";
    public static readonly string[] SplitModes = { SplitBalanced, SplitMaxPerServer, SplitOnePerLine };

    public static PrivateSplitMode ParseSplitMode(string? value) => value switch
    {
        SplitMaxPerServer => PrivateSplitMode.MaxPerServer,
        SplitOnePerLine => PrivateSplitMode.OnePerLine,
        _ => PrivateSplitMode.Balanced,
    };

    /// <summary>
    /// Assigns accounts to private server links.
    /// Balanced: spread as evenly as possible (round-robin).
    /// MaxPerServer: fill each server up to maxPerServer before moving on; extra accounts stay unassigned.
    /// OnePerLine: account i gets link i; extra accounts stay unassigned.
    /// </summary>
    public static Dictionary<Guid, string> SplitPrivateLinks(IReadOnlyList<Guid> accountIds,
        IReadOnlyList<string> links, string splitMode, int maxPerServer)
    {
        var clean = links.Select(l => (l ?? "").Trim()).Where(l => l.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var result = new Dictionary<Guid, string>();
        if (clean.Count == 0 || accountIds.Count == 0) return result;

        var mode = ParseSplitMode(splitMode);
        int cap = Math.Max(1, maxPerServer);

        if (mode == PrivateSplitMode.OnePerLine)
        {
            int n = Math.Min(accountIds.Count, clean.Count);
            for (int i = 0; i < n; i++) result[accountIds[i]] = clean[i];
            return result;
        }

        if (mode == PrivateSplitMode.MaxPerServer)
        {
            int idx = 0;
            foreach (var link in clean)
            {
                for (int placed = 0; placed < cap && idx < accountIds.Count; placed++, idx++)
                    result[accountIds[idx]] = link;
                if (idx >= accountIds.Count) break;
            }
            return result;
        }

        // Balanced round-robin
        for (int i = 0; i < accountIds.Count; i++)
            result[accountIds[i]] = clean[i % clean.Count];
        return result;
    }

    public static List<List<T>> BuildWaves<T>(IReadOnlyList<T> items, int waveSize)
    {
        var waves = new List<List<T>>();
        int size = Math.Max(1, waveSize);
        for (int i = 0; i < items.Count; i += size)
            waves.Add(items.Skip(i).Take(size).ToList());
        return waves;
    }

    public static List<string> DistinctSquads(IEnumerable<Models.Account> accounts) =>
        accounts.Select(a => (a.Squad ?? "").Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static readonly Regex PlaceRx = new(@"/games/(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PlaceIdQueryRx = new(@"placeId=(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex JobIdQueryRx = new(@"(?:jobId|gameInstanceId)=([A-Za-z0-9_\-]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex FollowQueryRx = new(@"userId=(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Parses a numeric place ID, a roblox.com experience URL, or a private server invite/share link.</summary>
    public static ParsedTarget ParseTargetInput(string? input)
    {
        var s = (input ?? "").Trim();
        if (s.Length == 0) return new ParsedTarget(null, null, null, null);

        if (long.TryParse(s, out var numeric) && numeric > 0)
            return new ParsedTarget(numeric, null, null, null);

        // Explicit job ID syntax "placeId|jobId"
        var pipe = s.IndexOf('|');
        if (pipe > 0 && long.TryParse(s[..pipe], out var pipePlace) && pipePlace > 0)
            return new ParsedTarget(pipePlace, s[(pipe + 1)..].Trim(), null, null);

        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri))
        {
            // Bare private server link code or share code
            if (Regex.IsMatch(s, @"^[A-Za-z0-9_\-]{8,}$"))
                return new ParsedTarget(null, null, s, null);
            return new ParsedTarget(null, null, null, null);
        }

        var host = uri.Host.ToLowerInvariant();
        if (!host.EndsWith("roblox.com", StringComparison.Ordinal)) return new ParsedTarget(null, null, null, null);

        bool isPrivate = uri.AbsolutePath.Contains("/share", StringComparison.OrdinalIgnoreCase) ||
                         uri.Query.Contains("privateServerLinkCode=", StringComparison.OrdinalIgnoreCase) ||
                         uri.Query.Contains("linkCode=", StringComparison.OrdinalIgnoreCase);
        if (isPrivate) return new ParsedTarget(null, null, s, null);

        long placeId = 0;
        var m = PlaceRx.Match(uri.AbsolutePath);
        if (m.Success) long.TryParse(m.Groups[1].Value, out placeId);
        if (placeId == 0)
        {
            var pm = PlaceIdQueryRx.Match(uri.Query);
            if (pm.Success) long.TryParse(pm.Groups[1].Value, out placeId);
        }
        string? jobId = null;
        var jm = JobIdQueryRx.Match(uri.Query);
        if (jm.Success) jobId = jm.Groups[1].Value;
        string? follow = null;
        if (uri.AbsolutePath.Contains("/users/", StringComparison.OrdinalIgnoreCase) ||
            uri.Query.Contains("followUserId=", StringComparison.OrdinalIgnoreCase))
        {
            var fm = Regex.Match(uri.AbsolutePath + "?" + uri.Query, @"(?:users/|userId=)(\d+)", RegexOptions.IgnoreCase);
            if (fm.Success) follow = fm.Groups[1].Value;
        }
        return new ParsedTarget(placeId > 0 ? placeId : null, jobId, null, follow);
    }

    public static bool LooksLikePrivateLink(string? input) => ParseTargetInput(input).PrivateServerLink != null;
}
