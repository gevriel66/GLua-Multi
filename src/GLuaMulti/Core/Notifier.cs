using System.Text;
using System.Text.Json;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>Opt-in Discord webhook / Telegram alerts. Secrets live DPAPI-encrypted in settings.</summary>
public static class Notifier
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static bool IsDiscordConfigured(AppSettings s) =>
        !string.IsNullOrWhiteSpace(Dpapi.Unprotect(s.DiscordWebhookProtected));

    public static bool IsTelegramConfigured(AppSettings s) =>
        !string.IsNullOrWhiteSpace(Dpapi.Unprotect(s.TelegramTokenProtected)) &&
        !string.IsNullOrWhiteSpace(s.TelegramChatId);

    public static async Task<List<string>> NotifyAsync(AppSettings s, string content, CancellationToken ct = default)
    {
        var errors = new List<string>();
        if (s.DiscordEnabled)
        {
            var hook = Dpapi.Unprotect(s.DiscordWebhookProtected);
            if (hook.Length > 0)
            {
                try { await SendDiscordAsync(hook, content, ct).ConfigureAwait(false); }
                catch (Exception ex) { errors.Add("Discord: " + ex.Message); }
            }
        }
        if (s.TelegramEnabled)
        {
            var token = Dpapi.Unprotect(s.TelegramTokenProtected);
            if (token.Length > 0 && !string.IsNullOrWhiteSpace(s.TelegramChatId))
            {
                try { await SendTelegramAsync(token, s.TelegramChatId, content, ct).ConfigureAwait(false); }
                catch (Exception ex) { errors.Add("Telegram: " + ex.Message); }
            }
        }
        return errors;
    }

    public static async Task SendDiscordAsync(string webhookUrl, string content, CancellationToken ct = default)
    {
        var url = (webhookUrl ?? "").Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            !(uri.Host.EndsWith("discord.com", StringComparison.OrdinalIgnoreCase) ||
              uri.Host.EndsWith("discordapp.com", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Discord webhook URL must start with https://discord.com/api/webhooks/...");

        var json = JsonSerializer.Serialize(new { content = Trim(content, 1900) });
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        using var resp = await Http.PostAsync(url, body, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Discord returned HTTP {(int)resp.StatusCode}.");
    }

    public static async Task SendTelegramAsync(string token, string chatId, string text, CancellationToken ct = default)
    {
        var t = (token ?? "").Trim();
        var chat = (chatId ?? "").Trim();
        if (t.Length < 20 || chat.Length == 0) throw new InvalidOperationException("Telegram token or chat ID is missing.");
        var url = $"https://api.telegram.org/bot{Uri.EscapeDataString(t)}/sendMessage";
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["chat_id"] = chat,
            ["text"] = Trim(text, 3900),
            ["disable_web_page_preview"] = "true",
        });
        using var resp = await Http.PostAsync(url, form, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Telegram returned HTTP {(int)resp.StatusCode}.");
    }

    public static string MaskSecret(string? secret)
    {
        var s = (secret ?? "").Trim();
        if (s.Length == 0) return "";
        if (s.Length <= 8) return new string('*', s.Length);
        return s[..4] + "…" + s[^4..];
    }

    private static string Trim(string? value, int max)
    {
        var s = (value ?? "").Trim();
        return s.Length <= max ? s : s[..max] + "…";
    }
}
