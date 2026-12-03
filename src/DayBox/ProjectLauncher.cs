using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

namespace DayBox;

internal sealed record DeckTarget(DeckAction Action, string Target)
{
    internal const string InstalledAppPrefix = @"shell:AppsFolder\";
    public static bool CanOpen(DeckAction action) => action is DeckAction.App or DeckAction.File or DeckAction.Folder or DeckAction.Url;

    public static string? Validate(DeckAction action, string target) => action switch
    {
        DeckAction.App when !TryInstalledApp(target, out _) && !IsWindowsSettingsPage(target) &&
            (!Path.IsPathFullyQualified(target) || Path.GetExtension(target).ToLowerInvariant() is not (".exe" or ".lnk"))
            => "앱 또는 Windows 설정을 선택하거나 실행 파일(.exe 또는 .lnk)의 전체 경로를 입력하세요.",
        DeckAction.File or DeckAction.Folder when !Path.IsPathFullyQualified(target) => "대상의 전체 경로를 입력하세요.",
        DeckAction.Url when !TryWebUrl(target, out _) => "http:// 또는 https://로 시작하는 주소를 입력하세요.",
        _ => null
    };

    internal static bool IsWindowsSettingsPage(string target) => DeckWindowsSettings.Find(target) is not null;

    internal static bool TryInstalledApp(string target, out string id)
    {
        id = "";
        if (!target.StartsWith(InstalledAppPrefix, StringComparison.OrdinalIgnoreCase)) return false;
        var value = target[InstalledAppPrefix.Length..];
        var divider = value.IndexOf('!');
        if (divider <= 0 || divider == value.Length - 1 || value.Length > 255 ||
            value.AsSpan(divider + 1).Contains('!')) return false;
        foreach (var character in value)
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('_' or '.' or '-' or '!')) return false;
        id = value;
        return true;
    }

    public static bool TryWebUrl(string target, out Uri? uri) =>
        Uri.TryCreate(target, UriKind.Absolute, out uri) && uri.Scheme is "http" or "https" && uri.Host.Length > 0;
}

internal readonly record struct DeckRunResult(string Message, bool HasError = false);

internal static class ProjectLauncher
{
    public static DeckRunResult Run(IReadOnlyList<DeckTarget> targets, Action<DeckTarget> open)
    {
        var failures = new List<string>();
        for (var index = 0; index < targets.Count; index++)
        {
            var target = targets[index];
            try { open(target); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or UnauthorizedAccessException or ArgumentException or IOException)
            {
                failures.Add($"대상 {index + 1} · {target.Target}\n{ex.Message}");
            }
        }

        var message = $"열기 요청 {targets.Count - failures.Count}/{targets.Count}건";
        return failures.Count == 0 ? new(message) : new(message + "\n" + string.Join("\n", failures), true);
    }
}
