using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace DayBox;

internal enum DeckWindowResult { Unconfirmed, Opened, Reused }

internal sealed class DeckLaunchWindow(string executable, HashSet<nint> visibleBefore, nint foregroundBefore)
{
    internal static DeckLaunchWindow? Capture(string target)
    {
        var executable = DeckTarget.IsWindowsSettingsPage(target)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "ImmersiveControlPanel", "SystemSettings.exe")
            : DeckStartMenu.ReadLaunchExecutable(target);
        if (executable is null) return null;
        var foreground = GetForegroundWindow();
        var visible = new HashSet<nint>();
        var read = EnumWindows((window, _) =>
        {
            if (IsWindowVisible(window)) visible.Add(window);
            return true;
        }, 0);
        return read ? new(executable, visible, foreground) : null;
    }

    internal async Task<DeckWindowResult> ObserveAsync()
    {
        var elapsed = Stopwatch.StartNew();
        var last = foregroundBefore;
        var reused = false;
        while (elapsed.ElapsedMilliseconds < 2000)
        {
            var window = GetForegroundWindow();
            if (window != last)
            {
                last = window;
                var matches = window != foregroundBefore && HasExecutable(window);
                if (matches && !visibleBefore.Contains(window)) return DeckWindowResult.Opened;
                reused = matches;
            }
            // 기존 창이 먼저 포커스를 받은 뒤 새 창이 나타나는 앱의 중복 판정 방지
            if (reused && elapsed.ElapsedMilliseconds >= 650) return DeckWindowResult.Reused;
            await Task.Delay(90);
        }
        return DeckWindowResult.Unconfirmed;
    }

    private bool HasExecutable(nint window)
    {
        if (window == 0 || GetWindowThreadProcessId(window, out var processId) == 0) return false;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return executable.Equals(process.MainModule?.FileName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception or NotSupportedException)
        {
            return false;
        }
    }

    private delegate bool WindowCallback(nint window, nint data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, nint data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
