using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private static readonly (PcMetric Metric, string Label)[] ResourceChoices =
        [(PcMetric.Cpu, "CPU"), (PcMetric.Gpu, "GPU"), (PcMetric.Vram, "VRAM"), (PcMetric.Ram, "RAM"), (PcMetric.Disk, "드라이브")];
    private StackPanel? resourcePanel;
    private WrapPanel? resourceDrives;
    private PcMetric shownMetrics;
    private WidgetSize resourceSize;
    private PcMetric sampledMetrics;
    private CancellationTokenSource? resourceSampling;
    private PcResourceSnapshot? lastSnapshot;
    private ResourceTemperatures temperatures = ResourceTemperatures.Empty;
    private DriveUsage[] drives = [];
    private DriveUsage[] displayedDrives = [];
    private sealed record DriveUsage(string Name, long Used, long Total);
    private readonly List<(TextBlock Group, TextBlock Name, TextBlock Value, TextBlock Detail, ProgressBar Bar)> resourceRows = [];

    private Border CreateResourceCard(PcMetric metrics, WidgetSize? size)
    {
        shownMetrics = metrics;
        resourceSize = size ?? WidgetSize.Medium;
        var content = new StackPanel();
        var title = DayBoxIcons.WidgetLabel("PC 자원", DayBoxIcons.Metrics, HomeWidgetKind.PcResources);
        content.Children.Add(title);
        resourcePanel = new StackPanel();
        Grid.SetIsSharedSizeScope(resourcePanel, true);
        resourceDrives = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        displayedDrives = [];
        resourceRows.Clear();
        content.Children.Add(resourcePanel);
        content.Children.Add(resourceDrives);
        if (lastSnapshot is { } snapshot && sampledMetrics == metrics) RenderResources(snapshot);
        else resourcePanel.Children.Add(Detail("측정 중…"));
        var card = new Border { Child = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            VerticalAlignment = VerticalAlignment.Top };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return card;
    }

    private void UpdateResourceSampling()
    {
        if (!IsLoaded || !panelVisible || HomePage.Visibility != Visibility.Visible || resourcePanel is null)
        {
            StopResourceSampling();
            return;
        }
        if (resourceSampling is not null && sampledMetrics == shownMetrics) return;
        StopResourceSampling();
        resourcePanel.Children.Clear();
        resourceDrives?.Children.Clear();
        displayedDrives = [];
        resourceRows.Clear();
        resourcePanel.Children.Add(Detail("측정 중…"));
        resourceSampling = new CancellationTokenSource();
        sampledMetrics = shownMetrics;
        var token = resourceSampling.Token;
        var metrics = sampledMetrics;
        _ = Task.Run(() => PollResourcesAsync(metrics, token));
    }

    private void StopResourceSampling()
    {
        resourceSampling?.Cancel();
        resourceSampling?.Dispose();
        resourceSampling = null;
        lastSnapshot = null;
        temperatures = ResourceTemperatures.Empty;
        drives = [];
    }

    private async Task PollResourcesAsync(PcMetric metrics, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            using var sampler = new WindowsResourceSampler(metrics);
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            var reading = ResourceTemperatures.Empty;
            DriveUsage[] driveReading = [];
            var due = Environment.TickCount64;
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                var snapshot = sampler.Read();
                if (Environment.TickCount64 >= due)
                {
                    if (metrics.HasFlag(PcMetric.Disk)) driveReading = ReadFixedDrives();
                    var cpuHeat = metrics.HasFlag(PcMetric.Cpu);
                    var gpuHeat = metrics.HasFlag(PcMetric.Gpu) && snapshot.Gpus.Length != 0;
                    if (cpuHeat || gpuHeat)
                        reading = await WindowsThermalReader.ReadAsync(cpuHeat, gpuHeat, token).ConfigureAwait(false);
                    due = Environment.TickCount64 + 10000;
                }
                await Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested) return;
                    lastSnapshot = snapshot;
                    drives = driveReading;
                    temperatures = reading;
                    RenderResources(snapshot);
                }, DispatcherPriority.Background, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || Dispatcher.HasShutdownStarted) { }
    }

    private static DriveUsage[] ReadFixedDrives()
    {
        var result = new List<DriveUsage>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                var total = drive.TotalSize;
                if (total > 0) result.Add(new DriveUsage(drive.Name[..2], Math.Clamp(total - drive.TotalFreeSpace, 0, total), total));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return result.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private void RenderResources(PcResourceSnapshot snapshot)
    {
        if (resourcePanel is null) return;
        if (resourceRows.Count == 0) resourcePanel.Children.Clear();
        var index = 0;
        if (shownMetrics.HasFlag(PcMetric.Cpu))
        {
            var temperature = temperatures.Cpu is { } cpuHeat ? $" · {cpuHeat:0}°C" : "";
            Add("CPU", snapshot.Cpu, $"{Environment.ProcessorCount} threads{temperature}", "#55C7F0",
                hint: temperatures.Cpu is null ? "CPU 온도 센서에 연결되지 않았습니다." : null);
        }
        foreach (var gpu in snapshot.Gpus)
        {
            var header = gpu.Name;
            if (shownMetrics.HasFlag(PcMetric.Gpu))
            {
                var temperature = temperatures.ForGpu(gpu.Name);
                Add("GPU", gpu.Utilization, temperature is { } gpuHeat ? $"{gpuHeat:0}°C" : "", "#46CDA4", header,
                    hint: temperature is null ? "GPU 온도 센서에 연결되지 않았습니다." : null);
                header = null;
            }
            if (shownMetrics.HasFlag(PcMetric.Vram))
                AddCapacity("VRAM", gpu.DedicatedUsed, gpu.DedicatedTotal, "#F6BE4E", header);
        }
        if (snapshot.Gpus.Length == 0 && (shownMetrics & (PcMetric.Gpu | PcMetric.Vram)) != 0)
            Add("GPU", null, "외장 그래픽 없음", "#46CDA4");
        if (shownMetrics.HasFlag(PcMetric.Ram))
            AddCapacity("RAM", snapshot.RamUsed, snapshot.RamTotal, "#E985B7");
        if (resourceDrives is { } chips && !displayedDrives.SequenceEqual(drives))
        {
            chips.Children.Clear();
            displayedDrives = drives;
            foreach (var drive in drives)
            {
                var percent = 100d * drive.Used / drive.Total;
                var caption = Capacity(drive.Used, (ulong)drive.Total);
                var label = new TextBlock { Text = $"{drive.Name}   {percent:0}%", FontSize = 11, FontWeight = FontWeights.SemiBold };
                var chip = new Border { Child = label, Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(6),
                    Margin = new Thickness(0, 0, 5, 3), ToolTip = caption };
                chip.SetResourceReference(Border.BackgroundProperty, "PanelBrush");
                AutomationProperties.SetName(chip, $"{drive.Name} 사용량 {percent:0}% · {caption}");
                chips.Children.Add(chip);
            }
        }
        while (resourceRows.Count > index)
        {
            resourceRows.RemoveAt(index);
            resourcePanel.Children.RemoveAt(index);
        }

        void AddCapacity(string label, double? used, ulong? total, string tone, string? group = null)
        {
            var percent = total is > 0 ? used / total * 100 : null;
            var detail = percent is { } ? Capacity(used, total) : "";
            Add(label, percent, detail, tone, group);
        }

        static string Capacity(double? used, ulong? total)
        {
            const double gib = 1024d * 1024 * 1024;
            var unit = total is >= (1UL << 40) ? "TiB" : "GiB";
            var divisor = unit == "TiB" ? gib * 1024 : gib;
            return $"{used / divisor:0.0} / {total / divisor:0.0} {unit}";
        }

        void Add(string label, double? percent, string detail, string tone, string? group = null, string? hint = null)
        {
            if (index == resourceRows.Count)
            {
                var row = new StackPanel { Margin = new Thickness(0, 3, 0, 0) };
                var heading = new TextBlock { FontSize = 10, Margin = new Thickness(0, 3, 0, 3), TextTrimming = TextTrimming.CharacterEllipsis };
                heading.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                row.Children.Add(heading);

                var line = new Grid();
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
                line.ColumnDefinitions.Add(new ColumnDefinition());
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(37) });
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "ResourceDetail" });
                var name = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
                line.Children.Add(name);
                var bar = new ProgressBar { MinHeight = 6, Height = 6, Maximum = 100, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(bar, 1);
                line.Children.Add(bar);
                var reading = new TextBlock { FontSize = 12, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(reading, 2);
                line.Children.Add(reading);
                var caption = new TextBlock { FontSize = 10, TextAlignment = TextAlignment.Right, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                caption.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                Grid.SetColumn(caption, 3);
                line.Children.Add(caption);
                row.Children.Add(line);
                resourceRows.Add((heading, name, reading, caption, bar));
                resourcePanel.Children.Add(row);
            }
            var meter = resourceRows[index++];
            meter.Group.Text = group ?? "";
            meter.Group.ToolTip = group;
            meter.Group.Visibility = group is null ? Visibility.Collapsed : Visibility.Visible;
            meter.Name.Text = label;
            meter.Name.ToolTip = hint;
            meter.Value.Text = percent is { } value ? $"{value:0}%" : "—";
            meter.Detail.Text = detail;
            meter.Detail.Visibility = resourceSize == WidgetSize.Small || detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            meter.Bar.Value = Math.Clamp(percent ?? 0, 0, 100);
            meter.Bar.Foreground = BrushFrom(tone);
            AutomationProperties.SetName(meter.Bar, $"{label} 사용량");
            AutomationProperties.SetName(meter.Value, $"{label} {meter.Value.Text} {detail}".Trim());
        }
    }

    private void EditResourceMetrics(int position)
    {
        var widgets = EditedWidgets;
        var current = widgets[position];
        var metrics = current.ResourceMetrics ?? PcMetric.All;
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("PC 자원 표시 지표", form, 350, null);
        var choices = ResourceChoices.Select(item => (item.Metric,
            Toggle: new CheckBox { Content = item.Label, IsChecked = metrics.HasFlag(item.Metric), Margin = new Thickness(0, 4, 0, 4) })).ToArray();
        foreach (var choice in choices) form.Children.Add(choice.Toggle);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            var selected = (PcMetric)0;
            foreach (var choice in choices)
                if (choice.Toggle.IsChecked == true) selected |= choice.Metric;
            if (selected == 0)
            {
                error.Text = "표시할 지표를 하나 이상 선택하세요.";
                return;
            }
            var next = (HomeWidget[])widgets.Clone();
            next[position] = current with { ResourceMetrics = selected };
            StageHomeWidgets(next);
            window.DialogResult = true;
        });
        window.ShowDialog();
    }
}
