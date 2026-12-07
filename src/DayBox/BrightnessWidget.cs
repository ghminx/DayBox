using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace DayBox;

internal sealed class BrightnessWidget : Border
{
    private readonly BrightnessController controller;
    private readonly StackPanel rows = new();
    private readonly TextBlock status = CalendarDialogs.ErrorText();
    private readonly DispatcherTimer applyDelay = new() { Interval = TimeSpan.FromMilliseconds(170) };
    private readonly DispatcherTimer retry = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly Dictionary<string, int> pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(string Id, Slider Slider, TextBlock Percent)> controls = [];
    private readonly TextBlock empty = new() { Text = "밝기를 조절할 수 있는 화면이 없습니다.", TextWrapping = TextWrapping.Wrap };
    private bool updating;
    private bool hadSupportedMonitor;
    private double lastAvailableHeight;

    internal bool Active { get; private set; }
    internal event Action? ContentChanged;

    internal BrightnessWidget(BrightnessController controller, Action openShortcuts)
    {
        this.controller = controller;
        SetResourceReference(StyleProperty, "PanelCard");
        var card = new DockPanel();
        Child = card;
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(header, Dock.Top);
        var settings = CalendarDialogs.DialogButton("단축키 설정", openShortcuts);
        settings.MinHeight = 27;
        settings.Padding = new Thickness(5, 3, 5, 3);
        DockPanel.SetDock(settings, Dock.Right);
        header.Children.Add(settings);
        var refresh = new Button { Content = DayBoxIcons.Draw(DayBoxIcons.Refresh, 12), MinHeight = 27, Padding = new Thickness(4) };
        AutomationProperties.SetName(refresh, "현재 밝기 새로고침");
        refresh.ToolTip = "현재 밝기 새로고침";
        refresh.Click += async (_, _) => await controller.RefreshAsync();
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);
        header.Children.Add(DayBoxIcons.WidgetLabel("화면 밝기", DayBoxIcons.WeatherSun, HomeWidgetKind.Brightness));
        card.Children.Add(header);
        status.FontSize = 11;
        status.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(status, Dock.Bottom);
        card.Children.Add(status);
        var monitorList = new ScrollViewer
        {
            Content = rows,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        AutomationProperties.SetName(monitorList, "모니터 밝기 목록");
        empty.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        card.Children.Add(monitorList);
        rows.Children.Add(new TextBlock { Text = "연결된 화면 확인 중…" });
        controller.Changed += Render;
        retry.Tick += async (_, _) =>
        {
            retry.Stop();
            if (Active) await controller.RefreshAsync();
        };
        applyDelay.Tick += async (_, _) =>
        {
            applyDelay.Stop();
            if (!Active) return;
            var changes = pending.ToArray();
            pending.Clear();
            foreach (var (id, percent) in changes)
                if (Active) await controller.AdjustAsync(id, percent);
        };
    }

    internal void SetActive(bool active)
    {
        if (Active == active) return;
        Active = active;
        if (active) _ = controller.RefreshAsync();
        else
        {
            applyDelay.Stop();
            retry.Stop();
            pending.Clear();
        }
    }

    internal double PreserveHeight(double measuredHeight)
    {
        if (controls.Count > 0) lastAvailableHeight = measuredHeight;
        return controls.Count == 0 ? Math.Max(measuredHeight, lastAvailableHeight) : measuredHeight;
    }

    private void Render()
    {
        if (!Active) return;
        updating = true;
        try
        {
            var monitors = controller.Monitors.Where(monitor => monitor.Percent.HasValue).ToArray();
            var listChanged = controls.Count != monitors.Length ||
                controls.Where((control, index) => control.Id != monitors[index].Id).Any();
            var oldStatus = status.Text;
            if (monitors.Length == 0)
            {
                rows.Children.Clear();
                controls.Clear();
                if (controller.Notice.Length == 0) rows.Children.Add(empty);
                if (hadSupportedMonitor) retry.Start();
            }
            else
            {
                hadSupportedMonitor = true;
                retry.Stop();
                if (listChanged)
                {
                    rows.Children.Clear();
                    controls.Clear();
                    foreach (var monitor in monitors) AddMonitor(monitor);
                }
            }
            for (int index = 0; index < controls.Count; index++)
            {
                var (id, slider, label) = controls[index];
                if (slider.IsMouseCaptureWithin || pending.ContainsKey(id)) continue;
                slider.Value = monitors[index].Percent!.Value;
                label.Text = $"{slider.Value:0}%";
            }
            status.Text = string.Join("\n", new[] { controller.Notice, controller.ShortcutNotice }.Where(message => message.Length != 0));
            status.Visibility = status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (listChanged || status.Text != oldStatus) ContentChanged?.Invoke();
        }
        finally { updating = false; }
    }

    private void AddMonitor(BrightnessMonitor monitor)
    {
        var box = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            Padding = new Thickness(7, 4, 7, 4), Margin = new Thickness(0, 0, 0, 5) };
        box.SetResourceReference(BackgroundProperty, "RaisedBrush");
        box.SetResourceReference(BorderBrushProperty, "OutlineBrush");
        var content = new StackPanel();
        box.Child = content;
        var label = new TextBlock { Text = $"{monitor.Percent}%", FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var heading = new DockPanel();
        DockPanel.SetDock(label, Dock.Right);
        heading.Children.Add(label);
        heading.Children.Add(DayBoxIcons.WidgetLabel(monitor.Name, DayBoxIcons.Monitor, HomeWidgetKind.Brightness));
        content.Children.Add(heading);
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = monitor.Percent!.Value, TickFrequency = 1, IsSnapToTickEnabled = true,
            SmallChange = 1, LargeChange = 5, Height = 22 };
        AutomationProperties.SetName(slider, $"{monitor.Name} 밝기");
        slider.ValueChanged += (_, e) =>
        {
            label.Text = $"{e.NewValue:0}%";
            if (updating || !Active) return;
            pending[monitor.Id] = (int)e.NewValue;
            applyDelay.Stop();
            if (!slider.IsMouseCaptureWithin) applyDelay.Start();
        };
        slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((_, _) =>
        {
            if (pending.ContainsKey(monitor.Id) && Active) applyDelay.Start();
        }));
        slider.LostMouseCapture += (_, _) => { if (pending.ContainsKey(monitor.Id) && Active) applyDelay.Start(); };
        content.Children.Add(slider);
        controls.Add((monitor.Id, slider, label));
        rows.Children.Add(box);
    }
}
