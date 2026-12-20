using System.Net;
using System.Text;
using System.Text.Json;

namespace GLuaMulti.Core;

public sealed record PlaceInfo(long PlaceId, long UniverseId, string Name, string Creator);
public sealed record ServerInfo(string Id, int Playing, int MaxPlayers, int? Ping, int? Fps);
public sealed record UserPresence(int UserId, int PresenceType, long? PlaceId, string? GameId);

/// <summary>Official Roblox web endpoints used by Play Hub, Server Radar and the presence watchdog.</summary>
public static class RobloxApi
{
    public static async Task<PlaceInfo> ResolvePlaceAsync(string input, string? cookie = null, string? proxy = null,
        CancellationToken ct = default)
    {
        var parsed = LaunchPlanner.ParseTargetInput(input);
        long placeId = parsed.PlaceId ?? 0;
        if (placeId == 0 && !string.IsNullOrEmpty(parsed.PrivateServerLink) && !string.IsNullOrEmpty(cookie))
        {
            var resolved = await RobloxAuth.ResolvePrivateServerAsync(parsed.PrivateServerLink!, cookie!, ct, proxy).ConfigureAwait(false);
            placeId = resolved.PlaceId;
        }
        if (placeId <= 0) throw new RobloxAuthException("Enter a place ID, roblox.com/games/... URL or private server link.");
        return await GetPlaceAsync(placeId, cookie, proxy, ct).ConfigureAwait(false);
    }

