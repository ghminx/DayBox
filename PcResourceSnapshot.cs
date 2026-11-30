using System;
using System.Collections.Generic;
using System.Linq;

namespace DayBox;

internal sealed record GraphicsAdapter(string CounterId, string Name, ulong? DedicatedTotal, bool? Integrated)
{
    public bool IsDiscrete => Integrated == false;
}
internal readonly record struct ResourceCounter(string Name, double Value);
internal sealed record GraphicsUsage(string Name, double? Utilization, double? DedicatedUsed, ulong? DedicatedTotal);
internal sealed record PcResourceSnapshot(double? Cpu, ulong? RamUsed, ulong? RamTotal, GraphicsUsage[] Gpus)
{
    public static PcResourceSnapshot Create(double? cpu, ulong? ramUsed, ulong? ramTotal,
        IEnumerable<GraphicsAdapter> adapters, IEnumerable<ResourceCounter> engineCounters, IEnumerable<ResourceCounter> memoryCounters)
    {
        var discrete = adapters.Where(adapter => adapter.IsDiscrete).ToArray();
        var engines = engineCounters.Where(IsValid).Select(counter => (Engine: EngineId(counter.Name), counter.Value))
            .Where(counter => counter.Engine is not null)
            .GroupBy(counter => counter.Engine!, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Adapter: AdapterId(group.Key), Value: group.Sum(counter => counter.Value)))
            .ToLookup(engine => engine.Adapter, engine => engine.Value, StringComparer.OrdinalIgnoreCase);
        var memory = memoryCounters.Where(IsValid).ToLookup(counter => AdapterId(counter.Name),
            counter => counter.Value, StringComparer.OrdinalIgnoreCase);

        var gpus = discrete.Select(adapter => new GraphicsUsage(adapter.Name,
            engines.Contains(adapter.CounterId) ? Math.Min(100, engines[adapter.CounterId].Max()) : null,
            memory.Contains(adapter.CounterId) && adapter.DedicatedTotal != 0 ? memory[adapter.CounterId].Sum() : null,
            adapter.DedicatedTotal is > 0 ? adapter.DedicatedTotal : null)).ToArray();
        return new(cpu, ramUsed, ramTotal, gpus);
    }

    private static bool IsValid(ResourceCounter counter) => double.IsFinite(counter.Value) && counter.Value >= 0;

    private static string AdapterId(string name) => name.Length >= 26 && name.StartsWith("luid_", StringComparison.OrdinalIgnoreCase)
        ? name[..26] : "";

    private static string? EngineId(string name)
    {
        var start = name.IndexOf("luid_", StringComparison.OrdinalIgnoreCase);
        return start >= 0 && name.IndexOf("_eng_", start, StringComparison.OrdinalIgnoreCase) >= 0 ? name[start..] : null;
    }
}
