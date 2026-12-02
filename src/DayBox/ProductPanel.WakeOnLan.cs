using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DayBox;

internal partial class ProductPanel
{
    private readonly Dictionary<string, (Button Button, TextBlock Status)> wakeRows = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Text, string? Detail, string Brush)> wakeStatus = new(StringComparer.Ordinal);
    private readonly HashSet<string> wakingPcs = new(StringComparer.Ordinal);

    private Border CreateWakeCard()
    {
        var content = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        var settings = CommandButton("", "WOL 위젯 설정", OpenWakeSettings);
        settings.Content = DayBoxIcons.Draw(DayBoxIcons.Gear, 15);
        settings.Width = 32;
        settings.MinHeight = 32;
        settings.Margin = new Thickness(0);
        settings.Padding = new Thickness(0);
        DockPanel.SetDock(settings, Dock.Right);
        header.Children.Add(settings);
        header.Children.Add(DayBoxIcons.WidgetLabel(WidgetName(HomeWidgetKind.WakeOnLan), DayBoxIcons.Power, HomeWidgetKind.WakeOnLan));
        DockPanel.SetDock(header, Dock.Top);
        content.Children.Add(header);
        var items = new StackPanel();
        try
        {
            var targets = store.ReadWakeTargets();
            if (targets.Length == 0) items.Children.Add(Detail("등록된 PC가 없습니다."));
            foreach (var target in targets)
            {
                var status = Detail("");
                status.Margin = new Thickness(0);
                status.FontSize = 11;
                var button = new Button { Content = DayBoxIcons.Label("켜기", DayBoxIcons.Power), Padding = new Thickness(7, 4, 7, 4),
                    Margin = new Thickness(8, 0, 0, 0), MinHeight = 34 };
                AutomationProperties.SetName(button, $"{target.Name} 켜기");
                button.Click += async (_, _) => await WakePcAsync(target);
                var row = new DockPanel { Margin = new Thickness(0, 1, 0, 5) };
                DockPanel.SetDock(button, Dock.Right);
                row.Children.Add(button);
                var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(new TextBlock { Text = target.Name, ToolTip = target.Name, FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis });
                label.Children.Add(status);
                row.Children.Add(label);
                items.Children.Add(row);
                wakeRows[target.Mac] = (button, status);
                UpdateWakeRow(target.Mac);
            }
        }
        catch (InvalidDataException ex) { items.Children.Add(Detail(ex.Message)); }
        content.Children.Add(new ScrollViewer { Content = items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var card = new Border { Child = content, Padding = new Thickness(12, 9, 12, 9) };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return card;
    }

    private async Task WakePcAsync(WakeTarget target)
    {
        var mac = target.Mac;
        if (!wakingPcs.Add(mac)) return;
        wakeStatus[mac] = ("켜는 중…", null, "MutedBrush");
        UpdateWakeRow(mac);
        var sent = false;
        try
        {
            var networks = await Task.Run(() => WakeOnLan.Send(target));
            sent = true;
            SetStatus("켜기 신호 보냄", "PC의 응답을 확인 중입니다.", "MutedBrush");
            var probes = await Task.Run(() => WakeOnLan.ProbeTargets(target, networks));
            for (var attempt = 0; attempt < 8 && probes.Length > 0; attempt++)
            {
                await Task.Delay(TimeSpan.FromSeconds(3));
                if (!await Task.Run(() => probes.Any(probe => WakeOnLan.Replies(mac, probe.Network, probe.Address)))) continue;
                SetStatus("온라인", $"{DateTime.Now:HH:mm:ss}에 유선 랜 MAC의 응답을 확인했습니다.", "SuccessBrush");
                return;
            }
            SetStatus("켜기 신호 보냄", "PC의 응답을 확인하지 못했습니다.", "MutedBrush");
        }
        catch (Exception ex) when (ex is InvalidOperationException or NetworkInformationException or System.Net.Sockets.SocketException)
        {
            SetStatus(sent ? "켜기 신호 보냄" : "신호 전송 실패", ex.Message, sent ? "MutedBrush" : "ErrorBrush");
        }
        finally
        {
            wakingPcs.Remove(mac);
            UpdateWakeRow(mac);
        }

        void SetStatus(string text, string? detail, string brush)
        {
            if (!wakeStatus.ContainsKey(mac)) return;
            wakeStatus[mac] = (text, detail, brush);
            UpdateWakeRow(mac);
        }
    }

    private void UpdateWakeRow(string mac)
    {
        if (!wakeRows.TryGetValue(mac, out var row)) return;
        var state = wakeStatus.GetValueOrDefault(mac);
        row.Button.IsEnabled = !wakingPcs.Contains(mac);
        row.Status.Text = state.Text ?? "";
        row.Status.Visibility = state.Text is null ? Visibility.Collapsed : Visibility.Visible;
        row.Status.ToolTip = state.Detail;
        row.Status.SetResourceReference(TextBlock.ForegroundProperty, state.Brush ?? "MutedBrush");
        if (state.Text is not null && state.Detail is not null && state.Brush == "ErrorBrush")
            row.Status.Text = $"{state.Text} · {state.Detail}";
    }

    private void OpenWakeSettings()
    {
        WakeTarget[] targets;
        try { targets = store.ReadWakeTargets(); }
        catch (InvalidDataException ex) { CalendarDialogs.Alert("WOL 위젯 설정", ex.Message); return; }
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, _) = CalendarDialogs.CreateWindow("WOL 위젯 설정", form, 430, Window.GetWindow(this));
        var list = new StackPanel();
        form.Children.Add(new ScrollViewer { Content = list, MaxHeight = 270, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var close = CalendarDialogs.DialogButton("닫기", window.Close);
        close.IsCancel = true;
        var add = new Button { Style = (Style)FindResource("PrimaryButton"), Margin = new Thickness(4, 8, 0, 0) };
        DayBoxIcons.SetButtonLabel(add, "PC 추가", DayBoxIcons.Plus);
        add.Click += (_, _) => Edit(-1);
        actions.Children.Add(close);
        actions.Children.Add(add);
        form.Children.Add(actions);
        var changed = false;
        Refresh();
        window.ShowDialog();
        if (changed) RenderHome();

        void Refresh()
        {
            list.Children.Clear();
            add.IsEnabled = targets.Length < WakeTarget.Limit;
            if (targets.Length == 0) list.Children.Add(Detail("등록된 PC가 없습니다."));
            for (var index = 0; index < targets.Length; index++)
            {
                var target = targets[index];
                var current = index;
                var edit = CommandButton("편집", $"{target.Name} 편집", () => Edit(current));
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
                DockPanel.SetDock(edit, Dock.Right);
                row.Children.Add(edit);
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = target.Name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                text.Children.Add(Detail(target.Mac));
                row.Children.Add(text);
                list.Children.Add(row);
            }
        }

        void Edit(int index)
        {
            var current = index < 0 ? null : targets[index];
            var editor = new StackPanel { Margin = new Thickness(18) };
            var (dialog, status) = CalendarDialogs.CreateWindow(current is null ? "PC 추가" : "PC 편집", editor, 430, window);
            var name = CalendarDialogs.Input(current?.Name ?? "");
            name.MaxLength = WakeTarget.NameLimit;
            var mac = CalendarDialogs.Input(current?.Mac ?? "");
            mac.MaxLength = 32;
            CalendarDialogs.AddField(editor, "PC 이름", name);
            CalendarDialogs.AddField(editor, "유선 랜 MAC 주소", mac);
            var detect = new Button { Content = "이 PC의 MAC 주소 가져오기", HorizontalAlignment = HorizontalAlignment.Left };
            editor.Children.Add(detect);
            var adapters = new ComboBox { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 6) };
            AutomationProperties.SetName(adapters, "이 PC의 유선 랜 어댑터");
            adapters.SelectionChanged += (_, _) =>
            {
                if (adapters.SelectedItem is ComboBoxItem { Tag: string address }) mac.Text = address;
            };
            editor.Children.Add(adapters);
            editor.Children.Add(status);
            detect.Click += async (_, _) =>
            {
                detect.IsEnabled = false;
                status.Text = "";
                try
                {
                    var choices = await Task.Run(WakeOnLan.EthernetAdapters);
                    if (!dialog.IsVisible) return;
                    adapters.ItemsSource = choices.Select(choice => new ComboBoxItem { Content = $"{choice.Name} · {choice.Mac}", Tag = choice.Mac }).ToArray();
                    adapters.Visibility = choices.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
                    if (choices.Length == 1) mac.Text = choices[0].Mac;
                    if (choices.Length == 0) status.Text = "유선 랜 어댑터를 찾지 못했습니다. MAC 주소를 직접 입력하세요.";
                    if (choices.Length > 1) adapters.IsDropDownOpen = true;
                }
                catch (NetworkInformationException)
                { status.Text = "유선 랜 어댑터를 읽지 못했습니다. MAC 주소를 직접 입력하세요."; }
                finally { detect.IsEnabled = true; }
            };
            CalendarDialogs.AddActions(editor, dialog, "저장", () =>
            {
                var macAddress = WakeOnLan.NormalizeMac(mac.Text);
                var target = new WakeTarget(name.Text.Trim(), macAddress ?? "", macAddress == current?.Mac ? current?.Ip : null);
                if (!target.IsValid()) { status.Text = "PC 이름과 유선 랜 MAC 주소를 확인하세요."; return; }
                if (targets.Where((_, i) => i != index).Any(pc => pc.Mac == target.Mac))
                { status.Text = "이미 등록된 MAC 주소입니다."; return; }
                WakeTarget[] next = index < 0 ? [.. targets, target] :
                    targets.Select((pc, i) => i == index ? target : pc).ToArray();
                if (!CalendarDialogs.TrySave(status, () => store.SaveWakeTargets(next))) return;
                if (current is not null && current.Mac != target.Mac) wakeStatus.Remove(current.Mac);
                targets = next;
                changed = true;
                dialog.DialogResult = true;
            });
            dialog.Loaded += (_, _) => name.Focus();
            if (dialog.ShowDialog() == true) Refresh();
        }
    }
}
