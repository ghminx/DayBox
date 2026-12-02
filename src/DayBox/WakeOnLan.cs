using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DayBox;

internal sealed record WakeTarget(string Name, string Mac, string? Ip = null)
{
    internal const int Limit = 32;
    internal const int NameLimit = 40;
    internal bool IsValid() => !string.IsNullOrWhiteSpace(Name) && Name == Name.Trim() &&
        Name.Length <= NameLimit && !Name.Any(char.IsControl) &&
        Mac is not null && Mac == WakeOnLan.NormalizeMac(Mac) &&
        (Ip is null || WakeOnLan.ParseIPv4(Ip)?.ToString() == Ip);
}

internal static class WakeOnLan
{
    internal sealed record Lan(int Index, IPAddress Address, IPAddress Broadcast, byte[] Mask);
    internal sealed record EthernetAdapter(string Name, string Mac);

    internal static string? NormalizeMac(string input)
    {
        if (!PhysicalAddress.TryParse(input.Trim(), out var address)) return null;
        var bytes = address.GetAddressBytes();
        return bytes.Length == 6 && (bytes[0] & 1) == 0 && bytes.Any(value => value != 0)
            ? BitConverter.ToString(bytes).Replace('-', ':') : null;
    }

    internal static IPAddress? ParseIPv4(string text)
    {
        if (!IPAddress.TryParse(text, out var address) || address.AddressFamily != AddressFamily.InterNetwork ||
            address.ToString() != text || IPAddress.IsLoopback(address)) return null;
        return address.GetAddressBytes()[0] is > 0 and < 224 ? address : null;
    }

