using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace DayBox;

internal partial class ProductPanel
{
    private readonly BrightnessController brightness;
    private BrightnessWidget? brightnessWidget;

    private BrightnessWidget CreateBrightnessWidget()
    {
        var widget = new BrightnessWidget(brightness, () => OpenBrightnessShortcuts());
        widget.ContentChanged += QueueWidgetReflow;
        return widget;
    }

    private void UpdateBrightnessWidget() => brightnessWidget?.SetActive(ShouldActivateHomeWidget(brightnessWidget));

    internal void RefreshBrightnessOnDisplayChanged()
    {
        if (brightnessWidget?.Active == true) _ = brightness.RefreshAsync();
    }

    private void OpenBrightnessShortcuts(Window? owner = null)
    {
        var prefs = brightness.Shortcuts;
        var body = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("밝기 단축키", body, 455, owner,
            Detail($"한 번 누를 때마다 {BrightnessController.Step}%p 조절"));
        var targets = new ComboBox { DisplayMemberPath = nameof(BrightnessMonitor.Name) };
        AutomationProperties.SetName(targets, "대상 화면");
        CalendarDialogs.AddField(body, "대상 화면", targets);
        var raise = prefs.Raise;
        var lower = prefs.Lower;
        AddKeyField("밝기 올리기", raise, value => raise = value);
        AddKeyField("밝기 내리기", lower, value => lower = value);
        body.Children.Add(error);
        error.Text = brightness.ShortcutNotice;
        FillTargets(prefs.TargetId);
        window.Loaded += async (_, _) =>
        {
            await brightness.RefreshAsync();
            if (window.IsLoaded) FillTargets((targets.SelectedItem as BrightnessMonitor)?.Id);
        };
        CalendarDialogs.AddActions(body, window, "저장", () =>
        {
            if (targets.SelectedItem is not BrightnessMonitor display) return;
            var next = new BrightnessShortcuts(display.Id.Length == 0 ? null : display.Id, raise, lower);
            var message = brightness.SaveShortcuts(next);
            if (message is null) window.DialogResult = true;
            else error.Text = message;
        });

        brightness.SuspendShortcuts();
        bool? saved = null;
        try { saved = window.ShowDialog(); }
        finally { if (saved != true) brightness.ReloadShortcuts(); }

        void FillTargets(string? selected)
        {
            var choices = new List<BrightnessMonitor> { new("", "모든 지원 화면", null) };
            choices.AddRange(brightness.Monitors.Where(item => item.Percent.HasValue));
            if (!string.IsNullOrEmpty(selected) && !choices.Any(item => item.Id == selected))
                choices.Add(new(selected, "이전에 선택한 화면 · 연결 또는 제어 불가", null));
            targets.ItemsSource = choices;
            targets.SelectedItem = choices.First(item => item.Id == (selected ?? ""));
        }

        void AddKeyField(string label, BrightnessKey? initial, Action<BrightnessKey?> assign)
        {
            var row = new DockPanel();
            var input = CalendarDialogs.Input(KeyLabel(initial));
            input.IsReadOnly = true;
            AutomationProperties.SetName(input, label);
            var clear = CalendarDialogs.DialogButton("지우기", () =>
            {
                assign(null);
                input.Text = KeyLabel(null);
                error.Text = "";
                input.Focus();
            });
            AutomationProperties.SetName(clear, $"{label} 단축키 지우기");
            DockPanel.SetDock(clear, Dock.Right);
            row.Children.Add(clear);
            row.Children.Add(input);
            CalendarDialogs.AddField(body, label, row);
            input.PreviewKeyDown += (_, e) =>
            {
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                if (key is Key.Tab or Key.Escape) return;
                e.Handled = true;
                if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift) return;
                var chord = new BrightnessKey((uint)Keyboard.Modifiers, (uint)KeyInterop.VirtualKeyFromKey(key));
                if (!chord.IsValid) { error.Text = "Ctrl 또는 Alt와 함께 문자, 숫자, 방향키, Home·End, Page Up·Down 또는 F1~F11을 지정하세요."; return; }
                assign(chord);
                input.Text = KeyLabel(chord);
                error.Text = "";
            };
        }
    }

    private static string KeyLabel(BrightnessKey? key)
    {
        if (key is null) return "키 조합 누르기";
        var parts = new List<string>();
        if ((key.Modifiers & 2) != 0) parts.Add("Ctrl");
        if ((key.Modifiers & 1) != 0) parts.Add("Alt");
        if ((key.Modifiers & 4) != 0) parts.Add("Shift");
        var main = KeyInterop.KeyFromVirtualKey((int)key.Key);
        parts.Add(main switch
        {
            Key.Up => "↑", Key.Down => "↓", Key.Left => "←", Key.Right => "→", Key.PageUp => "Page Up", Key.PageDown => "Page Down",
            >= Key.D0 and <= Key.D9 => (main - Key.D0).ToString(), _ => main.ToString()
        });
        return string.Join(" + ", parts);
    }
}
