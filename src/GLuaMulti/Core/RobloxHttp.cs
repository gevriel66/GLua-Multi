using System.Collections.Concurrent;
using System.Net;

namespace GLuaMulti.Core;

/// <summary>Caches HttpClient instances keyed by normalized proxy URL (empty = direct connection).</summary>
public static class RobloxHttp
{
    private static readonly ConcurrentDictionary<string, HttpClient> Clients = new(StringComparer.Ordinal);

    public static HttpClient Client(string? proxy)
    {
        string key;
        var raw = (proxy ?? "").Trim();
        try { key = ProxyConfig.Normalize(raw); }
        catch (FormatException ex)
        {
            if (raw.Length > 0) throw new InvalidOperationException("Invalid proxy setting: " + ex.Message);
            key = "";
        }
        return Clients.GetOrAdd(key, k =>
        {
            var handler = new SocketsHttpHandler
            {
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(15),
            };
            if (k.Length > 0)
            {
                handler.Proxy = ProxyConfig.Create(k);
                handler.UseProxy = true;
            }
            else
            {
                handler.UseProxy = false;
            }
            var c = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
            return c;
        });
    }
}
