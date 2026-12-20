using System.Text;

namespace GLuaMulti.Core;

/// <summary>Builds the roblox-player:1+launchmode:play+... URI passed to the client via -app.</summary>
public static class LaunchUri
{
    public static string BuildPlay(string ticket, long placeId, string? jobId, long browserTrackerId,
        PrivateServerTarget? privateServer = null, string? followUserId = null)
    {
        if (privateServer != null) placeId = privateServer.PlaceId;

        var url = new StringBuilder("https://assetgame.roblox.com/game/PlaceLauncher.ashx?");
        if (placeId > 0) url.Append("placeId=").Append(placeId);

        if (!string.IsNullOrWhiteSpace(followUserId))
        {
            url.Append("&request=RequestFollowUser&userId=").Append(Uri.EscapeDataString(followUserId!.Trim()));
        }
        else if (privateServer != null)
        {
            url.Append("&request=RequestPrivateGame");
            if (!string.IsNullOrEmpty(privateServer.AccessCode))
                url.Append("&accessCode=").Append(Uri.EscapeDataString(privateServer.AccessCode));
            else if (!string.IsNullOrEmpty(privateServer.LinkCode))
                url.Append("&linkCode=").Append(Uri.EscapeDataString(privateServer.LinkCode));
            else if (!string.IsNullOrEmpty(privateServer.PrivateServerId))
                url.Append("&privateServerId=").Append(Uri.EscapeDataString(privateServer.PrivateServerId));
        }
        else
        {
            url.Append("&request=").Append(string.IsNullOrEmpty(jobId) ? "RequestGame" : "RequestGameJob");
        }

        url.Append("&browserTrackerId=").Append(browserTrackerId);
        if (privateServer == null && string.IsNullOrWhiteSpace(followUserId) && !string.IsNullOrEmpty(jobId))
            url.Append("&gameId=").Append(Uri.EscapeDataString(jobId));
        url.Append("&isPlayTogetherGame=false");

        var encodedPlaceLauncher = Uri.EscapeDataString(url.ToString());
        var launchTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // The auth ticket is base64url (JWT): safe to embed without extra encoding.
        return string.Join("+", new[]
        {
            "roblox-player:1",
            "launchmode:play",
            $"gameinfo:{ticket}",
            $"launchtime:{launchTime}",
            $"placelauncherurl:{encodedPlaceLauncher}",
            $"browsertrackerid:{browserTrackerId}",
            "robloxLocale:en_us",
            "gameLocale:en_US",
            "channel:",
            "LaunchExp:InApp",
        });
    }
}
