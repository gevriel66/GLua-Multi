using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GLuaMulti.Core;

public sealed class RobloxAuthException : Exception
{
    public RobloxAuthException(string message) : base(message) { }
}

public sealed record AuthUser(long Id, string Name, string DisplayName);

/// <summary>Resolved destination of a private server invite (share link or legacy link code).</summary>
public sealed record PrivateServerTarget(long PlaceId, string? PrivateServerId, string? LinkCode, string? AccessCode);

/// <summary>
/// Cookie based Roblox auth:
///  - account check:   GET  https://users.roblox.com/v1/users/authenticated
///  - auth ticket:     POST https://auth.roblox.com/v1/authentication-ticket (CSRF via 403 header)
///  - share link:      POST https://apis.roblox.com/sharelinks/v1/resolve-link
/// </summary>
public static class RobloxAuth
{

    /// <summary>Accepts a raw cookie with or without the .ROBLOSECURITY= prefix.</summary>
    public static string NormalizeCookie(string raw)
    {
        var s = (raw ?? "").Trim().Trim('"').Trim();
        foreach (var prefix in new[] { ".ROBLOSECURITY=", "ROBLOSECURITY=" })
        {
            if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                s = s[prefix.Length..].Trim();
                break;
            }
        }
        return s;
    }

    public static async Task<AuthUser> GetUserInfoAsync(string cookie, CancellationToken ct = default, string? proxy = null)
    {
        var ck = NormalizeCookie(cookie);
        if (ck.Length < 20) throw new RobloxAuthException("Cookie is empty or too short.");

        using var req = new HttpRequestMessage(HttpMethod.Get, "https://users.roblox.com/v1/users/authenticated");
        req.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + ck);
        using var resp = await SendAsync(req, ct, proxy);

        if (resp.StatusCode == HttpStatusCode.Unauthorized)
            throw new RobloxAuthException("Cookie is invalid or expired (401).");
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new RobloxAuthException($"Could not check the account (HTTP {(int)resp.StatusCode}).");

        using var doc = JsonDocument.Parse(body);
        var r = doc.RootElement;
        var id = r.TryGetProperty("id", out var idEl) ? idEl.GetInt64() : 0;
        var name = r.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
        var display = r.TryGetProperty("displayName", out var dEl) ? dEl.GetString() ?? "" : "";
        return new AuthUser(id, name, display);
    }

    public static async Task<string> GetTicketAsync(string cookie, CancellationToken ct = default, string? proxy = null)
    {
        var ck = NormalizeCookie(cookie);
        if (ck.Length < 20) throw new RobloxAuthException("Cookie is empty or too short.");

        var csrf = await FetchCsrfAsync(ck, ct, proxy).ConfigureAwait(false);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            using var req = NewTicketRequest(ck);
            if (!string.IsNullOrEmpty(csrf))
                req.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);

            using var resp = await SendAsync(req, ct, proxy).ConfigureAwait(false);

            if (resp.IsSuccessStatusCode)
            {
                if (resp.Headers.TryGetValues("rbx-authentication-ticket", out var vals))
                {
                    var ticket = vals.FirstOrDefault();
                    if (!string.IsNullOrEmpty(ticket)) return ticket;
                }
                throw new RobloxAuthException("Roblox did not return an authentication ticket.");
            }

            if (resp.StatusCode == HttpStatusCode.Forbidden)
            {
                if (resp.Headers.TryGetValues("x-csrf-token", out var nv))
                {
                    var next = nv.FirstOrDefault();
                    if (!string.IsNullOrEmpty(next) && next != csrf) { csrf = next; continue; }
                }
                var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (resp.Headers.Contains("rblx-challenge-id") ||
                    body.Contains("Challenge", StringComparison.OrdinalIgnoreCase))
                    throw new RobloxAuthException("Roblox asked for extra verification (captcha/2FA) for this account.");
                throw new RobloxAuthException("Rejected by Roblox (403). The cookie may no longer be valid.");
            }

            if (resp.StatusCode == HttpStatusCode.Unauthorized)
                throw new RobloxAuthException("Cookie is invalid or expired (401).");

            throw new RobloxAuthException($"Could not request an auth ticket (HTTP {(int)resp.StatusCode}).");
        }
        throw new RobloxAuthException("Could not obtain a valid CSRF token.");
    }

    // ------------------------------------------------------------------ private servers

    /// <summary>
    /// Accepts a numeric place ID, a legacy invite
    /// (roblox.com/games/PLACE?privateServerLinkCode=CODE) or a modern share link
    /// (roblox.com/share?code=CODE&amp;type=Server) and resolves it for the given account.
    /// </summary>
    public static async Task<PrivateServerTarget> ResolvePrivateServerAsync(string link, string cookie, CancellationToken ct = default, string? proxy = null)
    {
        var s = (link ?? "").Trim();
        if (s.Length == 0) throw new RobloxAuthException("Private server link is empty.");
        if (long.TryParse(s, out var rawPlace)) return new PrivateServerTarget(rawPlace, null, null, null);

        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri))
            throw new RobloxAuthException("That does not look like a Roblox link or place ID.");

        var ck = NormalizeCookie(cookie);
        var query = ParseQuery(uri.Query);
        long placeId = ExtractPlaceId(uri);

        query.TryGetValue("privateServerLinkCode", out var linkCode);
        if (string.IsNullOrEmpty(linkCode)) query.TryGetValue("linkCode", out linkCode);
        query.TryGetValue("code", out var shareCode);
        query.TryGetValue("type", out var type);

        string? serverId = null;
        if ((placeId == 0 || string.IsNullOrEmpty(linkCode)) &&
            !string.IsNullOrEmpty(shareCode) &&
            (string.IsNullOrEmpty(type) || type.Equals("Server", StringComparison.OrdinalIgnoreCase)))
        {
            var resolved = await ResolveShareLinkAsync(shareCode, ck, ct, proxy).ConfigureAwait(false);
            placeId = resolved.PlaceId;
            serverId = resolved.PrivateServerId;
            linkCode ??= resolved.LinkCode;
        }

        if (placeId == 0) throw new RobloxAuthException("No place ID found in that link.");

        string? accessCode = null;
        if (!string.IsNullOrEmpty(linkCode))
            accessCode = await TryFetchAccessCodeAsync(placeId, linkCode!, ck, ct, proxy).ConfigureAwait(false);

        return new PrivateServerTarget(placeId, serverId, linkCode, accessCode);
    }

    private static async Task<PrivateServerTarget> ResolveShareLinkAsync(string shareCode, string ck, CancellationToken ct, string? proxy)
    {
        const string url = "https://apis.roblox.com/sharelinks/v1/resolve-link";
        var json = JsonSerializer.Serialize(new { linkId = shareCode, linkType = "Server" });

        HttpRequestMessage NewRequest(string? csrf)
        {
            var r = new HttpRequestMessage(HttpMethod.Post, url);
            r.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + ck);
            r.Headers.TryAddWithoutValidation("Referer", "https://www.roblox.com/");
            r.Headers.TryAddWithoutValidation("Origin", "https://www.roblox.com");
            if (!string.IsNullOrEmpty(csrf)) r.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
            r.Content = new StringContent(json, Encoding.UTF8, "application/json");
            return r;
        }

        using var first = NewRequest(null);
        using var resp = await SendAsync(first, ct, proxy).ConfigureAwait(false);

        if (resp.StatusCode == HttpStatusCode.Forbidden)
        {
            var csrf = resp.Headers.TryGetValues("x-csrf-token", out var v) ? v.FirstOrDefault() : null;
            if (string.IsNullOrEmpty(csrf)) throw new RobloxAuthException("Roblox rejected the share link (403).");
            using var retry = NewRequest(csrf);
            using var resp2 = await SendAsync(retry, ct, proxy).ConfigureAwait(false);
            return ParseShareLink(await resp2.Content.ReadAsStringAsync(ct).ConfigureAwait(false), resp2);
        }

        return ParseShareLink(await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false), resp);
    }

    private static PrivateServerTarget ParseShareLink(string body, HttpResponseMessage resp)
    {
        if (!resp.IsSuccessStatusCode)
            throw new RobloxAuthException($"Could not resolve the share link (HTTP {(int)resp.StatusCode}).");

        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("privateServerInviteData", out var data) ||
            data.ValueKind == JsonValueKind.Null)
            throw new RobloxAuthException("That share link is not a private server invite.");

        var status = data.TryGetProperty("status", out var st) ? st.GetString() : null;
        if (!string.IsNullOrEmpty(status) && !status.Equals("Valid", StringComparison.OrdinalIgnoreCase))
            throw new RobloxAuthException($"Private server link is not valid ({status}).");

        long placeId = data.TryGetProperty("placeId", out var p) && p.TryGetInt64(out var pid) ? pid : 0;
        if (placeId == 0) throw new RobloxAuthException("The share link did not include a place ID.");

        string? serverId = ReadString(data, "privateServerId");
        string? linkCode = ReadString(data, "linkCode");
        return new PrivateServerTarget(placeId, serverId, linkCode, null);
    }

    private static string? ReadString(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var el)) return null;
        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Number => el.GetRawText(),
            _ => null,
        };
    }

    /// <summary>Best effort: the invite page embeds the access code for the signed-in account.</summary>
    private static async Task<string?> TryFetchAccessCodeAsync(long placeId, string linkCode, string ck, CancellationToken ct, string? proxy)
    {
        try
        {
            var url = $"https://www.roblox.com/games/{placeId}/?privateServerLinkCode={Uri.EscapeDataString(linkCode)}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + ck);
            using var resp = await RobloxHttp.Client(proxy).SendAsync(req, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode) return null;
            var html = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var match = Regex.Match(html, "\"accessCode\"\\s*:\\s*\"([A-Za-z0-9_-]{8,})\"");
            return match.Success ? match.Groups[1].Value : null;
        }
        catch
        {
            return null;
        }
    }

    private static long ExtractPlaceId(Uri uri)
    {
        var m = Regex.Match(uri.AbsolutePath, @"/games/(\d+)", RegexOptions.IgnoreCase);
        if (m.Success && long.TryParse(m.Groups[1].Value, out var id)) return id;
        var q = ParseQuery(uri.Query);
        if (q.TryGetValue("placeId", out var s) && long.TryParse(s, out var pid)) return pid;
        return 0;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            var key = eq >= 0 ? part[..eq] : part;
            var value = eq >= 0 ? part[(eq + 1)..] : "";
            result[Uri.UnescapeDataString(key)] = Uri.UnescapeDataString(value.Replace('+', ' '));
        }
        return result;
    }

    // ------------------------------------------------------------------ helpers

    private static async Task<string> FetchCsrfAsync(string ck, CancellationToken ct, string? proxy)
    {
        using var req = NewTicketRequest(ck);
        using var resp = await SendAsync(req, ct, proxy).ConfigureAwait(false);
        if (resp.Headers.TryGetValues("x-csrf-token", out var vals))
            return vals.FirstOrDefault() ?? "";
        if (resp.StatusCode == HttpStatusCode.Unauthorized)
            throw new RobloxAuthException("Cookie is invalid or expired (401).");
        throw new RobloxAuthException($"Did not receive a CSRF token from Roblox (HTTP {(int)resp.StatusCode}).");
    }

    private static HttpRequestMessage NewTicketRequest(string ck)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "https://auth.roblox.com/v1/authentication-ticket");
        req.Headers.TryAddWithoutValidation("Cookie", ".ROBLOSECURITY=" + ck);
        req.Headers.TryAddWithoutValidation("Referer", "https://www.roblox.com/");
        req.Headers.TryAddWithoutValidation("Origin", "https://www.roblox.com");
        req.Content = new StringContent("", Encoding.UTF8, "application/json");
        return req;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct, string? proxy)
    {
        try
        {
            return await RobloxHttp.Client(proxy).SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new RobloxAuthException("Timed out while contacting Roblox.");
        }
        catch (HttpRequestException ex)
        {
            throw new RobloxAuthException("Could not reach Roblox: " + ex.Message);
        }
    }
}
