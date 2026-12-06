using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ArcPath = System.Windows.Shapes.Path;
using Shape = System.Windows.Shapes.Shape;

namespace DayBox;

internal partial class ProductPanel
{
    private static readonly (PcMetric Metric, string Label)[] ResourceChoices =
        [(PcMetric.Cpu, "CPU"), (PcMetric.Ram, "RAM"), (PcMetric.Gpu, "GPU"), (PcMetric.Vram, "VRAM"), (PcMetric.Disk, "드라이브")];
    private static readonly Lazy<string?> CpuModel = new(() =>
        (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string)?.Trim());
    private StackPanel? resourcePanel;
    private TextBlock? resourceUptime;
    private UniformGrid? resourceDrives;
    private UniformGrid? resourceGauges;
    private bool resourceRings;
    private bool resourceRingDetails, resourceModels, resourceCapacities, resourceDriveDetails;
    private PcMetric shownMetrics;
    private PcMetric sampledMetrics;
    private CancellationTokenSource? resourceSampling;
    private PcResourceSnapshot? lastSnapshot;
    private ResourceTemperatures temperatures = ResourceTemperatures.Empty;
    private DriveUsage[] drives = [];
    private DriveUsage[] displayedDrives = [];
    private bool detailedDrives;
    private sealed record DriveUsage(string Name, long Used, long Total);
    private readonly List<(TextBlock Group, TextBlock Name, TextBlock Value, TextBlock Detail, ProgressBar Bar)> resourceRows = [];

    private Border CreateResourceCard(PcMetric metrics)
    {
        shownMetrics = metrics;
        var content = new StackPanel();
        var title = DayBoxIcons.WidgetLabel("PC Status", DayBoxIcons.Metrics, HomeWidgetKind.PcResources);
        resourceUptime = Detail(FormatUptime(TimeSpan.FromMilliseconds(Environment.TickCount64)));
        resourceUptime.FontSize = 11;
        resourceUptime.Margin = new Thickness(6, 0, 0, 0);
        resourceUptime.VerticalAlignment = VerticalAlignment.Center;
        resourceUptime.ToolTip = "Windows 부팅 후 경과 시간";
        DockPanel.SetDock(resourceUptime, Dock.Right);
        content.Children.Add(new DockPanel { Children = { resourceUptime, title } });
        resourcePanel = new StackPanel();
        resourceGauges = new UniformGrid { Rows = 1, Visibility = Visibility.Collapsed };
        content.Children.Add(resourceGauges);
        Grid.SetIsSharedSizeScope(resourcePanel, true);
        resourceDrives = new UniformGrid { Margin = new Thickness(0, 6, 0, 0) };
        displayedDrives = [];
        resourceRows.Clear();
        content.Children.Add(resourcePanel);
        content.Children.Add(resourceDrives);
        if (lastSnapshot is { } snapshot && sampledMetrics == metrics) RenderResources(snapshot);
        else resourcePanel.Children.Add(Detail("측정 중…"));
        var card = new Border { Child = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            VerticalAlignment = VerticalAlignment.Top };
        card.SetResourceReference(StyleProperty, "PanelCard");
        card.Padding = new Thickness(10);
        card.SizeChanged += (_, args) =>
        {
            if (card.Parent is not null) FitResources(args.NewSize.Width, args.NewSize.Height);
        };
        return card;
    }

