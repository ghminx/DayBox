using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace DayBox;

internal static class DeckAppWindows
{
    private const string Calculator = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
    internal sealed record Identity(string Key, bool SingleWindow, string? VisualStudioCode);
    internal sealed record Window(nint Handle, uint ProcessId, string? Path, string? AppId);

    internal static Identity? Resolve(DeckEntry entry)
    {
        if (entry.Action != DeckAction.App || DeckTarget.IsWindowsSettingsPage(entry.Target)) return null;
        if (DeckTarget.TryInstalledApp(entry.Target, out var id)) return new(id, false, null);
        if (!Path.IsPathFullyQualified(entry.Target)) return null;
        var path = entry.Target;
        if (Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            if (path.StartsWith(@"\\", StringComparison.Ordinal) || WindowsShortcut.Read(path) is not { } shortcut ||
                shortcut.Arguments.Length != 0) return null;
            path = shortcut.Executable;
        }
        if (!Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return null;
        if (path.Equals(Path.Combine(Environment.SystemDirectory, "calc.exe"), StringComparison.OrdinalIgnoreCase))
            return new(Calculator, false, null);
        var file = Path.GetFileName(path);
        return new(path, file.Equals("KakaoTalk.exe", StringComparison.OrdinalIgnoreCase) ||
            file.Equals("KakaoTalkUI.exe", StringComparison.OrdinalIgnoreCase),
            file.Equals("Code.exe", StringComparison.OrdinalIgnoreCase) ? path : null);
    }

    internal static Window? Find(IReadOnlyList<Window> windows, Identity identity)
    {
        foreach (var window in windows)
            if (string.Equals(window.Path, identity.Key, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(window.AppId, identity.Key, StringComparison.OrdinalIgnoreCase)) return window;
        return null;
    }

    internal static IReadOnlyList<Window> Read()
    {
        var result = new List<Window>();
        var processes = new Dictionary<uint, (string? Path, string? AppId)>();
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || GetWindowTextLength(window) == 0 || GetWindow(window, 4) != 0 ||
                (DwmGetWindowAttribute(window, 14, out var cloaked, sizeof(int)) == 0 && cloaked != 0)) return true;
            GetWindowThreadProcessId(window, out var owner);
            var (path, appId) = Identify(owner);
            if (string.Equals(Path.GetFileName(path), "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
                EnumChildWindows(window, (child, _) =>
                {
                    GetWindowThreadProcessId(child, out var childOwner);
                    if (childOwner != owner && Identify(childOwner).AppId is { } childApp) appId = childApp;
                    return appId is null;
                }, 0);
            if (path is not null || appId is not null) result.Add(new(window, owner, path, appId));
            return true;
        }, 0);
        return result;

        (string? Path, string? AppId) Identify(uint pid)
        {
            if (processes.TryGetValue(pid, out var identity)) return identity;
            try
            {
                using var process = Process.GetProcessById((int)pid);
                identity = (WindowsProcessSampler.ReadPath(process), WindowsProcessSampler.ReadAppId(process.SafeHandle));
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception) { }
            processes[pid] = identity;
            return identity;
        }
    }

    internal static DeckRunResult Activate(Window window)
    {
        GetWindowThreadProcessId(window.Handle, out var owner);
        if (owner != window.ProcessId || !IsWindowVisible(window.Handle)) return new("기존 창을 찾을 수 없습니다.", true);
        if (IsIconic(window.Handle)) ShowWindowAsync(window.Handle, 9);
        return SetForegroundWindow(window.Handle) || GetForegroundWindow() == window.Handle
            ? new("기존 창으로 전환했습니다.") : new("Windows에서 기존 창을 앞으로 가져오지 못했습니다.", true);
    }

    private delegate bool EnumWindow(nint window, nint state);
    [DllImport("user32")] private static extern bool EnumWindows(EnumWindow callback, nint state);
    [DllImport("user32")] private static extern bool EnumChildWindows(nint window, EnumWindow callback, nint state);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32")] private static extern bool IsIconic(nint window);
    [DllImport("user32")] private static extern bool ShowWindowAsync(nint window, int command);
    [DllImport("user32")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32")] private static extern nint GetForegroundWindow();
    [DllImport("user32")] private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(nint window);
    [DllImport("dwmapi")] private static extern int DwmGetWindowAttribute(nint window, uint attribute, out int value, int size);
}
