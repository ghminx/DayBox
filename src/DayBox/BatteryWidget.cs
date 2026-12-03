using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DayBox;

internal sealed class BatteryWidget : Border
{
    private readonly StackPanel rows = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly Button refresh;
    private readonly PeripheralBatteryList readings = new();
    private CancellationTokenSource? currentRead;
    private PeripheralBattery[]? shown;
    private bool active;

    internal BatteryWidget()
    {
        SetResourceReference(StyleProperty, "PanelCard");
        var content = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        refresh = new Button { Content = DayBoxIcons.Draw(DayBoxIcons.Refresh, 12), Width = 27, MinHeight = 27, Padding = new Thickness(4) };
        AutomationProperties.SetName(refresh, "배터리 새로고침");
        refresh.ToolTip = "배터리 새로고침";
        refresh.Click += async (_, _) => await RefreshAsync();
        DockPanel.SetDock(refresh, Dock.Right);
        header.Children.Add(refresh);
        header.Children.Add(DayBoxIcons.WidgetLabel("무선 기기 배터리", DayBoxIcons.Battery, HomeWidgetKind.Batteries));
        DockPanel.SetDock(header, Dock.Top);
        content.Children.Add(header);

        var list = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        AutomationProperties.SetName(list, "기기 배터리 목록");
        content.Children.Add(list);
        Child = content;
        ShowMessage("연결된 기기 확인 중…");
        timer.Tick += async (_, _) => await RefreshAsync();
    }

    internal void SetActive(bool value)
    {
        if (active == value) return;
        active = value;
        if (value)
        {
            timer.Start();
            _ = RefreshAsync();
        }
        else
        {
            timer.Stop();
            currentRead?.Cancel();
        }
    }

    private async Task RefreshAsync()
    {
        if (!active || currentRead is not null) return;
        using var read = new CancellationTokenSource();
        currentRead = read;
        refresh.IsEnabled = false;
        try
        {
            var probes = await Task.Run(() => WindowsPeripheralBattery.ReadAsync(read.Token), read.Token);
            if (read.IsCancellationRequested || !active) return;
            var devices = readings.Update(probes);
            if (shown is not null && shown.SequenceEqual(devices)) return;
            shown = devices;
            rows.Children.Clear();
            if (devices.Length == 0) ShowMessage("배터리를 읽을 수 있는 기기가 없습니다.");
            else foreach (var device in devices) rows.Children.Add(DeviceRow(device));
        }
        catch (OperationCanceledException) when (read.IsCancellationRequested) { }
        finally
        {
            currentRead = null;
            refresh.IsEnabled = true;
            if (active && read.IsCancellationRequested) _ = RefreshAsync();
        }
    }

    private void ShowMessage(string message)
    {
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap };
        text.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        rows.Children.Add(text);
    }

    private static Border DeviceRow(PeripheralBattery device)
    {
        var content = new StackPanel();
        var row = new Border { Child = content, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 0, 5),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
        row.SetResourceReference(BackgroundProperty, "RaisedBrush");
        row.SetResourceReference(BorderBrushProperty, "OutlineBrush");
        var head = new DockPanel { ToolTip = device.Name };
        var percent = new TextBlock { Text = $"{device.Percent}%", FontWeight = FontWeights.Bold, FontSize = 12, Margin = new Thickness(6, 0, 0, 0) };
        DockPanel.SetDock(percent, Dock.Right);
        head.Children.Add(percent);
        var icon = DayBoxIcons.Draw(device.Kind switch
        {
            PeripheralKind.Keyboard => DayBoxIcons.Keyboard,
            PeripheralKind.Mouse => DayBoxIcons.Mouse,
            PeripheralKind.Headphones => DayBoxIcons.Headphones,
            _ => DayBoxIcons.Battery
        }, 14, "SuccessBrush");
        icon.Margin = new Thickness(0, 0, 6, 0);
        head.Children.Add(icon);
        head.Children.Add(new TextBlock { Text = device.Name, FontSize = 12, FontWeight = FontWeights.Bold,
            TextTrimming = TextTrimming.CharacterEllipsis });
        content.Children.Add(head);
        var progress = new ProgressBar { Minimum = 0, Maximum = 100, Value = device.Percent, Height = 5, Margin = new Thickness(0, 6, 0, 3) };
        progress.SetResourceReference(Control.ForegroundProperty, device.Percent switch
        {
            <= 20 => "ErrorBrush",
            < 60 => "WidgetAmberBrush",
            _ => "SuccessBrush"
        });
        AutomationProperties.SetName(progress, $"{device.Name} 배터리");
        content.Children.Add(progress);
        var connection = device.Connection switch
        {
            PeripheralConnection.UsbCable => "USB 유선",
            PeripheralConnection.UsbDongle => "USB 동글",
            _ => "블루투스"
        };
        var detail = new TextBlock
        {
            Text = device.Stale ? $"{connection} · 마지막 확인" : device.Charging ? $"{connection} · 충전 중" : connection,
            FontSize = 10
        };
        detail.SetResourceReference(TextBlock.ForegroundProperty, device.Charging ? "SuccessBrush" : "MutedBrush");
        content.Children.Add(detail);
        return row;
    }
}
