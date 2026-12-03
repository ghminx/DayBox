using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace DayBox;

internal enum PeripheralKind { Other, Keyboard, Mouse, Headphones }
internal enum PeripheralConnection { Bluetooth, UsbDongle, UsbCable }

internal sealed record PeripheralBattery(string Name, PeripheralKind Kind, int Percent, PeripheralConnection Connection,
    bool Charging = false, bool Stale = false);
internal sealed record PeripheralBatteryProbe(string Key, PeripheralBattery? Reading);

internal sealed class PeripheralBatteryList
{
    private Dictionary<string, (PeripheralBattery Reading, int Misses)> previous = new(StringComparer.OrdinalIgnoreCase);

    internal PeripheralBattery[] Update(IEnumerable<PeripheralBatteryProbe> probes)
    {
        var next = new Dictionary<string, (PeripheralBattery Reading, int Misses)>(StringComparer.OrdinalIgnoreCase);
        foreach (var probe in probes)
        {
            if (probe.Reading is { } reading) next[probe.Key] = (reading, 0);
            else if (previous.TryGetValue(probe.Key, out var last) && last.Misses < 2)
                next[probe.Key] = (last.Reading with { Stale = true, Charging = false }, last.Misses + 1);
        }
        previous = next;
        return next.Values.Select(item => item.Reading).OrderBy(device => device.Kind)
            .ThenBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
}

internal static class WindowsPeripheralBattery
{
    private const string MouseReceiverId = "vid_373b&pid_1085";
    private const string MouseCableId = "vid_3554&pid_f58f";
    private static readonly Guid HidClass = new("4d1e55b2-f16f-11cf-88cb-001111000030");
    private static readonly PropertyKey BatteryLevel = new(new("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), 2);
    private static readonly PropertyKey Connected = new(new("83DA6326-97A6-4088-9453-A1923F573B29"), 15);
    private static readonly PropertyKey FriendlyName = new(new("a45c254e-df1c-4efd-8020-67d146a850e0"), 14);
    private static readonly Regex Address = new(@"^(?:BTH(?:ENUM|LE)\\DEV_|BTHENUM\\[^\\]+\\[^\\]*&)([0-9A-F]{12})(?:_C[0-9A-F]{8}(?=$)|(?=\\|$))",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static async Task<PeripheralBatteryProbe[]> ReadAsync(CancellationToken token)
    {
        var devices = ReadBluetooth();
        var paths = HidPaths();
        const string keyboard = "vid_0c45&pid_fefe", headset = "vid_1038&pid_2232&mi_03";
        var usb = await Task.WhenAll(
            ProbeUsb(keyboard, found => ReadUsbAsync(found, keyboard, 0xff60, 0x61, 33, token)),
            ProbeMouseAsync(paths, (found, id) => ReadUsbAsync(found, id, 0xff02, 2, 17, token)),
            ProbeUsb(headset, found => ReadNova5Async(found, token))).ConfigureAwait(false);
        return [.. devices, .. usb.OfType<PeripheralBatteryProbe>()];

        async Task<PeripheralBatteryProbe?> ProbeUsb(string id, Func<string[], Task<PeripheralBattery?>> read)
        {
            if (paths is null) return new(id, null);
            if (!paths.Any(path => path.Contains(id, StringComparison.OrdinalIgnoreCase))) return null;
            return new(id, await read(paths).ConfigureAwait(false));
        }
    }

    internal static async Task<PeripheralBatteryProbe?> ProbeMouseAsync(string[]? paths, Func<string[], string, Task<PeripheralBattery?>> read)
    {
        if (paths is null) return new(MouseReceiverId, null);
        var hasCable = paths.Any(path => path.Contains(MouseCableId, StringComparison.OrdinalIgnoreCase));
        if (hasCable && await read(paths, MouseCableId).ConfigureAwait(false) is { } wired)
            return new(MouseReceiverId, wired with { Connection = PeripheralConnection.UsbCable });
        if (paths.Any(path => path.Contains(MouseReceiverId, StringComparison.OrdinalIgnoreCase)))
            return new(MouseReceiverId, await read(paths, MouseReceiverId).ConfigureAwait(false));
        return hasCable ? new(MouseReceiverId, null) : null;
    }

    private static List<PeripheralBatteryProbe> ReadBluetooth()
    {
        const uint present = 0x100;
        if (CM_Get_Device_ID_List_Size(out var size, IntPtr.Zero, present) != 0) return [];
        var ids = new char[size];
        if (CM_Get_Device_ID_List(IntPtr.Zero, ids, size, present) != 0) return [];

        var nodes = new List<(string Key, bool? Connected, int? Level, string Name)>();
        foreach (var id in Split(ids))
        {
            if (!id.StartsWith(@"BTHENUM\", StringComparison.OrdinalIgnoreCase) &&
                !id.StartsWith(@"BTHLE\", StringComparison.OrdinalIgnoreCase)) continue;
            if (CM_Locate_DevNode(out var node, id, 0) != 0) continue;
            var match = Address.Match(id);
            var connection = ReadByte(node, Connected);
            var percent = ReadByte(node, BatteryLevel);
            if (connection is null && percent is null) continue;
            var name = ReadProperty(node, FriendlyName, new byte[512], out var length) is { } value
                ? Encoding.Unicode.GetString(value, 0, (int)length).TrimEnd('\0') : "";
            nodes.Add((match.Success ? match.Groups[1].Value : id,
                connection is null ? null : connection != 0, percent, name));
        }

        return ProbeBluetooth(nodes);
    }

    internal static List<PeripheralBattery> SelectBluetoothReadings(IEnumerable<(string Key, bool? Connected, int? Level, string Name)> nodes)
        => ProbeBluetooth(nodes).Select(probe => probe.Reading).OfType<PeripheralBattery>().ToList();

    private static List<PeripheralBatteryProbe> ProbeBluetooth(IEnumerable<(string Key, bool? Connected, int? Level, string Name)> nodes)
    {
        var result = new List<PeripheralBatteryProbe>();
        foreach (var group in nodes.GroupBy(node => node.Key, StringComparer.OrdinalIgnoreCase))
        {
            bool active = group.Any(node => node.Connected == true);
            if (!active && group.Any(node => node.Connected == false)) continue;
            var reading = group.Where(node => node.Level is >= 0 and <= 100)
                .OrderByDescending(node => KindOf(node.Name) != PeripheralKind.Other)
                .ThenByDescending(node => node.Connected == true)
                .ThenByDescending(node => node.Name.Length > 0).FirstOrDefault();
            if (reading.Level is int percent)
                result.Add(new(group.Key, new(reading.Name.Length != 0 ? reading.Name : "Bluetooth 기기", KindOf(reading.Name), percent,
                    PeripheralConnection.Bluetooth)));
            else if (active) result.Add(new(group.Key, null));
        }
        return result;
    }

    private static PeripheralKind KindOf(string name)
    {
        if (Regex.IsMatch(name, "headset|headphone|earbud|airpods|buds|arctis", RegexOptions.IgnoreCase)) return PeripheralKind.Headphones;
        if (Regex.IsMatch(name, "keyboard|키보드|\\bkeys\\b", RegexOptions.IgnoreCase)) return PeripheralKind.Keyboard;
        if (Regex.IsMatch(name, "mouse|마우스|trackball|mx master", RegexOptions.IgnoreCase)) return PeripheralKind.Mouse;
        return PeripheralKind.Other;
    }

    private static byte? ReadByte(uint node, PropertyKey key) =>
        ReadProperty(node, key, new byte[8], out uint length) is { } data && length > 0 ? data[0] : null;

    private static byte[]? ReadProperty(uint node, PropertyKey key, byte[] data, out uint size)
    {
        size = (uint)data.Length;
        return CM_Get_DevNode_Property(node, ref key, out _, data, ref size, 0) == 0 ? data : null;
    }

    private static async Task<PeripheralBattery?> ReadUsbAsync(string[] paths, string id, ushort page, ushort usage,
        int reportLength, CancellationToken token)
    {
        bool keyboard = reportLength == 33;
        var candidates = paths.Where(path => path.Contains(id, StringComparison.OrdinalIgnoreCase) &&
            Matches(path, page, usage, reportLength, keyboard)).ToArray();
        if (candidates.Length != 1) return null;
        using var handle = Open(candidates[0], 0xC0000000, 0x40000000);
        if (handle.IsInvalid) return null;
        try
        {
            using var stream = new FileStream(handle, FileAccess.ReadWrite, 1, isAsync: true);
            var request = new byte[reportLength];
            if (keyboard)
            {
                // SONiX 수신기의 잔량 전용 조회와 해당 응답 확인
                request[1] = 0x20;
                request[2] = 1;
                request[32] = 0x21;
                var reading = await QueryAsync(stream, request, ParseSonix, token).ConfigureAwait(false);
                if (reading is null)
                {
                    request = new byte[33];
                    request[1] = 0xaa;
                    request[2] = 0x10;
                    request[3] = 0x18;
                    reading = await QueryAsync(stream, request, ParseSonixInfo, token).ConfigureAwait(false);
                }
                return reading is { } level ? new("AULA F108Pro V2", PeripheralKind.Keyboard, level.Percent, PeripheralConnection.UsbDongle) : null;
            }

            // CompX 프레임의 잔량 조회와 체크섬
            request[0] = 8;
            request[1] = 4;
            request[16] = 85 - 8 - 4;
            var mouse = await QueryAsync(stream, request, ParseCompX, token).ConfigureAwait(false);
            return mouse is { } battery ? new("무선 마우스", PeripheralKind.Mouse, battery.Percent, PeripheralConnection.UsbDongle, battery.Charging) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return null;
        }
    }

    internal static (int Percent, bool Charging)? ParseSonix(byte[] data) =>
        data.Length == 33 && data[0] == 0 && data[1] == 0x20 && data[2] == 1 && data[3] == 0 && data[4] is >= 1 and <= 100
            ? (data[4], false) : null;

    internal static (int Percent, bool Charging)? ParseSonixInfo(byte[] data) =>
        data.Length == 33 && data[0] == 0 && data[1] == 0x55 && data[2] == 0x10 && data[25] == 2 && data[26] is >= 1 and <= 100
            ? (data[26], false) : null;

    internal static (int Percent, bool Charging)? ParseCompX(byte[] data) =>
        data.Length == 17 && data[0] == 8 && data[1] == 4 && data[6] <= 100 && data[7] <= 1
            ? (data[6], data[7] == 1) : null;

    private static async Task<PeripheralBattery?> ReadNova5Async(string[] paths, CancellationToken token)
    {
        var candidates = paths.Where(path => path.Contains("vid_1038&pid_2232&mi_03", StringComparison.OrdinalIgnoreCase) &&
            Matches(path, 0xffc0, 1, 65, false)).ToArray();
        if (candidates.Length != 1) return null;
        using var handle = Open(candidates[0], 0xC0000000, 0x40000000);
        if (handle.IsInvalid) return null;
        try
        {
            using var stream = new FileStream(handle, FileAccess.ReadWrite, 1, isAsync: true);
            var request = new byte[65];
            request[1] = 0xb0;
            var reading = await QueryAsync(stream, request, ParseNova5, token).ConfigureAwait(false);
            return reading is { } level ? new("SteelSeries Arctis Nova 5", PeripheralKind.Headphones, level.Percent,
                PeripheralConnection.UsbDongle, level.Charging) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return null;
        }
    }

    internal static (int Percent, bool Charging)? ParseNova5(byte[] data) =>
        data.Length == 65 && data[0] == 0 && data[1] == 0xb0 && data[2] is 1 or 3 && data[4] <= 100
            ? (data[4], data[5] == 1) : null;

    private static async Task<(int Percent, bool Charging)?> QueryAsync(FileStream stream, byte[] request,
        Func<byte[], (int Percent, bool Charging)?> parse, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMilliseconds(1400));
        try
        {
            await stream.WriteAsync(request.AsMemory(), deadline.Token).ConfigureAwait(false);
            var reply = new byte[request.Length];
            while (true)
            {
                var count = await stream.ReadAsync(reply.AsMemory(), deadline.Token).ConfigureAwait(false);
                if (count == 0) break;
                if (count == reply.Length && parse(reply) is { } value) return value;
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        return null;
    }

    private static bool Matches(string path, ushort page, ushort usage, int reportLength, bool keyboard)
    {
        using var handle = Open(path, 0, 0);
        if (handle.IsInvalid || !HidD_GetPreparsedData(handle, out var data)) return false;
        try
        {
            if (HidP_GetCaps(data, out var caps) != 0x110000 || caps.UsagePage != page || caps.Usage != usage ||
                caps.Input != reportLength || caps.Output != reportLength) return false;
            if (!keyboard) return true;
            var name = new byte[256];
            return HidD_GetProductString(handle, name, name.Length) &&
                Encoding.Unicode.GetString(name).TrimEnd('\0').Equals("AULA F108Pro V2 Dongle", StringComparison.OrdinalIgnoreCase);
        }
        finally { HidD_FreePreparsedData(data); }
    }

    private static string[]? HidPaths()
    {
        var guid = HidClass;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (CM_Get_Device_Interface_List_Size(out var size, ref guid, IntPtr.Zero, 0) != 0) return null;
            var buffer = new char[size];
            if (CM_Get_Device_Interface_List(ref guid, IntPtr.Zero, buffer, size, 0) == 0) return Split(buffer);
        }
        return null;
    }

    private static string[] Split(char[] buffer) => new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    private static SafeFileHandle Open(string path, uint access, uint flags) => CreateFile(path, access, 3, IntPtr.Zero, 3, flags, IntPtr.Zero);

    [StructLayout(LayoutKind.Sequential)]
    private record struct PropertyKey(Guid Format, uint Id);

    [StructLayout(LayoutKind.Sequential)]
    private struct HidCaps
    {
        public ushort Usage, UsagePage, Input, Output, Feature;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)] public ushort[] Reserved;
        public ushort LinkNodes, InputButtons, InputValues, InputIndices, OutputButtons, OutputValues, OutputIndices,
            FeatureButtons, FeatureValues, FeatureIndices;
    }

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW")]
    private static extern uint CM_Get_Device_ID_List_Size(out uint size, IntPtr filter, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW", CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_ID_List(IntPtr filter, [Out] char[] buffer, uint size, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode)]
    private static extern uint CM_Locate_DevNode(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")]
    private static extern uint CM_Get_DevNode_Property(uint node, ref PropertyKey key, out uint type, [Out] byte[] data, ref uint size, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_List_SizeW")]
    private static extern uint CM_Get_Device_Interface_List_Size(out uint size, ref Guid guid, IntPtr id, uint flags);
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_Interface_ListW", CharSet = CharSet.Unicode)]
    private static extern uint CM_Get_Device_Interface_List(ref Guid guid, IntPtr id, [Out] char[] buffer, uint size, uint flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string path, uint access, uint shares, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_FreePreparsedData(IntPtr data);
    [DllImport("hid.dll")] [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetProductString(SafeFileHandle handle, [Out] byte[] name, int size);
    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr data, out HidCaps caps);
}
