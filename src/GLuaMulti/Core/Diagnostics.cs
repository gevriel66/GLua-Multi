using System.Runtime.InteropServices;
using System.Text;
using GLuaMulti.Models;

namespace GLuaMulti.Core;

/// <summary>Builds a plain-text diagnostic report (never includes cookies or private server links).</summary>
public static class Diagnostics
{
    public static string BuildReport(AppSettings s, ClientContext client, int accountCount,
        IReadOnlyList<LiveInstance> instances)
    {
        var sb = new StringBuilder();
        sb.AppendLine("GLua Multi diagnostics");
        sb.AppendLine($"App version: {AppInfo.Version}");
        sb.AppendLine($"Settings schema: v{s.SettingsVersion}");
        sb.AppendLine($"OS: {Environment.OSVersion}");
        sb.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Client folder: {(client.IsValid ? client.Folder : "(not set or invalid)")}");
        sb.AppendLine($"Client version: {(client.IsValid ? client.ClientVersion : "-")}");
        sb.AppendLine($"Theme: {s.Theme}");
        sb.AppendLine($"Max slots: {s.MaxSlots}");
        sb.AppendLine($"Process priority: {s.ProcessPriority}");
        sb.AppendLine($"Graphics preset: {s.GraphicsPreset} / renderer {s.GraphicsRenderer} / disable DPI {s.GraphicsDisableDpiScale} / apply on launch {s.ApplyGraphicsOnLaunch}");
        sb.AppendLine($"Layout: {s.LayoutMode} {s.LayoutColumns}x{s.LayoutRows} gap {s.LayoutGap} window {s.WindowWidth}x{s.WindowHeight} auto-arrange {s.AutoArrangeOnLaunch}");
        sb.AppendLine($"Auto-rejoin: {s.AutoRejoin} delay {s.RejoinDelaySeconds}s max {s.MaxRejoinAttempts}; rename titles {s.RenameWindowTitles}");
        sb.AppendLine($"Accounts: {accountCount}");
        sb.AppendLine($"Running instances: {instances.Count(i => i.State != InstanceState.Exited)}");
        foreach (var i in instances.OrderBy(x => x.Slot))
            sb.AppendLine($"  slot {i.Slot}: pid {i.Pid} state {i.State} label '{i.Label}' rejoin attempts {i.RejoinAttempts} note '{i.StatusNote}'");
        if (!string.IsNullOrEmpty(InstanceManager.LastTickError))
            sb.AppendLine($"Last monitor error: {InstanceManager.LastTickError}");
        return sb.ToString();
    }
}
