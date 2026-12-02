using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Windows.Management.Deployment;

namespace DayBox;

internal static class AgentExecutables
{
    public static string? Codex()
    {
        if (OnPath("codex.exe") is { } cli) return cli;
        var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "codex.exe");
        if (File.Exists(alias)) return alias;
        try
        {
            return new PackageManager().FindPackagesForUser("", "OpenAI.Codex_2p2nqsd0c76g0")
                .Select(package => Path.Combine(package.InstalledLocation.Path, "app", "resources", "codex.exe")).FirstOrDefault(File.Exists);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { return null; }
    }

    public static string? Claude() => OnPath("claude.exe") ?? OnPath("claude.cmd") ??
        Existing(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", "claude.exe"));

    internal static Uri CodexDesktopLink(string sessionId)
    {
        if (!Guid.TryParseExact(sessionId, "D", out var id))
            throw new InvalidOperationException("올바른 세션 ID를 확인할 수 없습니다.");
        return new Uri($"codex://threads/{id:D}");
    }

    internal static void OpenCodexDesktop(string sessionId)
    {
        using var process = Process.Start(new ProcessStartInfo(CodexDesktopLink(sessionId).AbsoluteUri) { UseShellExecute = true });
    }

    public static void Open(string executable, AgentSession? session, bool claude)
    {
        if (session is not null && (!Path.IsPathFullyQualified(session.Folder) || !Directory.Exists(session.Folder)))
            throw new InvalidOperationException("세션의 작업 폴더를 찾을 수 없습니다.");
        var start = new ProcessStartInfo(executable) { UseShellExecute = true };
        // 데스크톱 패키지에 포함된 CLI는 독립 실행용 데몬 구성요소 없이 배포됨
        if (!claude && IsCodexDesktopExecutable(executable)) start.ArgumentList.Add("--no-daemon");
        if (session is not null)
        {
            if (!Guid.TryParseExact(session.Id, "D", out var id))
                throw new InvalidOperationException("올바른 세션 ID를 확인할 수 없습니다.");
            start.WorkingDirectory = session.Folder;
            start.ArgumentList.Add(claude ? "--resume" : "resume");
            start.ArgumentList.Add(id.ToString());
        }
        using var process = Process.Start(start);
    }

    private static bool IsCodexDesktopExecutable(string executable)
    {
        var packagedApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        var packagePath = Path.GetRelativePath(packagedApps, executable);
        var alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "codex.exe");
        return packagePath.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase)
            || string.Equals(executable, alias, StringComparison.OrdinalIgnoreCase);
    }

    private static string? OnPath(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(entry => entry.Trim('"')).Where(Path.IsPathFullyQualified).Select(folder => Path.Combine(folder, name)).FirstOrDefault(File.Exists);

    private static string? Existing(string file) => File.Exists(file) ? file : null;
}