    public static async Task<PlaceInfo> GetPlaceAsync(long placeId, string? cookie = null, string? proxy = null,
        CancellationToken ct = default)
    {
        var client = RobloxHttp.Client(proxy);
        long universeId = 0;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://apis.roblox.com/universes/v1/places/{placeId}/universe");
            if (!string.IsNullOrEmpty(cookie)) req.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + RobloxAuth.NormalizeCookie(cookie!));
            using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("universeId", out var u) && u.TryGetInt64(out var uid)) universeId = uid;
            }
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new RobloxAuthException("Timed out while contacting Roblox.");
        }

        string name = $"Place {placeId}";
        string creator = "";
        if (universeId > 0)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, $"https://games.roblox.com/v1/games?universeIds={universeId}");
                using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                    if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
                    {
                        var g = data[0];
                        if (g.TryGetProperty("name", out var n) && n.GetString() is { Length: > 0 } gn) name = gn;
                        if (g.TryGetProperty("creator", out var c) && c.TryGetProperty("name", out var cn) && cn.GetString() is { Length: > 0 } cc) creator = cc;
                    }
                }
            }
            catch
            {
                // Place name is decorative; keep the fallback label.
            }
        }
        return new PlaceInfo(placeId, universeId, name, creator);
    }

    public static async Task<long> GetUniverseIdAsync(long placeId, string? cookie = null, string? proxy = null,
        CancellationToken ct = default)
    {
        var info = await GetPlaceAsync(placeId, cookie, proxy, ct).ConfigureAwait(false);
        return info.UniverseId;
    }

    /// <summary>Fetches public servers for a place (requires a valid account cookie in practice).</summary>
    public static async Task<List<ServerInfo>> GetServersAsync(long placeId, string cookie, string? proxy = null,
        CancellationToken ct = default)
    {
        var ck = RobloxAuth.NormalizeCookie(cookie);
        if (ck.Length < 20) throw new RobloxAuthException("A valid Roblox account cookie is required for Server Radar.");
        var universeId = await GetUniverseIdAsync(placeId, ck, proxy, ct).ConfigureAwait(false);
        if (universeId <= 0) throw new RobloxAuthException("Could not resolve the experience universe ID.");

        var client = RobloxHttp.Client(proxy);
        var url = $"https://games.roblox.com/v1/games/{universeId}/servers/Public?limit=100&excludeFullGames=false&sortOrder=Asc";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + ck);
        req.Headers.TryAddWithoutValidation("Referer", "https://www.roblox.com/");
        using var resp = await client.SendAsync(req, ct).ConfigureAwait(false);
        var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (resp.StatusCode == HttpStatusCode.Unauthorized) throw new RobloxAuthException("Cookie is invalid or expired (401).");
        if (!resp.IsSuccessStatusCode) throw new RobloxAuthException($"Server list request failed (HTTP {(int)resp.StatusCode}).");

        var list = new List<ServerInfo>();
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in data.EnumerateArray())
                {
                    var id = s.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                    if (string.IsNullOrEmpty(id)) continue;
                    int playing = IntProp(s, "playing");
                    int max = IntProp(s, "maxPlayers");
                    int? ping = IntPropOrNull(s, "ping");
                    int? fps = IntPropOrNull(s, "fps");
                    list.Add(new ServerInfo(id!, playing, max, ping, fps));
                }
            }
        }
        catch (JsonException)
        {
            throw new RobloxAuthException("Roblox returned an invalid server list.");
        }
        return list;
    }

    /// <summary>Presence lookup for the watchdog. Returns an empty map on any failure (best effort).</summary>
    public static async Task<Dictionary<long, UserPresence>> GetPresencesAsync(IReadOnlyList<long> userIds,
        string cookie, string? proxy = null, CancellationToken ct = default)
    {
        var result = new Dictionary<long, UserPresence>();
        if (userIds.Count == 0) return result;
        var ck = RobloxAuth.NormalizeCookie(cookie);
        if (ck.Length < 20) return result;

        var client = RobloxHttp.Client(proxy);
        var json = JsonSerializer.Serialize(new { userIds });
        const string url = "https://presence.roblox.com/v1/presence/users";
        try
        {
            using var resp = await SendJsonWithCsrfAsync(client, HttpMethod.Post, url, ck, json, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return result;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
            if (!doc.RootElement.TryGetProperty("userPresences", out var arr) || arr.ValueKind != JsonValueKind.Array) return result;
            foreach (var p in arr.EnumerateArray())
            {
                int uid = IntProp(p, "userId");
                int type = IntProp(p, "userPresenceType");
                long? place = LongPropOrNull(p, "placeId");
                string? gameId = p.TryGetProperty("gameId", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString() : null;
                if (uid > 0) result[uid] = new UserPresence(uid, type, place, gameId);
            }
        }
        catch
        {
            // Presence endpoint is rate-limited / flaky; the watchdog treats failure as "unknown".
        }
        return result;
    }

    private static async Task<HttpResponseMessage> SendJsonWithCsrfAsync(HttpClient client, HttpMethod method,
        string url, string cookie, string json, CancellationToken ct)
    {
        HttpRequestMessage New(string? csrf)
        {
            var r = new HttpRequestMessage(method, url);
            r.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + cookie);
            r.Headers.TryAddWithoutValidation("Referer", "https://www.roblox.com/");
            r.Headers.TryAddWithoutValidation("Origin", "https://www.roblox.com");
            if (!string.IsNullOrEmpty(csrf)) r.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
            r.Content = new StringContent(json, Encoding.UTF8, "application/json");
            return r;
        }

        var first = New(null);
        var resp = await client.SendAsync(first, ct).ConfigureAwait(false);
        if (resp.StatusCode != HttpStatusCode.Forbidden)
        {
            first.Dispose();
            return resp;
        }
        var csrf = resp.Headers.TryGetValues("x-csrf-token", out var v) ? v.FirstOrDefault() : null;
        first.Dispose();
        resp.Dispose();
        if (string.IsNullOrEmpty(csrf)) return new HttpResponseMessage(HttpStatusCode.Forbidden);
        var retry = New(csrf);
        var resp2 = await client.SendAsync(retry, ct).ConfigureAwait(false);
        retry.Dispose();
        return resp2;
    }

    private static int IntProp(JsonElement e, string name) =>
        e.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var v) ? v : 0;

    private static int? IntPropOrNull(JsonElement e, string name) =>
        e.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var v) ? v : null;

    private static long? LongPropOrNull(JsonElement e, string name) =>
        e.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out var v) && v > 0 ? v : null;
}
