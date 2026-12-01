using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DayBox;

internal sealed record GraphicsAdapter(string CounterId, string Name, ulong? DedicatedTotal, bool? Integrated)
{
    public bool IsDiscrete => Integrated == false;
}
internal readonly record struct ResourceCounter(string Name, double Value);
internal sealed record GraphicsUsage(string Name, double? Utilization, double? DedicatedUsed, ulong? DedicatedTotal);
internal sealed record PcResourceSnapshot(double? Cpu, ulong? RamUsed, ulong? RamTotal, GraphicsUsage[] Gpus)
{
    private const RegexOptions ModelOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private static readonly Regex GraphicsModel = new("""
        \b(?:
            (?:Quadro\s+)?(?:RTX|GTX)\s+(?:PRO\s+)?\d{3,4}(?:\s*Ti)?(?:\s+SUPER)?
            (?:\s+(?:SFF\s+)?Ada\s+Generation|\s+Blackwell)?(?:\s+Laptop)?
            | RX\s+\d{3,4}(?:\s*(?:XTX|XT|GRE|M|S))?
            | Arc\s+[AB]\d{3}
        )\b
        """, ModelOptions | RegexOptions.IgnorePatternWhitespace);

    internal static string CpuDisplayName(string name)
    {
        var model = Regex.Replace(name.Trim(), @"\((?:R|TM)\)|^\d+(?:st|nd|rd|th)\s+Gen\s+(?=Intel\b)", "", ModelOptions);
        model = Regex.Replace(model,
            @"\s+(?:(?:\d+\s*-\s*Core\s+)?Processor|CPU)(?:\s+@\s*\d[\d.]*\s*[GM]Hz)?\s*$|\s+@\s*\d[\d.]*\s*[GM]Hz\s*$|\s+w/\s+(?:AMD\s+)?Radeon\b.*$",
            "", ModelOptions);
        return model.Length == 0 ? name.Trim() : model;
    }

    internal static string GpuDisplayName(string name)
    {
        var match = GraphicsModel.Match(name);
        return match.Success ? Regex.Replace(match.Value, @"(?<=\d)\s*ti\b", " Ti", ModelOptions) : name.Trim();
    }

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
