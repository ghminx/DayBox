using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DayBox;

internal sealed record ResourceTemperatures(double? Cpu, IReadOnlyDictionary<string, double?> Gpus)
{
    internal static ResourceTemperatures Empty { get; } = new(null, new Dictionary<string, double?>());

    internal double? ForGpu(string name) => Gpus.TryGetValue(Normalize(name), out var temperature) ? temperature : null;

    internal static string Normalize(string name)
    {
        var text = name.Trim();
        return text.StartsWith("NVIDIA ", StringComparison.OrdinalIgnoreCase) ? text[7..] : text;
    }
}

internal static class WindowsThermalReader
{
    private static readonly HttpClient LocalSensors = new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromMilliseconds(700), MaxResponseContentBufferSize = 1024 * 1024
    };

    internal static async Task<ResourceTemperatures> ReadAsync(bool cpu, bool gpu, CancellationToken token)
    {
        var monitor = await ReadLocalMonitor(token).ConfigureAwait(false);
        if (!gpu) return monitor;
        var driverGpus = await ReadNvidiaDriver(token).ConfigureAwait(false);
        foreach (var (name, temperature) in monitor.Gpus) driverGpus.TryAdd(name, temperature);
        return new(cpu ? monitor.Cpu : null, driverGpus);
    }

    private static async Task<ResourceTemperatures> ReadLocalMonitor(CancellationToken token)
    {
        try
        {
            var json = await LocalSensors.GetByteArrayAsync("http://127.0.0.1:8085/data.json", token).ConfigureAwait(false);
            using var document = JsonDocument.Parse(json);
            return ParseMonitor(document.RootElement);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is OperationCanceledException && !token.IsCancellationRequested)
        { return ResourceTemperatures.Empty; }
    }

    internal static ResourceTemperatures ParseMonitor(JsonElement root)
    {
        double? cpu = null;
        var gpus = new Dictionary<string, double?>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in Walk(root))
        {
            var id = Text(node, "HardwareId");
            if (id.StartsWith("/intelcpu/", StringComparison.OrdinalIgnoreCase) || id.StartsWith("/amdcpu/", StringComparison.OrdinalIgnoreCase))
            {
                var sensors = Walk(node).Where(IsTemperature).ToArray();
                var value = FirstTemperature(sensors, "CPU Package", "Core (Tctl/Tdie)", "CPU (Tctl/Tdie)", "Core (Tdie)");
                if (value is { } package) cpu = cpu is { } previous ? Math.Max(previous, package) : package;
            }
            else if (id.StartsWith("/gpu-", StringComparison.OrdinalIgnoreCase))
            {
                var name = ResourceTemperatures.Normalize(Text(node, "Text"));
                var value = FirstTemperature(Walk(node).Where(IsTemperature).ToArray(), "GPU Core", "GPU Package");
                if (name.Length != 0 && !gpus.TryAdd(name, value)) gpus[name] = null;
            }
        }
        return new(cpu, gpus);
    }

    private static bool IsTemperature(JsonElement node) => Text(node, "Type") == "Temperature" ||
        Text(node, "SensorId").Contains("/temperature/", StringComparison.OrdinalIgnoreCase);

    private static double? FirstTemperature(JsonElement[] nodes, params string[] names)
    {
        foreach (var name in names)
            foreach (var node in nodes)
            {
                if (!Text(node, "Text").Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                if (node.TryGetProperty("RawValue", out var raw) && raw.ValueKind == JsonValueKind.Number &&
                    raw.TryGetDouble(out var number) && number is >= -40 and <= 150) return number;
                var formatted = Text(node, "Value").Trim();
                if (formatted.EndsWith("°C", StringComparison.Ordinal) &&
                    double.TryParse(formatted[..^2].Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
                    number is >= -40 and <= 150) return number;
            }
        return null;
    }

    private static string Text(JsonElement node, string name) =>
        node.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    private static IEnumerable<JsonElement> Walk(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object) yield break;
        yield return node;
        if (!node.TryGetProperty("Children", out var children) || children.ValueKind != JsonValueKind.Array) yield break;
        foreach (var child in children.EnumerateArray())
            foreach (var descendant in Walk(child)) yield return descendant;
    }

    private static async Task<Dictionary<string, double?>> ReadNvidiaDriver(CancellationToken token)
    {
        var result = new Dictionary<string, double?>(StringComparer.OrdinalIgnoreCase);
        var executable = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
        if (!File.Exists(executable)) return result;
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(executable, "--query-gpu=name,temperature.gpu --format=csv,noheader,nounits")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }
        };
        try { if (!process.Start()) return result; }
        catch (Win32Exception) { return result; }
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            var output = await process.StandardOutput.ReadToEndAsync(timeout.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            if (process.ExitCode != 0) return result;
            foreach (var row in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var separator = row.LastIndexOf(',');
                if (separator < 1 || !double.TryParse(row[(separator + 1)..], CultureInfo.InvariantCulture, out var temperature) ||
                    temperature is < -40 or > 150 || !double.IsFinite(temperature)) continue;
                var name = ResourceTemperatures.Normalize(row[..separator]);
                if (!result.TryAdd(name, temperature)) result[name] = null;
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        finally
        {
            if (!process.HasExited)
                try { process.Kill(); }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
        }
        return result;
    }
}
