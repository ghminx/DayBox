using System;
using Microsoft.Win32;

namespace DayBox;

internal static class LoginStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "DayBox";

    public static bool IsEnabled()
    {
        using var registry = Registry.CurrentUser.OpenSubKey(RunKey);
        return registry?.GetValue(Name) is string { Length: > 0 };
    }

    public static void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            using var registry = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            registry?.DeleteValue(Name, throwOnMissingValue: false);
            return;
        }

        var path = Environment.ProcessPath ?? throw new InvalidOperationException("DayBox 실행 파일 경로를 찾을 수 없습니다.");
        var command = $"\"{path}\"";
        if (command.Length > 260) throw new InvalidOperationException("자동 시작에 등록할 실행 경로가 너무 깁니다.");
        using var target = Registry.CurrentUser.CreateSubKey(RunKey);
        target.SetValue(Name, command, RegistryValueKind.String);
    }
}
