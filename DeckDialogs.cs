using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace DayBox;

internal static class DeckDialogs
{
    private sealed record ActionChoice(DeckAction Value, string Label, string Icon);
    private sealed record IconChoice(string Value, string Label, string Geometry);
    private sealed record ColorChoice(string Value, string Label);

    private static readonly ActionChoice[] Actions =
    [
        new(DeckAction.App, "앱", "app"), new(DeckAction.File, "파일", "file"),
        new(DeckAction.Folder, "폴더", "folder"), new(DeckAction.Url, "URL", "link"),
        new(DeckAction.Volume, "볼륨 조절", "volume"), new(DeckAction.Mute, "음소거 전환", "mute"),
        new(DeckAction.Media, "재생·일시정지", "play")
    ];

    private static readonly IconChoice[] Icons =
    [
        new("app", "앱", "M4,4 H20 V20 H4 Z M4,9 H20 M7,6.5 H8"),
        new("file", "파일", "M6,3 H14 L19,8 V21 H6 Z M14,3 V8 H19 M9,13 H16 M9,17 H16"),
        new("folder", "폴더", "M3,6 H10 L12,8 H20 V19 H3 Z M3,10 H20"),
        new("link", "링크", "M10,8 L13,5 A4,4 0 0 1 19,11 L16,14 M14,16 L11,19 A4,4 0 0 1 5,13 L8,10 M9,15 L15,9"),
        new("volume", "스피커", "M3,9 H7 L12,5 V19 L7,15 H3 Z M15,9 Q18,12 15,15 M18,6 Q24,12 18,18"),
        new("mute", "음소거", "M3,9 H7 L12,5 V19 L7,15 H3 Z M16,9 L21,15 M21,9 L16,15"),
        new("play", "재생", "M6,4 L19,12 L6,20 Z"),
        new("terminal", "터미널", "M3,4 H21 V20 H3 Z M7,8 L11,12 L7,16 M13,16 H17"),
        new("editor", "코드 편집기", "M4,4 H20 V20 H4 Z M8.5,9 L6,12 L8.5,15 M15.5,9 L18,12 L15.5,15 M13,8 L11,16"),
        new("headphones", "헤드폰", "M4,13 V11 A8,8 0 0 1 20,11 V13 M4,13 H8 V19 H4 Z M16,13 H20 V19 H16 Z"),
        new("metrics", "성능", "M4,5 V20 H21 M8,17 V13 M12,17 V8 M16,17 V11 M20,17 V6"),
        new("star", "별", "M12,3 L15,9 L22,10 L17,15 L18,22 L12,18 L6,22 L7,15 L2,10 L9,9 Z")
    ];

    private static readonly ColorChoice[] Colors =
    [
        new("#C8B8FF", "라벤더"), new("#B8F2D4", "민트"), new("#B8DFFF", "하늘"),
        new("#FFD4AE", "살구"), new("#FFBDD1", "장미"), new("#F5E4A5", "크림")
    ];

    internal static string ActionName(DeckAction action) => Actions.FirstOrDefault(option => option.Value == action)?.Label ?? "지원되지 않음";

