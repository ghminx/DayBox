using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Windows.Networking.Connectivity;

namespace DayBox;

internal partial class ProductPanel
{
    private NetworkWidget? networkWidget;
    private void UpdateNetworkWidget() => networkWidget?.SetActive(ShouldActivateHomeWidget(networkWidget));
}

internal sealed class NetworkWidget : Border
{
    private sealed record Sample(string Id, string Name, string Kind, long Received, long Sent, long Time, IPAddress? Gateway);

    private static Sample? Read()
    {
        var profile = NetworkInformation.GetInternetConnectionProfile();
        if (profile?.GetNetworkConnectivityLevel() != NetworkConnectivityLevel.InternetAccess ||
            profile.NetworkAdapter is not { } adapter) return null;
        var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n =>
            Guid.TryParse(n.Id, out var id) && id == adapter.NetworkAdapterId);
        if (nic is null || nic.OperationalStatus != OperationalStatus.Up) return null;
        var gateway = nic.GetIPProperties().GatewayAddresses.Select(g => g.Address)
            .OrderByDescending(ip => ip.AddressFamily == AddressFamily.InterNetwork).FirstOrDefault();
        var stats = nic.GetIPStatistics();
        return new(nic.Id, nic.Name, profile.IsWlanConnectionProfile ? "Wi-Fi" :
            nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "이더넷" : "네트워크", stats.BytesReceived, stats.BytesSent,
            Stopwatch.GetTimestamp(), gateway);
    }

    private readonly TextBlock status = Label(11), down = Label(20), up = Label(20), delay = Label(11), message = Label(11);
    private readonly TextBlock downUnit = Label(10), upUnit = Label(10);
    private readonly Canvas graph = new() { ClipToBounds = true, MinHeight = 22 };
    private readonly Polyline incoming = new() { StrokeThickness = 1.6 }, outgoing = new() { StrokeThickness = 1.6 };
    private readonly Queue<(long Time, double Down, double Up)> history = new();
    private CancellationTokenSource? lifetime;
    private Sample? previous;
    private long lastPing;

    private static TextBlock Label(double size)
    {
        var label = new TextBlock { FontSize = size, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis };
        label.SetResourceReference(TextBlock.ForegroundProperty, size < 15 ? "MutedBrush" : "TextBrush");
        return label;
    }

    internal NetworkWidget()
    {
        SetResourceReference(StyleProperty, "PanelCard");
        Padding = new Thickness(10);
        var content = new DockPanel();
        Child = content;
        var header = new DockPanel();
        DockPanel.SetDock(status, Dock.Right);
        header.Children.Add(status);
        header.Children.Add(DayBoxIcons.WidgetLabel("네트워크", "M2 12H7L10 3L14 21L17 12H22", HomeWidgetKind.Network, 2));
        DockPanel.SetDock(header, Dock.Top);
        content.Children.Add(header);
        var rates = new UniformGrid { Columns = 2, Margin = new Thickness(0, 6, 0, 6) };
        DockPanel.SetDock(rates, Dock.Top);
        content.Children.Add(rates);
        AddRate("↓ 다운로드", down, downUnit, "SuccessBrush", incoming);
        AddRate("↑ 업로드", up, upUnit, "AccentBrush", outgoing);
        var legend = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        DockPanel.SetDock(legend, Dock.Bottom);
        DockPanel.SetDock(delay, Dock.Right);
        legend.Children.Add(delay);
        legend.Children.Add(new TextBlock { Text = "최근 60초", FontSize = 11 });
        content.Children.Add(legend);
        graph.Children.Add(incoming);
        graph.Children.Add(outgoing);
        message.HorizontalAlignment = HorizontalAlignment.Center;
        var plot = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(4),
            Child = new Grid { Children = { graph, message } } };
        plot.SetResourceReference(BackgroundProperty, "PanelBrush");
        content.Children.Add(plot);
        graph.SizeChanged += (_, _) => Draw();
        Reset("확인 중", "연결 확인 중");
        Unloaded += (_, _) => SetActive(false);

        void AddRate(string title, TextBlock value, TextBlock unit, string brush, Polyline line)
        {
            line.SetResourceReference(Shape.StrokeProperty, brush);
            var caption = Label(12);
            caption.Text = title;
            caption.SetResourceReference(TextBlock.ForegroundProperty, brush);
            value.FontWeight = FontWeights.Bold;
            unit.Text = "MB/s";
            unit.VerticalAlignment = VerticalAlignment.Bottom;
            unit.Margin = new Thickness(3, 0, 0, 2);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { value, unit } };
            rates.Children.Add(new StackPanel { Children = { caption,
                new Viewbox { Child = row, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left } } });
        }
    }

    internal void SetActive(bool active)
    {
        if (active == (lifetime is not null)) return;
        if (active)
        {
            lifetime = new();
            Reset("확인 중", "연결 확인 중");
            _ = MonitorAsync(lifetime.Token);
        }
        else
        {
            lifetime?.Cancel();
            lifetime?.Dispose();
            lifetime = null;
        }
    }

    private async Task MonitorAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            do
            {
                try
                {
                    var sample = await Task.Run(Read, token);
                    if (token.IsCancellationRequested) break;
                    if (sample is null) Reset("연결 끊김", "인터넷 연결을 확인하세요.");
                    else
                    {
                        Update(sample);
                        if (sample.Gateway is { } gateway && (lastPing == 0 || Stopwatch.GetElapsedTime(lastPing).TotalSeconds >= 5))
                        {
                            lastPing = sample.Time;
                            using var ping = new Ping();
                            PingReply? reply = null;
                            try { reply = await ping.SendPingAsync(gateway, 800); }
                            catch (PingException) { /* ICMP 차단 시 전송량은 계속 표시 */ }
                            if (token.IsCancellationRequested) break;
                            delay.Text = "게이트웨이 " + (reply?.Status == IPStatus.Success ?
                                (reply.RoundtripTime == 0 ? "<1 ms" : $"{reply.RoundtripTime} ms") : "—");
                        }
                    }
                }
                catch (Exception ex) when (ex is NetworkInformationException or COMException or UnauthorizedAccessException or SocketException)
                {
                    if (!token.IsCancellationRequested) Reset("조회 실패", "네트워크 정보를 읽을 수 없습니다.");
                }
            } while (await timer.WaitForNextTickAsync(token));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private void Reset(string state, string hint)
    {
        previous = null;
        lastPing = 0;
        history.Clear();
        incoming.Points.Clear();
        outgoing.Points.Clear();
        status.Text = "● " + state;
        status.ToolTip = null;
        status.SetResourceReference(TextBlock.ForegroundProperty, state == "확인 중" ? "MutedBrush" : "ErrorBrush");
        message.Text = hint;
        delay.Text = "게이트웨이 —";
        down.Text = up.Text = "—";
        downUnit.Text = upUnit.Text = "";
    }

    private void Update(Sample next)
    {
        var old = previous;
        if (old is null || old.Id != next.Id || !Equals(old.Gateway, next.Gateway) ||
            next.Received < old.Received || next.Sent < old.Sent || Stopwatch.GetElapsedTime(old.Time, next.Time).TotalSeconds > 5)
            Reset("확인 중", "전송량 측정 중");
        else
        {
            var seconds = Stopwatch.GetElapsedTime(old.Time, next.Time).TotalSeconds;
            var rx = (next.Received - old.Received) / seconds / 1_000_000;
            var tx = (next.Sent - old.Sent) / seconds / 1_000_000;
            ShowRate(rx, down, downUnit);
            ShowRate(tx, up, upUnit);
            message.Text = "";
            history.Enqueue((next.Time, rx, tx));
            while (Stopwatch.GetElapsedTime(history.Peek().Time, next.Time).TotalSeconds > 60) history.Dequeue();
            Draw();
        }
        previous = next;
        status.Text = $"● {next.Kind} 연결됨";
        status.ToolTip = next.Name;
        status.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
    }

    private static void ShowRate(double rate, TextBlock value, TextBlock unit)
    {
        value.Text = rate < 1 ? (rate * 1000).ToString("0.0") : rate.ToString("0.00");
        unit.Text = rate < 1 ? "KB/s" : "MB/s";
    }

    private void Draw()
    {
        if (history.Count == 0) return;
        var scale = (graph.ActualHeight - 4) / Math.Max(.001, history.Max(s => Math.Max(s.Down, s.Up)));
        var now = history.Last().Time;
        var rx = new PointCollection();
        var tx = new PointCollection();
        foreach (var sample in history)
        {
            var x = graph.ActualWidth * (1 - Stopwatch.GetElapsedTime(sample.Time, now).TotalSeconds / 60);
            rx.Add(new(x, graph.ActualHeight - 2 - sample.Down * scale));
            tx.Add(new(x, graph.ActualHeight - 2 - sample.Up * scale));
        }
        incoming.Points = rx;
        outgoing.Points = tx;
    }
}