    [SupportedOSPlatform("windows")]
    internal static EthernetAdapter[] EthernetAdapters()
    {
        return NetworkInterface.GetAllNetworkInterfaces().Where(adapter => IsEthernet(adapter.NetworkInterfaceType) && IsHardware(adapter))
            .Select(adapter => new { adapter.Name, Mac = NormalizeMac(adapter.GetPhysicalAddress().ToString()) })
            .Where(adapter => adapter.Mac is not null).Select(adapter => new EthernetAdapter(adapter.Name, adapter.Mac!))
            .DistinctBy(adapter => adapter.Mac).OrderBy(adapter => adapter.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    private static bool IsEthernet(NetworkInterfaceType type) => type is NetworkInterfaceType.Ethernet or
        NetworkInterfaceType.Ethernet3Megabit or NetworkInterfaceType.FastEthernetFx or
        NetworkInterfaceType.FastEthernetT or NetworkInterfaceType.GigabitEthernet;

    private static bool IsHardware(NetworkInterface adapter)
    {
        if (!Guid.TryParse(adapter.Id, out var id) || ConvertInterfaceGuidToLuid(in id, out var luid) != 0) return false;
        var row = new InterfaceRow { Luid = luid };
        return GetIfEntry2(ref row) == 0 && (row.Flags & 1) != 0;
    }

    internal static byte[] MagicPacket(string mac)
    {
        var address = PhysicalAddress.Parse(mac).GetAddressBytes();
        if (address.Length != 6) throw new ArgumentException("유선 랜 MAC 주소가 필요합니다.", nameof(mac));
        var packet = new byte[102];
        packet.AsSpan(0, 6).Fill(255);
        for (var offset = 6; offset < packet.Length; offset += 6)
            address.CopyTo(packet, offset);
        return packet;
    }

    internal static Lan[] Send(WakeTarget target)
    {
        var packet = MagicPacket(target.Mac);
        var sent = new List<Lan>();
        SocketException? lastError = null;
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up ||
                !(IsEthernet(adapter.NetworkInterfaceType) || adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)) continue;
            var properties = adapter.GetIPProperties();
            if (properties.GetIPv4Properties() is not { } ipv4) continue;
            foreach (var unicast in properties.UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || unicast.PrefixLength is < 1 or > 30) continue;
                var address = unicast.Address.GetAddressBytes();
                if (address[0] is 0 or 127 or >= 224) continue;
                var mask = unicast.IPv4Mask.GetAddressBytes();
                var broadcast = new IPAddress(address.Zip(mask, (value, subnet) => (byte)(value | ~subnet)).ToArray());
                try
                {
                    using var sender = new UdpClient(new IPEndPoint(unicast.Address, 0)) { EnableBroadcast = true };
                    sender.Send(packet, packet.Length, new IPEndPoint(broadcast, 9));
                    sent.Add(new(ipv4.Index, unicast.Address, broadcast, mask));
                }
                catch (SocketException ex) { lastError = ex; }
            }
        }
        if (sent.Count == 0)
            throw new InvalidOperationException(lastError is null ? "연결된 IPv4 네트워크가 없습니다." : lastError.Message, lastError);
        return [.. sent];
    }

    internal static (Lan Network, IPAddress Address)[] ProbeTargets(WakeTarget target, Lan[] networks)
    {
        if (target.Ip is { } ip && ParseIPv4(ip) is { } address)
            return networks.Where(network => OnLink(network, address)).Select(network => (network, address)).ToArray();

        var wanted = MacValue(target.Mac);
        if (GetIpNetTable2(2, out var table) != 0 || table == IntPtr.Zero) return [];
        try
        {
            var rows = new List<(Lan Network, IPAddress Address)>();
            var first = Marshal.OffsetOf<NeighborTable>(nameof(NeighborTable.FirstRow)).ToInt32();
            var stride = Marshal.SizeOf<NeighborRow>();
            var count = Marshal.ReadInt32(table);
            for (var i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<NeighborRow>(table + first + i * stride);
                if (row.PhysicalLength != 6 || (row.PhysicalStart & MacMask) != wanted) continue;
                var known = new IPAddress(row.Address.Ipv4);
                var network = networks.FirstOrDefault(item => item.Index == row.InterfaceIndex && OnLink(item, known));
                if (network is not null) rows.Add((network, known));
            }
            return [.. rows.Distinct()];
        }
        finally { FreeMibTable(table); }
    }

    internal static bool Replies(string mac, Lan network, IPAddress address)
    {
        var row = new NeighborRow { Address = SocketAddress(address), InterfaceIndex = network.Index };
        var source = SocketAddress(network.Address);
        return ResolveIpNetEntry2(ref row, in source) == 0 && row.PhysicalLength == 6 &&
            (row.PhysicalStart & MacMask) == MacValue(mac);
    }

    private static bool OnLink(Lan network, IPAddress address)
    {
        if (address.Equals(network.Address) || address.Equals(network.Broadcast)) return false;
        var local = network.Address.GetAddressBytes();
        return address.GetAddressBytes().Select((value, index) => (value & network.Mask[index]) == (local[index] & network.Mask[index])).All(match => match);
    }

    private const ulong MacMask = 0x0000FFFFFFFFFFFF;

    private static ulong MacValue(string mac)
    {
        Span<byte> bytes = stackalloc byte[8];
        bytes.Clear();
        PhysicalAddress.Parse(mac).GetAddressBytes().CopyTo(bytes);
        return BinaryPrimitives.ReadUInt64LittleEndian(bytes);
    }

    private static InternetAddress SocketAddress(IPAddress address) =>
        new() { Family = 2, Ipv4 = BinaryPrimitives.ReadUInt32LittleEndian(address.GetAddressBytes()) };

    [StructLayout(LayoutKind.Explicit, Size = 28)]
    private struct InternetAddress
    {
        [FieldOffset(0)] internal ushort Family;
        [FieldOffset(4)] internal uint Ipv4;
    }

    // Windows SDK의 SOCKADDR_INET 및 MIB_IPNET_ROW2에서 사용하는 IPv4·MAC 필드 위치
    [StructLayout(LayoutKind.Explicit, Size = 96)]
    private struct NeighborRow
    {
        [FieldOffset(0)] internal InternetAddress Address;
        [FieldOffset(40)] internal int InterfaceIndex;
        [FieldOffset(44)] internal ulong PhysicalStart;
        [FieldOffset(76)] internal uint PhysicalLength;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NeighborTable
    {
        internal uint Count;
        internal NeighborRow FirstRow;
    }

    // MIB_IF_ROW2에서 인터페이스 식별자와 물리 장치 플래그만 사용
    [StructLayout(LayoutKind.Explicit, Size = 1352)]
    private struct InterfaceRow
    {
        [FieldOffset(0)] internal ulong Luid;
        [FieldOffset(1152)] internal byte Flags;
    }

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint ConvertInterfaceGuidToLuid(in Guid guid, out ulong luid);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint GetIfEntry2(ref InterfaceRow row);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint GetIpNetTable2(ushort family, out IntPtr table);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern void FreeMibTable(IntPtr table);

    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern uint ResolveIpNetEntry2(ref NeighborRow row, in InternetAddress sourceAddress);
}