    internal static FrameworkElement Icon(DeckEntry entry, int size)
    {
        var option = Icons.FirstOrDefault(icon => icon.Value == entry.Icon) ?? Icons[0];
        var border = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8),
            Background = ProductPanel.BrushFrom(entry.Color), Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(option.Geometry), Stroke = ProductPanel.BrushFrom("#19172E"), StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Stretch = Stretch.Uniform, Width = size * 0.52, Height = size * 0.52,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            } };
        return border;
    }

    internal static bool Edit(CalendarStore store, DeckEntry? entry)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, error) = CalendarDialogs.CreateWindow(entry is null ? "실행 버튼 추가" : "실행 버튼 편집", form, 470, null);
        var name = CalendarDialogs.Input(entry?.Name ?? "");
        name.MaxLength = 64;
        var action = Select(Actions, nameof(ActionChoice.Label), nameof(ActionChoice.Value), entry?.Action ?? DeckAction.App);
        var icon = Select(Icons, nameof(IconChoice.Label), nameof(IconChoice.Value), entry?.Icon ?? Actions[0].Icon);
        var color = Select(Colors, nameof(ColorChoice.Label), nameof(ColorChoice.Value), entry?.Color ?? Colors[0].Value);
        var favorite = new CheckBox { Content = "홈 즐겨찾기에 표시", Margin = new Thickness(0, 10, 0, 5), IsChecked = entry?.Favorite ?? false };
        Add("버튼 이름", name);
        Add("동작", action);

        var currentAction = (DeckAction)action.SelectedValue;
        var target = CalendarDialogs.Input(entry?.Target ?? "");
        AutomationProperties.SetName(target, "대상");
        var browse = CalendarDialogs.DialogButton("찾아보기", () =>
        {
            if (currentAction == DeckAction.Folder)
            {
                var dialog = new OpenFolderDialog { Title = "폴더 선택" };
                if (dialog.ShowDialog(window) == true) target.Text = dialog.FolderName;
            }
            else
            {
                var dialog = new OpenFileDialog { Title = "파일 선택", CheckFileExists = true, DereferenceLinks = false,
                    Filter = currentAction == DeckAction.App ? "앱 또는 바로가기 (*.exe;*.lnk)|*.exe;*.lnk" : "모든 파일 (*.*)|*.*" };
                if (dialog.ShowDialog(window) == true) target.Text = dialog.FileName;
            }
        });
        browse.Margin = new Thickness(6, 0, 0, 0);
        var targetInput = new DockPanel();
        DockPanel.SetDock(browse, Dock.Right);
        targetInput.Children.Add(browse);
        targetInput.Children.Add(target);
        var targetLabel = new TextBlock { Margin = new Thickness(0, 2, 0, 3) };
        var targetRow = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        targetRow.Children.Add(targetLabel);
        targetRow.Children.Add(targetInput);
        form.Children.Add(targetRow);
        var drafts = new Dictionary<DeckAction, string>();
        RefreshTarget();
        action.SelectionChanged += (_, _) =>
        {
            drafts[currentAction] = target.Text;
            var next = (DeckAction)action.SelectedValue;
            if ((string)icon.SelectedValue == Actions.First(choice => choice.Value == currentAction).Icon)
                icon.SelectedValue = Actions.First(choice => choice.Value == next).Icon;
            currentAction = next;
            target.Text = drafts.TryGetValue(currentAction, out var draft) ? draft : currentAction == DeckAction.Volume ? "10" : "";
            error.Text = "";
            RefreshTarget();
        };

        var appearance = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        appearance.ColumnDefinitions.Add(new ColumnDefinition());
        appearance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        appearance.ColumnDefinitions.Add(new ColumnDefinition());
        var iconField = new StackPanel();
        var colorField = new StackPanel();
        Grid.SetColumn(colorField, 2);
        CalendarDialogs.AddField(iconField, "아이콘", icon);
        CalendarDialogs.AddField(colorField, "색상", color);
        appearance.Children.Add(iconField);
        appearance.Children.Add(colorField);
        form.Children.Add(appearance);
        form.Children.Add(favorite);
        form.Children.Add(error);

        CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            var title = name.Text.Trim();
            var destination = targetRow.Visibility == Visibility.Visible ? target.Text.Trim() : "";
            var invalid = title.Length == 0 ? "버튼 이름을 입력하세요." : DeckRunner.ValidateTarget(currentAction, destination);
            if (invalid is not null) { error.Text = invalid; Keyboard.Focus(title.Length == 0 ? name : target); return; }
            var value = new DeckEntry(entry?.Id ?? 0, title, currentAction, destination, (string)icon.SelectedValue,
                (string)color.SelectedValue, favorite.IsChecked == true);
            if (CalendarDialogs.TrySave(error, () => store.SaveDeckEntry(value))) window.DialogResult = true;
        });
        FocusManager.SetFocusedElement(window, name);
        window.ContentRendered += (_, _) => { window.Activate(); Keyboard.Focus(name); };
        return window.ShowDialog() == true;

        void Add(string label, FrameworkElement field)
        {
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            CalendarDialogs.AddField(row, label, field);
            form.Children.Add(row);
        }

        void RefreshTarget()
        {
            targetLabel.Text = currentAction switch
            {
                DeckAction.Url => "웹 주소 (HTTP 또는 HTTPS)", DeckAction.Volume => "볼륨 변화량 (예: 10 또는 -10)", _ => "대상 경로"
            };
            browse.Visibility = DeckRunner.HasPath(currentAction) ? Visibility.Visible : Visibility.Collapsed;
            targetRow.Visibility = currentAction is DeckAction.Mute or DeckAction.Media ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private static ComboBox Select<T>(T[] items, string display, string value, object selected)
    {
        var itemStyle = new Style(typeof(ComboBoxItem), (Style)Application.Current.FindResource(typeof(ComboBoxItem)));
        itemStyle.Setters.Add(new Setter(AutomationProperties.NameProperty, new Binding(display)));
        return new ComboBox { ItemsSource = items, DisplayMemberPath = display, SelectedValuePath = value,
            SelectedValue = selected, ItemContainerStyle = itemStyle };
    }
}
