using System;
using System.IO;
using System.Runtime.InteropServices;

namespace DayBox;

internal static class WindowsShortcut
{
    internal static (string Executable, string Arguments, string WorkingDirectory)? Read(string file)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell");
        if (type is null || Activator.CreateInstance(type) is not { } shell) return null;
        try { return Read(shell, file); }
        finally { Marshal.ReleaseComObject(shell); }
    }

    internal static (string Executable, string Arguments, string WorkingDirectory)? Read(object shell, string file)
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
}
