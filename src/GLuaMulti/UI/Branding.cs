using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;

namespace GLuaMulti.UI;

/// <summary>Shared brand assets (name, logo/icon) for all windows and the tray icon.</summary>
public static class Branding
{
    public const string AppName = "GLua Multi";
    public const string Tagline = "Instance Manager for Roblox";

    private const string IconResource = "GLuaMulti.Assets.glua-multi.ico";
    private const string LogoResource = "GLuaMulti.Assets.glua-logo.png";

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

    /// <summary>Loads the embedded GLua logo scaled to a crisp square bitmap for headers.</summary>
    public static Image? CreateLogo(int height = 36)
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(LogoResource);
            if (stream == null) return null;
            using var source = new Bitmap(stream);
            int width = Math.Max(1, (int)Math.Round(source.Width * (height / (double)source.Height)));
            var target = new Bitmap(width, height);
            using var g = Graphics.FromImage(target);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, 0, 0, width, height);
            return target;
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
