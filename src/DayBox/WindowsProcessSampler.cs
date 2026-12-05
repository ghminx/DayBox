using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace DayBox;

internal sealed record ProcessTarget(int Id, long Started, string Name, string? Path, bool HasWindow, string? AppId = null);
internal sealed record ProcessReading(ProcessTarget Target, double? Cpu, long? Memory);
internal sealed record ProcessGroup(string Key, string Name, string? Path, string? AppId, ProcessReading[] Processes, string? Publisher)
{
    internal double? Cpu { get; } = Processes.Any(item => item.Cpu.HasValue) ? Processes.Sum(item => item.Cpu ?? 0) : null;
    internal long? Memory { get; } = Processes.All(item => item.Memory.HasValue) ? Processes.Sum(item => item.Memory) : null;
}

internal enum ProcessActionResult { Requested, Exited, Protected, Denied, NoWindow }

internal sealed class WindowsProcessSampler
{
    private const uint Query = 0x1000;
    private const uint Terminate = 1;
    private const uint ProcessSnapshot = 2;
    private const int InsufficientBuffer = 122;
    private static readonly int Session = ReadCurrentSession();
    private static readonly HashSet<string> ProtectedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "DayBox", "System", "Registry", "Idle", "csrss", "dwm", "winlogon", "wininit", "services", "lsass", "smss", "svchost",
        "explorer", "taskhostw", "sihost", "ctfmon", "RuntimeBroker", "ShellExperienceHost", "ShellHost", "StartMenuExperienceHost",
        "SearchHost", "SearchApp", "conhost", "OpenConsole", "LogonUI", "fontdrvhost", "TextInputHost", "userinit", "LockApp"
    };
    private Dictionary<int, (ProcessTarget Target, TimeSpan Cpu)> previous = [];
    private long lastRead;
    private readonly Dictionary<string, (string Name, string? Publisher)> appMetadata = new(StringComparer.OrdinalIgnoreCase);

    internal ProcessGroup[] Read()
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(lastRead, now).TotalSeconds;
        var parents = ReadParents();
        var next = new Dictionary<int, (ProcessTarget Target, TimeSpan Cpu)>();
        var readings = new List<ProcessReading>();
        foreach (var process in Process.GetProcesses())
        {
            using var entry = process;
            try
            {
                if (entry.SessionId != Session) continue;
                using var handle = OpenProcess(Query, false, entry.Id);
                if (handle.IsInvalid || !GetProcessTimes(handle, out var started, out var exited, out var kernel, out var user) || exited != 0) continue;
                var total = TimeSpan.FromTicks(kernel + user);
                var same = previous.TryGetValue(entry.Id, out var old) && old.Target.Started == started;
                var path = same && old.Target.Path is not null ? old.Target.Path : ReadPath(entry);
                var appId = same ? old.Target.AppId : ReadAppId(handle);
                var target = new ProcessTarget(entry.Id, started, entry.ProcessName, path, entry.MainWindowHandle != IntPtr.Zero, appId);
                double? cpu = same && elapsed > 0
                    ? Math.Clamp((total - old.Cpu).TotalSeconds / elapsed / Environment.ProcessorCount * 100, 0, 100) : null;
                readings.Add(new(target, cpu, ReadPrivateWorkingSet(handle)));
                next[entry.Id] = (target, total);
            }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
        }
        previous = next;
        lastRead = now;
        return Group(readings, parents);
    }

    internal ProcessGroup[] Group(IReadOnlyList<ProcessReading> readings, IReadOnlyDictionary<int, int> parents)
    {
        var byId = readings.ToDictionary(item => item.Target.Id, item => item.Target);
        return readings.GroupBy(item => GroupOwner(item.Target), StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var target = group.Select(item => item.Target).Where(item => StringComparer.OrdinalIgnoreCase.Equals(OwnerKey(item), group.Key))
                    .OrderByDescending(item => item.HasWindow).ThenBy(item => item.Started).First();
                var (name, publisher) = MetadataFor(target);
                return new ProcessGroup(group.Key, name, target.Path, target.AppId,
                    group.OrderBy(item => item.Target.Id).ToArray(), publisher);
            }).ToArray();

        string GroupOwner(ProcessTarget target)
        {
            var current = target;
            while (IsWebView(current) && parents.TryGetValue(current.Id, out var parentId) &&
                   byId.TryGetValue(parentId, out var parent) && parent.Started < current.Started &&
                   (IsWebView(parent) || parent.Path is not null || parent.AppId is not null))
                current = parent;
            return OwnerKey(IsWebView(current) ? target : current);
        }
    }

    private static bool IsWebView(ProcessTarget target) => target.Name.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase);
    private static string OwnerKey(ProcessTarget target) => target.AppId is { } appId ? "app:" + appId : target.Path ?? "name:" + target.Name;

    internal static string? ReadAppId(SafeProcessHandle handle)
    {
        uint length = 0;
        if (GetApplicationUserModelId(handle, ref length, null) != InsufficientBuffer) return null;
        var buffer = new StringBuilder(checked((int)length));
        return GetApplicationUserModelId(handle, ref length, buffer) == 0 ? buffer.ToString() : null;
    }

    private static long? ReadPrivateWorkingSet(SafeProcessHandle handle)
    {
        var size = (uint)Marshal.SizeOf<ProcessMemory>();
        var data = new ProcessMemory { Size = size };
        return K32GetProcessMemoryInfo(handle, ref data, size) && data.Size == size ? (long)data.PrivateWorkingSet : null;
    }

    private static Dictionary<int, int> ReadParents()
    {
        var result = new Dictionary<int, int>();
        using var snapshot = CreateToolhelp32Snapshot(ProcessSnapshot, 0);
        if (snapshot.IsInvalid) return result;
        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        if (!Process32First(snapshot, ref entry)) return result;
        do { result[entry.Id] = entry.ParentId; } while (Process32Next(snapshot, ref entry));
        return result;
    }

    internal static string? ReadPath(Process process)
    {
        try { return process.MainModule?.FileName; }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) { return null; }
    }

    private (string Name, string? Publisher) MetadataFor(ProcessTarget target)
    {
        if (target.Path is not { } path) return (target.Name, null);
        if (appMetadata.TryGetValue(path, out var metadata)) return metadata;
        var display = target.Name;
        string? publisher = null;
        try
        {
            var version = FileVersionInfo.GetVersionInfo(path);
            publisher = version.CompanyName?.Trim();
            var description = version.FileDescription?.Trim();
            if (string.IsNullOrEmpty(description) || description.Equals(target.Name, StringComparison.OrdinalIgnoreCase))
                description = version.ProductName?.Trim();
            if (!string.IsNullOrEmpty(description)) display = description;
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or UnauthorizedAccessException) { }
        return appMetadata[path] = (display, publisher);
    }

    internal static bool IsProtected(ProcessTarget target) => target.Id == Environment.ProcessId || target.Path is null ||
        ProtectedNames.Contains(target.Name) || ProtectedNames.Contains(Path.GetFileNameWithoutExtension(target.Path));

    internal static ProcessActionResult Act(ProcessTarget target, bool force)
    {
        if (IsProtected(target)) return ProcessActionResult.Protected;
        // 시작 시각 검증과 강제 종료에 동일한 핸들 사용으로 PID 재사용 보호
        using var handle = OpenProcess(force ? Query | Terminate : Query, false, target.Id);
        if (handle.IsInvalid) return Marshal.GetLastWin32Error() == 87 ? ProcessActionResult.Exited : ProcessActionResult.Denied;
        if (!GetProcessTimes(handle, out var started, out var exited, out _, out _)) return ProcessActionResult.Denied;
        if (started != target.Started || exited != 0) return ProcessActionResult.Exited;
        if (!ProcessIdToSessionId(target.Id, out var session) || session != Session || !IsProcessCritical(handle, out var critical))
            return ProcessActionResult.Denied;
        if (critical) return ProcessActionResult.Protected;
        if (force) return TerminateProcess(handle, 1) ? ProcessActionResult.Requested : ProcessActionResult.Denied;

        try
        {
            using var process = Process.GetProcessById(target.Id);
            if (process.StartTime.ToFileTimeUtc() != target.Started) return ProcessActionResult.Exited;
            return process.CloseMainWindow() ? ProcessActionResult.Requested : ProcessActionResult.NoWindow;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return ProcessActionResult.Exited; }
        catch (Win32Exception) { return ProcessActionResult.Denied; }
    }

    private static int ReadCurrentSession()
    {
        using var process = Process.GetCurrentProcess();
        return process.SessionId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessMemory
    {
        public uint Size, PageFaultCount;
        public nuint PeakWorkingSet, WorkingSet, PeakPagedPool, PagedPool, PeakNonPagedPool, NonPagedPool,
            PagefileUsage, PeakPagefileUsage, PrivateUsage, PrivateWorkingSet;
        public ulong SharedCommitUsage;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry
    {
        public uint Size, Usage;
        public int Id;
        public nuint DefaultHeap;
        public uint ModuleId, Threads;
        public int ParentId, Priority;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Executable;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool K32GetProcessMemoryInfo(SafeProcessHandle process, ref ProcessMemory counters, uint size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetApplicationUserModelId(SafeProcessHandle process, ref uint length, StringBuilder? appId);

    [DllImport("kernel32.dll")]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);

    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW")]
    private static extern bool Process32First(SafeFileHandle snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", EntryPoint = "Process32NextW")]
    private static extern bool Process32Next(SafeFileHandle snapshot, ref ProcessEntry entry);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ProcessIdToSessionId(int processId, out int session);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsProcessCritical(SafeProcessHandle process, [MarshalAs(UnmanagedType.Bool)] out bool critical);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);
}
