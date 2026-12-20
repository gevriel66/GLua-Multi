using System.Net;
using System.Text.RegularExpressions;

namespace GLuaMulti.Core;

/// <summary>Parses proxy strings: ip:port, ip:port:user:pass, or http://user:pass@ip:port.</summary>
public static class ProxyConfig
{
    public static string Normalize(string? raw)
    {
        var s = (raw ?? "").Trim();
        if (s.Length == 0) return "";

        // ip:port:user:pass (password may contain ':'; split first three separators only)
        if (!s.Contains("://", StringComparison.Ordinal))
        {
            var parts = s.Split(':', 4);
            if (parts.Length >= 2 && IsHost(parts[0]) && int.TryParse(parts[1], out var port) && port is > 0 and <= 65535)
            {
                if (parts.Length == 2) return $"http://{parts[0]}:{port}";
                if (parts.Length == 4 && parts[2].Length > 0)
                {
                    var user = Uri.EscapeDataString(parts[2]);
                    var pass = Uri.EscapeDataString(parts[3]);
                    return $"http://{user}:{pass}@{parts[0]}:{port}";
                }
            }
            throw new FormatException("Proxy must be ip:port, ip:port:user:pass, or http://user:pass@ip:port.");
        }

        if (!Uri.TryCreate(s, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host) || uri.Port <= 0)
            throw new FormatException("Proxy URL must be http://[user:pass@]host:port.");

        var host = uri.Host;
        int portValue = uri.Port;
        if (string.IsNullOrEmpty(uri.UserInfo)) return $"http://{host}:{portValue}";
        var at = uri.UserInfo.IndexOf(':');
        var u = at >= 0 ? uri.UserInfo[..at] : uri.UserInfo;
        var p = at >= 0 ? uri.UserInfo[(at + 1)..] : "";
        return $"http://{Uri.EscapeDataString(Uri.UnescapeDataString(u))}:{Uri.EscapeDataString(Uri.UnescapeDataString(p))}@{host}:{portValue}";
    }

    public static IWebProxy? Create(string? raw)
    {
        var normalized = Normalize(raw);
        if (normalized.Length == 0) return null;
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri)) return null;
        var proxy = new WebProxy(uri);
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var at = uri.UserInfo.IndexOf(':');
            var u = at >= 0 ? uri.UserInfo[..at] : uri.UserInfo;
            var p = at >= 0 ? uri.UserInfo[(at + 1)..] : "";
            proxy.Credentials = new NetworkCredential(Uri.UnescapeDataString(u), Uri.UnescapeDataString(p));
        }
        return proxy;
    }

    public static string Mask(string? raw)
    {
        var s = (raw ?? "").Trim();
        if (s.Length == 0) return "";
        try
        {
            var normalized = Normalize(s);
            var m = Regex.Match(normalized, @"^(?<scheme>https?://)?(?:(?<user>[^:@/]+)(?::(?<pass>[^@/]*))?@)?(?<host>[^:/]+):(?<port>\d+)$");
            if (!m.Success) return "(set)";
            var user = m.Groups["user"].Success ? m.Groups["user"].Value + ":***@" : "";
            return $"{m.Groups["scheme"].Value}{user}{m.Groups["host"].Value}:{m.Groups["port"].Value}";
        }
        catch
        {
            return "(invalid)";
        }
    }

    private static bool IsHost(string s) =>
        s.Length > 0 && s.Length <= 253 && Regex.IsMatch(s, @"^[A-Za-z0-9_.\-\[\]]+$");

    /// <summary>Resolves the proxy for an account: per-account override, else the global default.</summary>
    public static string Effective(Models.Account? account, Models.AppSettings settings)
    {
        string perAccount = "";
        if (account != null && !string.IsNullOrWhiteSpace(account.ProxyProtected))
        {
            try { perAccount = Core.Dpapi.Unprotect(account.ProxyProtected); } catch { perAccount = ""; }
        }
        if (!string.IsNullOrWhiteSpace(perAccount)) return perAccount.Trim();
        string global = "";
        if (settings != null && !string.IsNullOrWhiteSpace(settings.DefaultProxyProtected))
        {
            try { global = Core.Dpapi.Unprotect(settings.DefaultProxyProtected); } catch { global = ""; }
        }
        return (global ?? "").Trim();
    }
}
