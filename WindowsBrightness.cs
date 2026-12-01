using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using Microsoft.Win32;

namespace DayBox;

internal sealed record BrightnessMonitor(string Id, string Name, int? Percent);
internal sealed record BrightnessReading(BrightnessMonitor[] Monitors, int Applied = 0, int Failed = 0);

internal static class WindowsBrightness
{
    private const byte Luminance = 0x10;
    private const string DdcPrefix = "ddc:";
    private const string WmiPrefix = "wmi:";

    internal static BrightnessReading Read() => Access(null, null, false);
    internal static BrightnessReading Adjust(string? target, int value, bool relative) => Access(target, value, relative);
    internal static int Percentage(uint value, uint maximum) => (int)Math.Round(100d * Math.Min(value, maximum) / maximum);
    internal static uint NativeValue(int percent, uint maximum) => (uint)Math.Round(Math.Clamp(percent, 0, 100) * (double)maximum / 100);

    private static BrightnessReading Access(string? target, int? value, bool relative)
    {
        var monitors = new List<BrightnessMonitor>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int applied = 0, failed = 0;
        foreach (var monitor in ReadInternalDisplays(target, value, relative, () => applied++, () => failed++))
        {
            seen.Add(NormalizeDevice(monitor.Id[WmiPrefix.Length..]));
            monitors.Add(monitor);
        }

        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (screen, _, _, _) =>
        {
            var adapter = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(screen, ref adapter)) return true;
            var device = FindDisplayDevice(adapter.Device);
            var deviceId = device.Id;
            if (!string.IsNullOrWhiteSpace(deviceId) && seen.Contains(NormalizeDevice(deviceId))) return true;
            var name = HasModelName(device.Name) ? device.Name : DisplayNumber(adapter.Device);
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(screen, out var count) || count == 0)
            {
                monitors.Add(new("gdi:" + adapter.Device, name, null));
                return true;
            }
            var physical = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(screen, count, physical))
            {
                monitors.Add(new("gdi:" + adapter.Device, name, null));
                return true;
            }
            try
            {
                // 물리 화면과 장치 ID를 일대일로 연결할 수 있는 경우에만 조절
                if (physical.Length != 1 || string.IsNullOrWhiteSpace(deviceId))
                {
                    for (var index = 0; index < physical.Length; index++)
                        monitors.Add(new($"gdi:{adapter.Device}:{index}", physical[index].Description, null));
                    return true;
                }
                var id = DdcPrefix + deviceId;
                var item = physical[0];
                if (HasModelName(item.Description)) name = item.Description;
                else name = ReadModelName(deviceId) ?? name;
                if (!GetVCPFeatureAndVCPFeatureReply(item.Handle, Luminance, IntPtr.Zero, out var current, out var maximum) || maximum == 0)
                {
                    if (value.HasValue && string.Equals(target, id, StringComparison.OrdinalIgnoreCase)) failed++;
                    monitors.Add(new(id, name, null));
                    return true;
                }
                var percent = Percentage(current, maximum);
                if (value is { } requested && Matches(target, id))
                {
                    var write = NativeValue(relative ? percent + requested : requested, maximum);
                    if (relative && write == current && requested > 0 && current < maximum) write++;
                    if (relative && write == current && requested < 0 && current > 0) write--;
                    if (write == current || SetVCPFeature(item.Handle, Luminance, write) &&
                        GetVCPFeatureAndVCPFeatureReply(item.Handle, Luminance, IntPtr.Zero, out current, out maximum) && maximum > 0)
                    {
                        percent = Percentage(current, maximum);
                        applied++;
                    }
                    else failed++;
                }
                monitors.Add(new(id, name, percent));
                return true;
            }
            finally { DestroyPhysicalMonitors(count, physical); }
        }, IntPtr.Zero);

        return new(monitors.ToArray(), applied, failed);
    }

    private static bool Matches(string? target, string id) => target is null || string.Equals(target, id, StringComparison.OrdinalIgnoreCase);

    private static bool HasModelName(string? name) => !string.IsNullOrWhiteSpace(name) &&
        !name.Contains("Generic", StringComparison.OrdinalIgnoreCase) && !name.Contains("PnP", StringComparison.OrdinalIgnoreCase);

    private static string DisplayNumber(string adapter) => adapter.StartsWith(@"\\.\DISPLAY", StringComparison.OrdinalIgnoreCase) &&
        int.TryParse(adapter[11..], out var number) ? $"디스플레이 {number}" : adapter;

    private static string? ReadModelName(string device)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var parameters = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{NormalizeDevice(device)}\Device Parameters");
            return parameters?.GetValue("EDID") is byte[] edid ? EdidModelName(edid) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException) { return null; }
    }

    internal static string? EdidModelName(byte[] edid)
    {
        if (edid.Length < 128) return null;
        for (var at = 54; at <= 108; at += 18)
        {
            if (edid[at] != 0 || edid[at + 1] != 0 || edid[at + 2] != 0 || edid[at + 3] != 0xfc) continue;
            var name = Encoding.ASCII.GetString(edid, at + 5, 13).Trim('\0', '\r', '\n', ' ');
            if (name.Length > 0 && name.All(character => character is >= ' ' and <= '~')) return name;
        }
        return null;
    }

    private static DisplayDevice FindDisplayDevice(string adapter)
    {
        for (uint index = 0; ; index++)
        {
            var device = new DisplayDevice { Size = (uint)Marshal.SizeOf<DisplayDevice>() };
            if (!EnumDisplayDevices(adapter, index, ref device, 1)) return default;
            if ((device.Flags & 1) != 0) return device;
        }
    }

    internal static string NormalizeDevice(string identity)
    {
        var pieces = (identity.StartsWith(@"\\?\", StringComparison.Ordinal) ? identity[4..] : identity).Replace('#', '\\').Split('\\');
        if (pieces.Length < 3) return identity;
        var instance = pieces[2];
        var suffix = instance.LastIndexOf('_');
        if (suffix >= 0 && int.TryParse(instance[(suffix + 1)..], out _)) instance = instance[..suffix];
        return $@"{pieces[0]}\{pieces[1]}\{instance}";
    }

    private static List<BrightnessMonitor> ReadInternalDisplays(string? target, int? value, bool relative, Action success, Action failure)
    {
        var displays = new List<BrightnessMonitor>();
        if (!OperatingSystem.IsWindows()) return displays;
        object? locator = null, services = null, collection = null, methods = null;
        try
        {
            if (Type.GetTypeFromProgID("WbemScripting.SWbemLocator") is not { } type) return displays;
            locator = Activator.CreateInstance(type);
            services = ((dynamic)locator!).ConnectServer(".", @"root\wmi");
            collection = ((dynamic)services).ExecQuery("SELECT InstanceName,CurrentBrightness,Level FROM WmiMonitorBrightness WHERE Active=TRUE");
            foreach (object? row in (dynamic)collection)
            {
                if (row is null) continue;
                try
                {
                    var instance = (string)((dynamic)row).InstanceName;
                    var id = WmiPrefix + instance;
                    var percent = (int)((dynamic)row).CurrentBrightness;
                    if (value is { } requested && Matches(target, id))
                    {
                        try
                        {
                            var desired = Math.Clamp(relative ? percent + requested : requested, 0, 100);
                            if (((dynamic)row).Level is Array levels && levels.Length > 0 && desired != percent)
                            {
                                var allowed = levels.Cast<byte>().Where(level => !relative ||
                                    (requested > 0 ? level > percent : level < percent));
                                desired = allowed.DefaultIfEmpty((byte)percent).MinBy(level => Math.Abs(level - desired));
                            }
                            if (desired != percent)
                            {
                                methods ??= ((dynamic)services).ExecQuery("SELECT * FROM WmiMonitorBrightnessMethods WHERE Active=TRUE");
                                var accepted = false;
                                foreach (object? method in (dynamic)methods)
                                {
                                    if (method is null) continue;
                                    try
                                    {
                                        if (!string.Equals((string)((dynamic)method).InstanceName, instance, StringComparison.OrdinalIgnoreCase)) continue;
                                        accepted = (int)((dynamic)method).WmiSetBrightness(0, (byte)desired) == 0;
                                        break;
                                    }
                                    finally { Release(method); }
                                }
                                if (!accepted) { failure(); displays.Add(new(id, "내장 화면", percent)); continue; }
                            }
                            percent = desired;
                            success();
                        }
                        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { failure(); }
                    }
                    displays.Add(new(id, "내장 화면", percent));
                }
                finally { Release(row); }
            }
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException) { }
        finally { Release(methods); Release(collection); Release(services); Release(locator); }
        return displays;
    }

    private static void Release(object? value)
    {
        if (OperatingSystem.IsWindows() && value is not null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
    }

    private delegate bool EnumMonitor(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr parameter);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public uint Size;
        public int Left, Top, Right, Bottom, WorkLeft, WorkTop, WorkRight, WorkBottom;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public uint Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, EnumMonitor callback, IntPtr data);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string device, uint index, ref DisplayDevice display, uint flags);
    [DllImport("dxva2.dll")]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
    [DllImport("dxva2.dll")]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] physical);
    [DllImport("dxva2.dll")]
    private static extern bool DestroyPhysicalMonitors(uint count, [In] PhysicalMonitor[] physical);
    [DllImport("dxva2.dll")]
    private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr monitor, byte code, IntPtr type, out uint current, out uint maximum);
    [DllImport("dxva2.dll")]
    private static extern bool SetVCPFeature(IntPtr monitor, byte code, uint value);
}
