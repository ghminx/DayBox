using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace DayBox;

internal static class DeckStartMenu
{
    internal sealed record AppShortcut(string Label, string Link, string Executable, string Arguments);

    internal static IReadOnlyCollection<AppShortcut> Read(string currentTarget)
    {
        var apps = new Dictionary<(string Executable, string Arguments, string WorkingDirectory), AppShortcut>();
        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type is null) return apps.Values;

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
        };
        object? shell = null;
        try
        {
            shell = Activator.CreateInstance(type);
            if (shell is null) return apps.Values;
            foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            {
                var path = Environment.GetFolderPath(folder);
                if (!Directory.Exists(path)) continue;
                try
                {
                    foreach (var file in Directory.EnumerateFiles(path, "*.lnk", options))
                        AddShortcut(shell, file, currentTarget, apps);
                }
                catch (IOException) { }
            }
        }
        catch (COMException) { }
        finally { if (shell is not null) Marshal.ReleaseComObject(shell); }
        return apps.Values;
    }

    internal static string? ReadLaunchExecutable(string target)
    {
        if (target.Length < 3 || target[1] != ':' || !Path.IsPathFullyQualified(target)) return null;
        var extension = Path.GetExtension(target);
        if (extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)) return Path.GetFullPath(target);
        if (!extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || !File.Exists(target)) return null;

        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type is null) return null;
        object? shell = null;
        try
        {
            shell = Activator.CreateInstance(type);
            return shell is null ? null : ReadLink(shell, target)?.Executable;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { return null; }
        finally { if (shell is not null) Marshal.ReleaseComObject(shell); }
    }

    private static void AddShortcut(object shell, string file, string currentTarget,
        Dictionary<(string Executable, string Arguments, string WorkingDirectory), AppShortcut> apps)
    {
        var label = Path.GetFileNameWithoutExtension(file);
        if (ReadLink(shell, file) is not { } target || IsRemovalShortcut(label, target.Executable) ||
            !File.Exists(target.Executable)) return;
        var key = (target.Executable.ToUpperInvariant(), target.Arguments, target.WorkingDirectory.ToUpperInvariant());
        var app = new AppShortcut(label, file, target.Executable, target.Arguments);
        if (file.Equals(currentTarget, StringComparison.OrdinalIgnoreCase)) apps[key] = app;
        else apps.TryAdd(key, app);
    }

    private static (string Executable, string Arguments, string WorkingDirectory)? ReadLink(object shell, string file)
    {
        object? link = null;
        try
        {
            link = ((dynamic)shell).CreateShortcut(file);
            var shortcut = (dynamic)link!;
            string executable = Environment.ExpandEnvironmentVariables((string)shortcut.TargetPath);
            if (!Path.IsPathFullyQualified(executable) || !Path.GetExtension(executable).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                return null;
            string arguments = ((string)shortcut.Arguments).Trim();
            string workingDirectory = Environment.ExpandEnvironmentVariables((string)shortcut.WorkingDirectory);
            return (Path.GetFullPath(executable), arguments, Path.TrimEndingDirectorySeparator(workingDirectory));
        }
        catch (COMException) { return null; }
        finally { if (link is not null) Marshal.ReleaseComObject(link); }
    }

    private static bool IsRemovalShortcut(string label, string executable) =>
        label.Equals("Uninstall", StringComparison.OrdinalIgnoreCase) ||
        label.StartsWith("Uninstall ", StringComparison.OrdinalIgnoreCase) ||
        label.EndsWith(" Uninstall", StringComparison.OrdinalIgnoreCase) ||
        label.Equals("제거", StringComparison.Ordinal) || label.StartsWith("제거 ", StringComparison.Ordinal) ||
        label.EndsWith(" 제거", StringComparison.Ordinal) ||
        Regex.IsMatch(Path.GetFileNameWithoutExtension(executable), @"^(?:msiexec|uninstall(?:[._-].*)?|uninst|unins[0-9]*)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
