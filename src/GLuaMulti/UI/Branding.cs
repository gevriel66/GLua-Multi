using System.Reflection;

namespace GLuaMulti.UI;

/// <summary>Shared brand assets (name, logo/icon) for all windows and the tray icon.</summary>
public static class Branding
{
    public const string AppName = "GLua Multi";
    public const string Tagline = "Instance Manager for Roblox";

    private const string IconResource = "GLuaMulti.Assets.glua-multi.ico";

    public static Icon? CreateIcon(int size = 32)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(IconResource);
            return stream == null ? null : new Icon(stream, size, size);
        }
        catch
        {
            return null;
        }
    }

    public static void Apply(Form form)
    {
        var icon = CreateIcon();
        if (icon != null) form.Icon = icon;
    }
}
