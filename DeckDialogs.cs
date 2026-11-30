using System;
using System.Collections.Generic;
using System.IO;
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
    private sealed record WindowsTool(string Name, string Executable, string Icon);

    private static readonly ActionChoice[] Actions =
    [
        new(DeckAction.App, "앱", "app"), new(DeckAction.File, "파일", "file"),
        new(DeckAction.Folder, "폴더", "folder"), new(DeckAction.Url, "URL", "link"),
        new(DeckAction.Volume, "볼륨 조절", "volume"), new(DeckAction.Mute, "음소거 전환", "mute"),
        new(DeckAction.Media, "재생·일시정지", "play"), new(DeckAction.Project, "프로젝트 런처", "folder")
    ];

    private static readonly ActionChoice[] LaunchActions = Actions.Where(choice => DeckTarget.CanOpen(choice.Value)).ToArray();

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
    private static readonly IconChoice CustomIconChoice = new("custom-image", "사용자 이미지", "");

    private static readonly ColorChoice[] Colors =
    [
        new("#C8B8FF", "라벤더"), new("#B8F2D4", "민트"), new("#B8DFFF", "하늘"),
        new("#FFD4AE", "살구"), new("#FFBDD1", "장미"), new("#F5E4A5", "크림")
    ];

    private static readonly WindowsTool[] WindowsTools =
    [
        new("메모장", Path.Combine(Environment.SystemDirectory, "notepad.exe"), "file"),
        new("계산기", Path.Combine(Environment.SystemDirectory, "calc.exe"), "app"),
        new("작업 관리자", Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"), "metrics")
    ];

    internal static string ActionName(DeckAction action) => Actions.FirstOrDefault(option => option.Value == action)?.Label ?? "지원되지 않음";

    internal static FrameworkElement Icon(DeckEntry entry, int size)
    {
        var option = Icons.FirstOrDefault(icon => icon.Value == entry.Icon) ?? Icons[0];
        var border = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8),
            Background = ProductPanel.BrushFrom(entry.Color) };
        if (DeckIconImage.Read(entry.Icon) is { } image)
        {
            border.Child = new Image { Source = image, Margin = new Thickness(3), Stretch = Stretch.Uniform };
            return border;
        }
        border.Child = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(option.Geometry), Stroke = ProductPanel.BrushFrom("#19172E"), StrokeThickness = 1.8,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Stretch = Stretch.Uniform, Width = size * 0.52, Height = size * 0.52,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
        return border;
    }

    internal static bool Edit(CalendarStore store, DeckEntry? entry)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, error) = CalendarDialogs.CreateWindow(entry is null ? "실행 버튼 추가" : "실행 버튼 편집", form, 470, null);
        var name = CalendarDialogs.Input(entry?.Name ?? "");
        name.MaxLength = 64;
        var action = Select(Actions, nameof(ActionChoice.Label), nameof(ActionChoice.Value), entry?.Action ?? DeckAction.App);
        var customImage = DeckIconImage.Read(entry?.Icon);
        var customIcon = customImage is null ? null : entry!.Icon;
        var selectedIcon = Icons.Any(option => option.Value == entry?.Icon) ? entry!.Icon : Actions[0].Icon;
        var icon = Select(customIcon is null ? Icons : [.. Icons, CustomIconChoice], nameof(IconChoice.Label), nameof(IconChoice.Value),
            customIcon is null ? selectedIcon : CustomIconChoice.Value);
        var color = Select(Colors, nameof(ColorChoice.Label), nameof(ColorChoice.Value), entry?.Color ?? Colors[0].Value);
        var favorite = new CheckBox { Content = "홈 즐겨찾기에 표시", Margin = new Thickness(0, 10, 0, 5), IsChecked = entry?.Favorite ?? false };
        Add("버튼 이름", name);
        Add("동작", action);

        var currentAction = (DeckAction)action.SelectedValue;
        var target = CalendarDialogs.Input(entry?.Target ?? "");
        AutomationProperties.SetName(target, "대상");
        var (targetInput, browse) = TargetInput(window, target, () => currentAction);
        var targetLabel = new TextBlock { Margin = new Thickness(0, 2, 0, 3) };
        var targetRow = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        targetRow.Children.Add(targetLabel);
        targetRow.Children.Add(targetInput);
        form.Children.Add(targetRow);
        var targets = entry?.LaunchTargets ?? [];
        var projectRow = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var targetCount = new TextBlock { Text = ProjectCount() };
        var editTargets = CalendarDialogs.DialogButton("대상 설정", () =>
        {
            if (EditProjectTargets(window, targets) is not { } edited) return;
            targets = edited;
            targetCount.Text = ProjectCount();
            error.Text = "";
        });
        projectRow.Children.Add(targetCount);
        projectRow.Children.Add(editTargets);
        form.Children.Add(projectRow);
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
        var chooseTool = CalendarDialogs.DialogButton("Windows 기본 도구", () =>
        {
            if (SelectWindowsTool(window) is not { } tool) return;
            action.SelectedValue = DeckAction.App;
            name.Text = tool.Name;
            target.Text = tool.Executable;
            icon.SelectedValue = tool.Icon;
            error.Text = "";
        });
        chooseTool.HorizontalAlignment = HorizontalAlignment.Left;
        chooseTool.Margin = new Thickness(0, 0, 0, 10);
        form.Children.Insert(0, chooseTool);

        var appearance = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        appearance.ColumnDefinitions.Add(new ColumnDefinition());
        appearance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        appearance.ColumnDefinitions.Add(new ColumnDefinition());
        var iconField = new StackPanel();
        var colorField = new StackPanel();
        Grid.SetColumn(colorField, 2);
        CalendarDialogs.AddField(iconField, "아이콘", icon);
        var iconPreview = new Image { Source = customImage, Width = 30, Height = 30, Margin = new Thickness(4, 8, 0, 0) };
        var chooseImage = CalendarDialogs.DialogButton("이미지 선택", () =>
        {
            var dialog = new OpenFileDialog
            {
                Title = "버튼 아이콘 이미지 선택", CheckFileExists = true,
                Filter = "이미지 (*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif;*.tif;*.tiff)|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif;*.tif;*.tiff"
            };
            if (dialog.ShowDialog(window) != true) return;
            try { customIcon = DeckIconImage.Import(dialog.FileName); }
            catch (Exception ex) when (DeckIconImage.IsImageError(ex))
            {
                error.Text = ex is FormatException ? ex.Message : "이미지를 읽을 수 없습니다. 지원되는 이미지 파일을 선택하세요.";
                return;
            }
            iconPreview.Source = DeckIconImage.Read(customIcon);
            if (icon.Items.Count == Icons.Length) icon.ItemsSource = Icons.Append(CustomIconChoice).ToArray();
            icon.SelectedValue = CustomIconChoice.Value;
            error.Text = "";
        });
        var imageControls = new StackPanel { Orientation = Orientation.Horizontal };
        imageControls.Children.Add(chooseImage);
        imageControls.Children.Add(iconPreview);
        iconField.Children.Add(imageControls);
        iconPreview.Visibility = customIcon is null ? Visibility.Collapsed : Visibility.Visible;
        icon.SelectionChanged += (_, _) => iconPreview.Visibility = Equals(icon.SelectedValue, CustomIconChoice.Value)
            ? Visibility.Visible : Visibility.Collapsed;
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
            if (currentAction == DeckAction.Project && targets.Length < 2)
            {
                error.Text = "프로젝트 런처에 대상을 두 개 이상 추가하세요.";
                Keyboard.Focus(editTargets);
                return;
            }
            var iconValue = Equals(icon.SelectedValue, CustomIconChoice.Value) ? customIcon! : (string)icon.SelectedValue;
            var value = new DeckEntry(entry?.Id ?? 0, title, currentAction, destination, iconValue,
                (string)color.SelectedValue, favorite.IsChecked == true, currentAction == DeckAction.Project ? targets : null);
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
                DeckAction.App => "실행 파일 또는 바로가기 (.exe, .lnk)",
                DeckAction.Url => "웹 주소 (HTTP 또는 HTTPS)",
                DeckAction.Volume => "볼륨 변화량 (예: 10 또는 -10)",
                _ => "대상 경로"
            };
            browse.Visibility = DeckRunner.HasPath(currentAction) ? Visibility.Visible : Visibility.Collapsed;
            targetRow.Visibility = currentAction is DeckAction.Mute or DeckAction.Media or DeckAction.Project
                ? Visibility.Collapsed : Visibility.Visible;
            projectRow.Visibility = currentAction == DeckAction.Project ? Visibility.Visible : Visibility.Collapsed;
        }

        string ProjectCount() => $"실행 대상 {targets.Length}개";
    }

    private static WindowsTool? SelectWindowsTool(Window owner)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, _) = CalendarDialogs.CreateWindow("Windows 기본 도구", form, 330, owner);
        WindowsTool? selected = null;
        var available = WindowsTools.Where(tool => File.Exists(tool.Executable));
        if (FindWindowsTerminal() is { } terminal)
            available = available.Append(new WindowsTool("Windows Terminal", terminal, "terminal"));
        foreach (var tool in available)
        {
            var button = CalendarDialogs.DialogButton(tool.Name, () =>
            {
                selected = tool;
                window.DialogResult = true;
            });
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            form.Children.Add(button);
        }
        if (form.Children.Count == 0)
            form.Children.Add(new TextBlock { Text = "이 PC에서 등록할 수 있는 Windows 기본 도구가 없습니다.", TextWrapping = TextWrapping.Wrap });
        var cancel = CalendarDialogs.DialogButton("취소", () => window.DialogResult = false);
        cancel.HorizontalAlignment = HorizontalAlignment.Right;
        cancel.IsCancel = true;
        form.Children.Add(cancel);
        return window.ShowDialog() == true ? selected : null;
    }

    private static string? FindWindowsTerminal()
    {
        const string aliasDirectory = @"Microsoft\WindowsApps";
        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), aliasDirectory);
        return (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => Path.TrimEndingDirectorySeparator(entry.Trim().Trim('"')))
            .Where(entry => Path.IsPathFullyQualified(entry) && entry.EndsWith(Path.DirectorySeparatorChar + aliasDirectory, StringComparison.OrdinalIgnoreCase))
            .Prepend(local).Select(entry => Path.Combine(entry, "wt.exe")).FirstOrDefault(File.Exists);
    }

    private static DeckTarget[]? EditProjectTargets(Window owner, DeckTarget[] initial)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, _) = CalendarDialogs.CreateWindow("프로젝트 런처 대상 설정", form, 510, owner);
        var targets = initial.ToList();
        var list = new ListBox { Height = 185 };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        CalendarDialogs.AddField(form, "실행 순서", list);
        var actions = new WrapPanel();
        actions.Children.Add(CalendarDialogs.DialogButton("대상 추가", () =>
        {
            if (EditProjectTarget(window, null) is not { } added) return;
            targets.Add(added);
            Refresh(targets.Count - 1);
        }));
        var edit = CalendarDialogs.DialogButton("대상 편집", () =>
        {
            var index = list.SelectedIndex;
            if (index < 0 || EditProjectTarget(window, targets[index]) is not { } changed) return;
            targets[index] = changed;
            Refresh(index);
        });
        var remove = CalendarDialogs.DialogButton("대상 삭제", () =>
        {
            var index = list.SelectedIndex;
            if (index < 0) return;
            targets.RemoveAt(index);
            Refresh(Math.Min(index, targets.Count - 1));
        });
        var up = CalendarDialogs.DialogButton("위로", () => Move(-1));
        var down = CalendarDialogs.DialogButton("아래로", () => Move(1));
        foreach (var button in new[] { edit, remove, up, down }) actions.Children.Add(button);
        form.Children.Add(actions);
        list.SelectionChanged += (_, _) => UpdateButtons();
        CalendarDialogs.AddActions(form, window, "적용", () => window.DialogResult = true);
        Refresh(initial.Length == 0 ? -1 : 0);
        UpdateButtons();
        return window.ShowDialog() == true ? targets.ToArray() : null;

        void Refresh(int selected)
        {
            list.Items.Clear();
            for (var index = 0; index < targets.Count; index++)
            {
                var target = targets[index];
                var description = $"{index + 1}. {ActionName(target.Action)} · {target.Target}";
                var item = new ListBoxItem
                {
                    Content = new TextBlock { Text = description, TextTrimming = TextTrimming.CharacterEllipsis },
                    ToolTip = description
                };
                AutomationProperties.SetName(item, description);
                list.Items.Add(item);
            }
            list.SelectedIndex = selected;
            if (selected >= 0) list.ScrollIntoView(list.SelectedItem);
        }

        void UpdateButtons()
        {
            var selected = list.SelectedIndex;
            edit.IsEnabled = remove.IsEnabled = selected >= 0;
            up.IsEnabled = selected > 0;
            down.IsEnabled = selected >= 0 && selected < targets.Count - 1;
        }

        void Move(int offset)
        {
            var index = list.SelectedIndex;
            var destination = index + offset;
            if (index < 0 || destination < 0 || destination >= targets.Count) return;
            (targets[index], targets[destination]) = (targets[destination], targets[index]);
            Refresh(destination);
        }
    }

    private static DeckTarget? EditProjectTarget(Window owner, DeckTarget? initial)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var (window, error) = CalendarDialogs.CreateWindow(initial is null ? "대상 추가" : "대상 편집", form, 470, owner);
        var action = Select(LaunchActions, nameof(ActionChoice.Label), nameof(ActionChoice.Value), initial?.Action ?? DeckAction.Folder);
        CalendarDialogs.AddField(form, "대상 종류", action);
        var target = CalendarDialogs.Input(initial?.Target ?? "");
        AutomationProperties.SetName(target, "대상");
        var (input, browse) = TargetInput(window, target, () => (DeckAction)action.SelectedValue);
        var hint = new TextBlock { Margin = new Thickness(0, 8, 0, 3) };
        form.Children.Add(hint);
        form.Children.Add(input);
        form.Children.Add(error);
        action.SelectionChanged += (_, _) => Refresh();
        Refresh();
        DeckTarget? result = null;
        CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            var kind = (DeckAction)action.SelectedValue;
            var value = target.Text.Trim();
            if (DeckTarget.Validate(kind, value) is { } invalid)
            {
                error.Text = invalid;
                Keyboard.Focus(target);
                return;
            }
            result = new(kind, value);
            window.DialogResult = true;
        });
        return window.ShowDialog() == true ? result : null;

        void Refresh()
        {
            var kind = (DeckAction)action.SelectedValue;
            hint.Text = kind switch
            {
                DeckAction.App => "실행 파일 또는 바로가기 (.exe, .lnk)",
                DeckAction.Url => "웹 주소 (HTTP 또는 HTTPS)",
                _ => "대상 경로"
            };
            browse.Visibility = DeckRunner.HasPath(kind) ? Visibility.Visible : Visibility.Collapsed;
            error.Text = "";
        }
    }

    private static (DockPanel Input, Button Browse) TargetInput(Window window, TextBox target, Func<DeckAction> currentAction)
    {
        var browse = CalendarDialogs.DialogButton("찾아보기", () =>
        {
            var action = currentAction();
            if (action == DeckAction.Folder)
            {
                var dialog = new OpenFolderDialog { Title = "폴더 선택" };
                if (dialog.ShowDialog(window) == true) target.Text = dialog.FolderName;
            }
            else
            {
                var dialog = new OpenFileDialog { Title = "파일 선택", CheckFileExists = true, DereferenceLinks = false,
                    Filter = action == DeckAction.App ? "앱 또는 바로가기 (*.exe;*.lnk)|*.exe;*.lnk" : "모든 파일 (*.*)|*.*" };
                if (dialog.ShowDialog(window) == true) target.Text = dialog.FileName;
            }
        });
        browse.Margin = new Thickness(6, 0, 0, 0);
        var input = new DockPanel();
        DockPanel.SetDock(browse, Dock.Right);
        input.Children.Add(browse);
        input.Children.Add(target);
        return (input, browse);
    }

    private static ComboBox Select<T>(T[] items, string display, string value, object selected)
    {
        var itemStyle = new Style(typeof(ComboBoxItem), (Style)Application.Current.FindResource(typeof(ComboBoxItem)));
        itemStyle.Setters.Add(new Setter(AutomationProperties.NameProperty, new Binding(display)));
        return new ComboBox { ItemsSource = items, DisplayMemberPath = display, SelectedValuePath = value,
            SelectedValue = selected, ItemContainerStyle = itemStyle };
    }
}
