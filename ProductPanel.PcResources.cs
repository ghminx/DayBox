using System;
using System.Collections.Generic;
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
        [(PcMetric.Cpu, "CPU"), (PcMetric.Ram, "RAM"), (PcMetric.Gpu, "GPU"), (PcMetric.Vram, "전용 VRAM")];
    private StackPanel? resourcePanel;
    private PcMetric shownMetrics;
    private WidgetSize resourceSize;
    private PcMetric sampledMetrics;
    private CancellationTokenSource? resourceSampling;
    private PcResourceSnapshot? lastSnapshot;
    private readonly List<(TextBlock Name, TextBlock Value, ProgressBar Bar)> resourceRows = [];

    private Border CreateResourceCard(PcMetric metrics, WidgetSize? size)
    {
        shownMetrics = metrics;
        resourceSize = size ?? WidgetSize.Medium;
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = "PC 자원", FontSize = 16, FontWeight = FontWeights.Bold });
        resourcePanel = new StackPanel();
        resourceRows.Clear();
        content.Children.Add(resourcePanel);
        if (lastSnapshot is { } snapshot && sampledMetrics == metrics) RenderResources(snapshot);
        else resourcePanel.Children.Add(Detail("측정 중…"));
        var card = new Border { Child = content, VerticalAlignment = VerticalAlignment.Top };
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
    }

    private async Task PollResourcesAsync(PcMetric metrics, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            using var sampler = new WindowsResourceSampler(metrics);
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                var snapshot = sampler.Read();
                await Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested) return;
                    lastSnapshot = snapshot;
                    RenderResources(snapshot);
                }, DispatcherPriority.Background, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || Dispatcher.HasShutdownStarted) { }
    }

    private void RenderResources(PcResourceSnapshot snapshot)
    {
        if (resourcePanel is null) return;
        if (resourceRows.Count == 0) resourcePanel.Children.Clear();
        var index = 0;
        if (shownMetrics.HasFlag(PcMetric.Cpu)) Add("CPU", snapshot.Cpu, resourceSize == WidgetSize.Large && snapshot.Cpu is not null
            ? $"{FormatPercent(snapshot.Cpu)} · {Environment.ProcessorCount} 논리 프로세서" : FormatPercent(snapshot.Cpu));
        if (shownMetrics.HasFlag(PcMetric.Ram)) AddMemory("RAM", snapshot.RamUsed, snapshot.RamTotal);
        foreach (var gpu in snapshot.Gpus)
        {
            if (shownMetrics.HasFlag(PcMetric.Gpu)) Add($"GPU · {gpu.Name}", gpu.Utilization, FormatPercent(gpu.Utilization));
            if (shownMetrics.HasFlag(PcMetric.Vram)) AddMemory($"전용 VRAM · {gpu.Name}", gpu.DedicatedUsed, gpu.DedicatedTotal);
        }
        if (snapshot.Gpus.Length == 0 && (shownMetrics & (PcMetric.Gpu | PcMetric.Vram)) != 0)
            Add("외장 GPU", null, "표시할 장치 없음");
        while (resourceRows.Count > index)
        {
            resourceRows.RemoveAt(index);
            resourcePanel.Children.RemoveAt(index);
        }

        void AddMemory(string label, double? used, ulong? total)
        {
            const double gibibyte = 1024 * 1024 * 1024;
            var percent = total is > 0 ? used / total * 100 : null;
            var value = percent is null ? "지원 안 됨" : resourceSize switch
            {
                WidgetSize.Small => FormatPercent(percent),
                WidgetSize.Large when total is { } capacity && used is { } occupied =>
                    $"{FormatPercent(percent)} · {occupied / gibibyte:0.0} / {capacity / gibibyte:0.0} GiB · 여유 {Math.Max(0, capacity - occupied) / gibibyte:0.0} GiB",
                _ => $"{FormatPercent(percent)} · {used / gibibyte:0.0} / {total / gibibyte:0.0} GiB"
            };
            Add(label, percent, value);
        }

        void Add(string label, double? percent, string value)
        {
            if (index == resourceRows.Count)
            {
                var row = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                var line = new DockPanel();
                var reading = new TextBlock { Margin = new Thickness(8, 0, 0, 0) };
                DockPanel.SetDock(reading, Dock.Right);
                line.Children.Add(reading);
                var name = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
                line.Children.Add(name);
                row.Children.Add(line);
                var bar = new ProgressBar { MinHeight = 4, Height = 4, Margin = new Thickness(0, 4, 0, 0), Maximum = 100 };
                bar.SetResourceReference(ForegroundProperty, "AccentBrush");
                bar.SetResourceReference(BackgroundProperty, "OutlineBrush");
                row.Children.Add(bar);
                resourceRows.Add((name, reading, bar));
                resourcePanel.Children.Add(row);
            }
            var meter = resourceRows[index++];
            if (meter.Name.Text != label)
            {
                meter.Name.Text = label;
                meter.Name.ToolTip = label;
            }
            meter.Value.Text = value;
            AutomationProperties.SetName(meter.Value, $"{label} {value}");
            meter.Bar.Value = Math.Clamp(percent ?? 0, 0, 100);
            meter.Bar.Visibility = percent.HasValue && resourceSize != WidgetSize.Small ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static string FormatPercent(double? percent) => percent is { } value ? $"{value:0}%" : "지원 안 됨";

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
            if (SaveHomeWidgets(next, next[position])) window.DialogResult = true;
            else error.Text = HomeWidgetNotice.Text;
        });
        window.ShowDialog();
    }
}
