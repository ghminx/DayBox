using System;
using System.Runtime.InteropServices;

namespace DayBox;

internal sealed class WindowsResourceSampler : IDisposable
{
    private const uint DoubleFormat = 0x200;
    private const uint NoCap = 0x8000;
    private const uint MoreData = 0x800007D2;

    private readonly PcMetric metrics;
    private readonly GraphicsAdapter[] adapters;
    private readonly IntPtr query;
    private readonly IntPtr cpu;
    private readonly IntPtr engines;
    private readonly IntPtr dedicated;

    public WindowsResourceSampler(PcMetric metrics)
    {
        this.metrics = metrics;
        adapters = (metrics & (PcMetric.Gpu | PcMetric.Vram)) != 0 ? WindowsGraphicsAdapters.Read() : [];
        var hasDiscrete = Array.Exists(adapters, adapter => adapter.IsDiscrete);
        if (!metrics.HasFlag(PcMetric.Cpu) && !hasDiscrete) return;
        if (PdhOpenQuery(null, IntPtr.Zero, out query) != 0) return;

        if (metrics.HasFlag(PcMetric.Cpu)) cpu = AddCounter(@"\Processor Information(_Total)\% Processor Time");
        if (hasDiscrete && metrics.HasFlag(PcMetric.Gpu)) engines = AddCounter(@"\GPU Engine(*)\Utilization Percentage");
        if (hasDiscrete && metrics.HasFlag(PcMetric.Vram)) dedicated = AddCounter(@"\GPU Adapter Memory(*)\Dedicated Usage");
        if (cpu != IntPtr.Zero || engines != IntPtr.Zero) PdhCollectQueryData(query);
    }

    public PcResourceSnapshot Read()
    {
        var memory = new MemoryStatus { Size = (uint)Marshal.SizeOf<MemoryStatus>() };
        var hasRam = metrics.HasFlag(PcMetric.Ram) && GlobalMemoryStatusEx(ref memory) &&
            memory.TotalPhysical > 0 && memory.AvailablePhysical <= memory.TotalPhysical;
        var collected = query != IntPtr.Zero && PdhCollectQueryData(query) == 0;
        double? cpuUsage = collected && cpu != IntPtr.Zero && PdhGetFormattedCounterValue(cpu, DoubleFormat, IntPtr.Zero, out var value) == 0 &&
            value.Status <= 1 && double.IsFinite(value.Number) ? Math.Clamp(value.Number, 0, 100) : null;
        return PcResourceSnapshot.Create(cpuUsage, hasRam ? memory.TotalPhysical - memory.AvailablePhysical : null,
            hasRam ? memory.TotalPhysical : null, adapters,
            collected ? ReadCounters(engines) : [], collected ? ReadCounters(dedicated) : []);
    }

    private IntPtr AddCounter(string path) => PdhAddEnglishCounter(query, path, IntPtr.Zero, out var counter) == 0
        ? counter : IntPtr.Zero;

    private static ResourceCounter[] ReadCounters(IntPtr counter)
    {
        if (counter == IntPtr.Zero) return [];
        uint bytes = 0;
        if (PdhGetFormattedCounterArray(counter, DoubleFormat | NoCap, ref bytes, out _, IntPtr.Zero) != MoreData) return [];
        var buffer = Marshal.AllocHGlobal(checked((int)bytes));
        try
        {
            if (PdhGetFormattedCounterArray(counter, DoubleFormat | NoCap, ref bytes, out var count, buffer) != 0) return [];
            var values = new ResourceCounter[count];
            var size = Marshal.SizeOf<CounterItem>();
            var valid = 0;
            for (var index = 0; index < values.Length; index++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(IntPtr.Add(buffer, index * size));
                if (item.Value.Status <= 1 && Marshal.PtrToStringUni(item.Name) is { } name)
                    values[valid++] = new(name, item.Value.Number);
            }
            return values[..valid];
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (query != IntPtr.Zero) PdhCloseQuery(query);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FormattedValue
    {
        public uint Status;
        public double Number;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CounterItem
    {
        public IntPtr Name;
        public FormattedValue Value;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Size, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);

    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? source, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, IntPtr type, out FormattedValue value);

    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bytes, out uint count, IntPtr buffer);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
