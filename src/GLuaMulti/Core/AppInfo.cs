using System.Reflection;

namespace GLuaMulti.Core;

/// <summary>Application metadata and schema versions.</summary>
public static class AppInfo
{
    public const int SettingsVersion = 3;
    public const int AccountsVersion = 3;
    public const string DefaultWindowTitleTemplate = "{label} · Slot {slot} · PID {pid}";

    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var asm = Assembly.GetExecutingAssembly();
        var info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(info))
        {
            var plus = info.IndexOf('+');
            return plus > 0 ? info[..plus] : info;
        }
        var v = asm.GetName().Version;
        return v == null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }
}

