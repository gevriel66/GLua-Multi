using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

public sealed class VaultPayload
{
    public List<Account> Accounts { get; set; } = new();
    public List<FavoritePlace> Favorites { get; set; } = new();
    public List<MacroDefinition> Macros { get; set; } = new();
    public int ImportedSettingsVersion { get; set; }
}

/// <summary>
/// Portable encrypted backup of accounts, favorites and macros.
/// PBKDF2-SHA256 (100,000 iterations) + AES-256-GCM; plaintext never touches disk.
/// </summary>
public static class VaultBackup
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const string FormatName = "GLuaMultiVault";

    private sealed class Envelope
    {
        public string Format { get; set; } = FormatName;
        public int Version { get; set; } = 1;
        public string Kdf { get; set; } = "PBKDF2-SHA256";
        public int Iterations { get; set; } = VaultBackup.Iterations;
        public string Salt { get; set; } = "";
        public string Nonce { get; set; } = "";
        public string Tag { get; set; } = "";
        public string Cipher { get; set; } = "";
    }

    private sealed class PlainAccount
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public long UserId { get; set; }
        public string Cookie { get; set; } = "";
        public string DefaultPlaceId { get; set; } = "";
        public string PrivateServerLink { get; set; } = "";
        public string Squad { get; set; } = "";
        public string Tag { get; set; } = "";
        public string Note { get; set; } = "";
        public string Proxy { get; set; } = "";
        public int PreferredSlot { get; set; }
        public string PriorityOverride { get; set; } = "";
        public string GraphicsPresetOverride { get; set; } = "";
    }

    private sealed class PlainVault
    {
        public List<PlainAccount> Accounts { get; set; } = new();
        public List<FavoritePlace> Favorites { get; set; } = new();
        public List<MacroDefinition> Macros { get; set; } = new();
        public int SettingsVersion { get; set; }
    }

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static byte[] Encrypt(byte[] plaintext, string password)
    {
        if (string.IsNullOrEmpty(password)) throw new ArgumentException("Backup password is required.");
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
        try
        {
            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var cipher = new byte[plaintext.Length];
            var tag = new byte[TagSize];
            using var aes = new AesGcm(key, TagSize);
            aes.Encrypt(nonce, plaintext, cipher, tag);
            var env = new Envelope
            {
                Salt = Convert.ToBase64String(salt),
                Nonce = Convert.ToBase64String(nonce),
                Tag = Convert.ToBase64String(tag),
                Cipher = Convert.ToBase64String(cipher),
            };
            return JsonSerializer.SerializeToUtf8Bytes(env, JsonOpts);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public static byte[] Decrypt(byte[] envelopeBytes, string password)
    {
        if (string.IsNullOrEmpty(password)) throw new ArgumentException("Backup password is required.");
        Envelope? env;
        try { env = JsonSerializer.Deserialize<Envelope>(envelopeBytes, JsonOpts); }
        catch { throw new InvalidOperationException("Not a valid GLua Multi vault file."); }
        if (env == null || env.Format != FormatName || env.Version != 1 ||
            env.Kdf != "PBKDF2-SHA256" || env.Iterations is < 10_000 or > 5_000_000)
            throw new InvalidOperationException("Not a valid GLua Multi vault file.");

        byte[] salt, nonce, tag, cipher;
        try
        {
            salt = Convert.FromBase64String(env.Salt);
            nonce = Convert.FromBase64String(env.Nonce);
            tag = Convert.FromBase64String(env.Tag);
            cipher = Convert.FromBase64String(env.Cipher);
        }
        catch { throw new InvalidOperationException("Vault file is corrupted."); }
        if (salt.Length == 0 || nonce.Length != NonceSize || tag.Length != TagSize)
            throw new InvalidOperationException("Vault file is corrupted.");

        var key = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, env.Iterations, HashAlgorithmName.SHA256, 32);
        try
        {
            var plain = new byte[cipher.Length];
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain);
            return plain;
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("Wrong password or the vault file was modified.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public static void Export(string path, string password, IReadOnlyList<Account> accounts,
        AppSettings settings, IReadOnlyList<MacroDefinition> macros)
    {
        var plain = new PlainVault
        {
            SettingsVersion = AppInfo.SettingsVersion,
            Favorites = settings.FavoritePlaces.Select(f => new FavoritePlace { PlaceId = f.PlaceId, Name = f.Name, Creator = f.Creator }).ToList(),
            Macros = macros.Select(CloneMacro).ToList(),
            Accounts = accounts.Select(a => new PlainAccount
            {
                Id = a.Id,
                Username = a.Username,
                DisplayName = a.DisplayName,
                UserId = a.UserId,
                Cookie = RobloxAuth.NormalizeCookie(a.Cookie),
                DefaultPlaceId = a.DefaultPlaceId,
                PrivateServerLink = a.PrivateServerLink,
                Squad = a.Squad,
                Tag = a.Tag,
                Note = a.Note,
                Proxy = SafeUnprotect(a.ProxyProtected),
                PreferredSlot = a.PreferredSlot,
                PriorityOverride = a.PriorityOverride,
                GraphicsPresetOverride = a.GraphicsPresetOverride,
            }).ToList(),
        };
        var payload = JsonSerializer.SerializeToUtf8Bytes(plain, JsonOpts);
        var encrypted = Encrypt(payload, password);
        CryptographicOperations.ZeroMemory(payload);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, encrypted);
    }

    public static VaultPayload Import(string path, string password)
    {
        var bytes = File.ReadAllBytes(path);
        var plain = Decrypt(bytes, password);
        PlainVault? data;
        try { data = JsonSerializer.Deserialize<PlainVault>(plain, JsonOpts); }
        catch { throw new InvalidOperationException("Vault payload is invalid."); }
        finally { CryptographicOperations.ZeroMemory(plain); }
        if (data == null) throw new InvalidOperationException("Vault payload is empty.");

        var result = new VaultPayload
        {
            ImportedSettingsVersion = data.SettingsVersion,
            Favorites = data.Favorites ?? new List<FavoritePlace>(),
            Macros = data.Macros ?? new List<MacroDefinition>(),
        };
        foreach (var a in data.Accounts ?? new List<PlainAccount>())
        {
            var cookie = RobloxAuth.NormalizeCookie(a.Cookie ?? "");
            result.Accounts.Add(new Account
            {
                Id = a.Id == Guid.Empty ? Guid.NewGuid() : a.Id,
                Username = a.Username ?? "",
                DisplayName = a.DisplayName ?? "",
                UserId = a.UserId,
                CookieProtected = cookie.Length > 0 ? Dpapi.Protect(cookie) : "",
                DefaultPlaceId = a.DefaultPlaceId ?? "",
                PrivateServerLink = a.PrivateServerLink ?? "",
                Squad = a.Squad ?? "",
                Tag = a.Tag ?? "",
                Note = a.Note ?? "",
                ProxyProtected = string.IsNullOrWhiteSpace(a.Proxy) ? "" : Dpapi.Protect(a.Proxy),
                PreferredSlot = Math.Clamp(a.PreferredSlot, 0, 32),
                PriorityOverride = a.PriorityOverride ?? "",
                GraphicsPresetOverride = a.GraphicsPresetOverride ?? "",
                LastStatus = "Imported",
            });
        }
        return result;
    }

    private static string SafeUnprotect(string? protectedValue)
    {
        try { return Dpapi.Unprotect(protectedValue ?? ""); }
        catch { return ""; }
    }

    private static MacroDefinition CloneMacro(MacroDefinition m) => new()
    {
        Id = m.Id,
        Name = m.Name,
        UpdatedUtc = m.UpdatedUtc,
        Steps = m.Steps.Select(s => new MacroStep
        {
            DelayMs = s.DelayMs, Type = s.Type, Vk = s.Vk, XPercent = s.XPercent, YPercent = s.YPercent,
            Button = s.Button, WheelDelta = s.WheelDelta, ScreenX = s.ScreenX, ScreenY = s.ScreenY,
            Color = s.Color, Tolerance = s.Tolerance, TimeoutMs = s.TimeoutMs,
        }).ToList(),
    };
}