    private void FitResources(double width, double height)
    {
        var rings = width >= 460 && (height <= 170 || height <= 209 && width >= 3 * height);
        var details = rings && height >= 171;
        var models = !rings && height >= 192;
        var capacities = !rings && width >= 280 && height >= 166;
        var storageHeight = lastSnapshot is { Gpus.Length: > 1 } ? 312 : 252;
        var driveDetails = width >= 460 ? height >= 171 : width >= 250 && height >= storageHeight;
        var driveColumns = Math.Max(1, Math.Min(Math.Max(1, drives.Length),
            (int)Math.Floor((width - 20) / (driveDetails ? 205 : 68))));
        if (resourceDrives is { } driveGrid) driveGrid.Columns = driveColumns;
        if (rings == resourceRings && details == resourceRingDetails && models == resourceModels &&
            capacities == resourceCapacities && driveDetails == resourceDriveDetails) return;
        resourceRings = rings;
        resourceRingDetails = details;
        resourceModels = models;
        resourceCapacities = capacities;
        resourceDriveDetails = driveDetails;
        if (lastSnapshot is not { } snapshot) return;
        resourcePanel?.Children.Clear();
        resourceRows.Clear();
        RenderResources(snapshot);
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
                    QueueWidgetReflow();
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

    private static string FormatUptime(TimeSpan uptime) => uptime.Days > 0 ? $"Uptime {uptime.Days}d {uptime.Hours}h" :
        uptime.Hours > 0 ? $"Uptime {uptime.Hours}h {uptime.Minutes}m" : $"Uptime {uptime.Minutes}m";

    private void RenderResources(PcResourceSnapshot snapshot)
    {
        if (resourcePanel is null) return;
        if (resourceUptime is { } uptime)
            uptime.Text = FormatUptime(TimeSpan.FromMilliseconds(Environment.TickCount64));
        if (resourceRows.Count == 0) resourcePanel.Children.Clear();
        resourceGauges!.Children.Clear();
        resourceGauges.Visibility = resourceRings ? Visibility.Visible : Visibility.Collapsed;
        var index = 0;
        if (shownMetrics.HasFlag(PcMetric.Cpu))
        {
            var temperature = temperatures.Cpu is { } cpuHeat ? $" · {cpuHeat:0}°C" : "";
            var cpuName = CpuModel.Value;
            Add("CPU", snapshot.Cpu, "", "#55C7F0", cpuName is { Length: > 0 } ? PcResourceSnapshot.CpuDisplayName(cpuName) + temperature : null,
                hint: temperatures.Cpu is null ? "CPU 온도 센서에 연결되지 않았습니다." : null, fullGroup: cpuName);
        }
        if (shownMetrics.HasFlag(PcMetric.Ram))
            AddCapacity("RAM", snapshot.RamUsed, snapshot.RamTotal, "#E985B7");
        for (var gpuIndex = 0; gpuIndex < snapshot.Gpus.Length; gpuIndex++)
        {
            var gpu = snapshot.Gpus[gpuIndex];
            var gpuTemperature = temperatures.ForGpu(gpu.Name);
            var header = PcResourceSnapshot.GpuDisplayName(gpu.Name) + (gpuTemperature is { } heat ? $" · {heat:0}°C" : "");
            var suffix = snapshot.Gpus.Length > 1 ? $" {gpuIndex + 1}" : "";
            if (shownMetrics.HasFlag(PcMetric.Gpu))
            {
                Add("GPU" + suffix, gpu.Utilization, "", "#46CDA4", header,
                    hint: gpuTemperature is null ? "GPU 온도 센서에 연결되지 않았습니다." : null, fullGroup: gpu.Name);
                header = null;
            }
            if (shownMetrics.HasFlag(PcMetric.Vram))
                AddCapacity("VRAM" + suffix, gpu.DedicatedUsed, gpu.DedicatedTotal, "#F6BE4E", header, header is null ? null : gpu.Name);
        }
        if (snapshot.Gpus.Length == 0 && (shownMetrics & (PcMetric.Gpu | PcMetric.Vram)) != 0)
            Add("GPU", null, "외장 그래픽 없음", "#46CDA4");
        var showDriveDetails = resourceDriveDetails;
        if (resourceDrives is { } chips && (detailedDrives != showDriveDetails || !displayedDrives.SequenceEqual(drives)))
        {
            chips.Children.Clear();
            displayedDrives = drives;
            detailedDrives = showDriveDetails;
            foreach (var drive in drives)
            {
                var percent = 100d * drive.Used / drive.Total;
                const double gb = 1_000_000_000;
                var caption = $"{drive.Used / gb:0.#} / {drive.Total / gb:0.#} GB · 여유 {(drive.Total - drive.Used) / gb:0.#} GB";
                var row = new DockPanel();
                var rate = new TextBlock { Text = $"{percent:0}%", FontSize = 11, FontWeight = FontWeights.Bold };
                DockPanel.SetDock(rate, Dock.Right);
                row.Children.Add(rate);
                row.Children.Add(new TextBlock { Text = showDriveDetails ? $"{drive.Name}  {caption}" : drive.Name,
                    Margin = new Thickness(0, 0, 4, 0), FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
                var chip = new Border { Child = row, Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(6),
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

        void AddCapacity(string label, double? used, ulong? total, string tone, string? group = null, string? fullGroup = null)
        {
            var percent = total is > 0 ? used / total * 100 : null;
            var detail = percent is { } ? Capacity(used, total) : "";
            Add(label, percent, detail, tone, group, fullGroup: fullGroup);
        }

        static string Capacity(double? used, ulong? total)
        {
            const double gib = 1024d * 1024 * 1024;
            var unit = total is >= (1UL << 40) ? "TiB" : "GiB";
            var divisor = unit == "TiB" ? gib * 1024 : gib;
            return $"{used / divisor:0.0} / {total / divisor:0.0} {unit}";
        }

        void Add(string label, double? percent, string detail, string tone, string? group = null, string? hint = null, string? fullGroup = null)
        {
            if (resourceRings)
            {
                if (percent is { } number) resourceGauges.Children.Add(ResourceGauge(label, number, tone));
                else resourceGauges.Children.Add(Detail($"{label} —"));
                if (resourceRingDetails && group is not null)
                {
                    var heading = Detail(group);
                    heading.ToolTip = fullGroup;
                    resourcePanel.Children.Add(heading);
                }
                return;
            }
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
            meter.Group.ToolTip = fullGroup;
            meter.Group.Visibility = group is null || !resourceModels ? Visibility.Collapsed : Visibility.Visible;
            meter.Name.Text = label;
            meter.Name.ToolTip = hint;
            meter.Value.Text = percent is { } value ? $"{value:0}%" : "—";
            meter.Detail.Text = detail;
            meter.Detail.Visibility = !resourceCapacities || detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            meter.Bar.Value = Math.Clamp(percent ?? 0, 0, 100);
            meter.Bar.Foreground = BrushFrom(tone);
            AutomationProperties.SetName(meter.Bar, $"{label} 사용량");
            AutomationProperties.SetName(meter.Value, $"{label} {meter.Value.Text} {detail}".Trim());
        }
    }

    private static Grid ResourceGauge(string label, double used, string accent)
    {
        const int size = 53;
        var gauge = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(gauge, $"{label} {label} 사용량 {used:0}%");
        const double sweep = 359.99;
        gauge.Children.Add(Arc(sweep, "OutlineBrush"));
        if (used > 0) gauge.Children.Add(Arc(Math.Clamp(used, 0, 100) / 100 * sweep, accent));
        var labels = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text = $"{used:0}%", FontSize = 16, FontWeight = FontWeights.Bold,
            TextAlignment = TextAlignment.Center });
        var caption = new TextBlock { Text = label, FontSize = 9, TextAlignment = TextAlignment.Center };
        caption.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        labels.Children.Add(caption);
        gauge.Children.Add(labels);
        return gauge;

        ArcPath Arc(double sweep, string brush)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                const double start = -90;
                context.BeginFigure(PointAt(start), isFilled: false, isClosed: false);
                var radius = size / 2d - 4;
                context.ArcTo(PointAt(start + sweep), new Size(radius, radius), 0, sweep > 180,
                    SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }
            geometry.Freeze();
            var arc = new ArcPath { Data = geometry, StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
            if (brush.StartsWith('#')) arc.Stroke = BrushFrom(brush);
            else arc.SetResourceReference(Shape.StrokeProperty, brush);
            return arc;
        }

        Point PointAt(double degrees)
        {
            var angle = degrees * Math.PI / 180;
            var center = size / 2d;
            return new Point(center + (center - 4) * Math.Cos(angle), center + (center - 4) * Math.Sin(angle));
        }
    }

    private void EditResourceMetrics(int position)
    {
        var widgets = EditedWidgets;
        var current = widgets[position];
        var metrics = current.ResourceMetrics ?? PcMetric.All;
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("PC Status 표시 지표", form, 350, null);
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
