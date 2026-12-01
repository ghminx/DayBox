using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace DayBox;

internal static class DeckDialogs
{
    private sealed record ActionChoice(DeckAction Value, string Label, string Icon)
    {
        public string IconGeometry => Icons.First(option => option.Value == Icon).Geometry;
    }
    private sealed record IconChoice(string Value, string Label, string Geometry);
    private sealed record ColorChoice(string Value, string Label);
    private sealed record WindowsTool(string Label, string Executable, string Icon)
    {
        public string IconGeometry => Icons.First(option => option.Value == Icon).Geometry;
    }

    private static readonly ActionChoice[] Actions =
    [
        new(DeckAction.App, "앱", "app"), new(DeckAction.File, "파일", "file"),
        new(DeckAction.Folder, "폴더", "folder"), new(DeckAction.Url, "웹 주소", "link"),
        new(DeckAction.Volume, "볼륨 조절", "volume"), new(DeckAction.Mute, "음소거", "mute"),
        new(DeckAction.Media, "재생·일시정지", "play"), new(DeckAction.Project, "프로젝트 런처", "bolt")
    ];

    private static readonly ActionChoice[] LaunchActions = Actions.Where(choice => DeckTarget.CanOpen(choice.Value)).ToArray();

    private static readonly IconChoice[] Icons =
    [
        new("folder", "폴더", "M3,6 H10 L12,8 H20 V19 H3 Z M3,10 H20"),
        new("file", "문서", "M6,3 H14 L19,8 V21 H6 Z M14,3 V8 H19 M9,13 H16 M9,17 H16"),
        new("app", "앱", DayBoxIcons.Code),
        new("link", "웹", "M22,12 A10,10 0 1 0 2,12 A10,10 0 1 0 22,12 M2,12 H22 M12,2 C18,7 18,17 12,22 C6,17 6,7 12,2"),
        new("volume", "볼륨", "M3,9 H7 L12,5 V19 L7,15 H3 Z M15,9 Q18,12 15,15 M18,6 Q24,12 18,18"),
        new("mute", "음소거", "M3,9 H7 L12,5 V19 L7,15 H3 Z M16,9 L21,15 M21,9 L16,15"),
        new("play", "재생", "M6,4 L19,12 L6,20 Z"),
        new("star", "즐겨찾기", "M12,3 L15,9 L22,10 L17,15 L18,22 L12,18 L6,22 L7,15 L2,10 L9,9 Z"),
        new("bolt", "실행", "M13 2L4 14h7l-1 8 10-12h-7z"),
        new("terminal", "터미널", "M3,4 H21 V20 H3 Z M7,8 L11,12 L7,16 M13,16 H17"),
        new("editor", "코드 편집기", "M4,4 H20 V20 H4 Z M8.5,9 L6,12 L8.5,15 M15.5,9 L18,12 L15.5,15 M13,8 L11,16"),
        new("headphones", "헤드폰", "M4,13 V11 A8,8 0 0 1 20,11 V13 M4,13 H8 V19 H4 Z M16,13 H20 V19 H16 Z"),
        new("metrics", "성능", "M4,5 V20 H21 M8,17 V13 M12,17 V8 M16,17 V11 M20,17 V6"),
        new("calculator", "계산기", "M7,3 H17 A2,2 0 0 1 19,5 V19 A2,2 0 0 1 17,21 H7 A2,2 0 0 1 5,19 V5 A2,2 0 0 1 7,3 Z M8,7 H16 M8,12 H9 M15,12 H16 M8,16 H9 M15,16 H16"),
        new("notepad", "메모장", "M7,5 H19 V21 H7 Z M4,8 H9 M4,13 H9 M4,18 H9 M12,9 H16 M12,13 H16 M12,17 H15"),
        new("calendar", "달력", "M5,5 H19 A2,2 0 0 1 21,7 V19 A2,2 0 0 1 19,21 H5 A2,2 0 0 1 3,19 V7 A2,2 0 0 1 5,5 Z M7,3 V7 M17,3 V7 M3,10 H21 M8,14 H10 M14,14 H16 M8,17 H10"),
        new("checklist", "체크리스트", "M4,7 L6,9 L9,5 M12,7 H20 M4,13 L6,15 L9,11 M12,13 H20 M4,19 L6,21 L9,17 M12,19 H20"),
        new("camera", "카메라·캡처", "M4,7 H8 L10,4 H14 L16,7 H20 A1,1 0 0 1 21,8 V19 A1,1 0 0 1 20,20 H4 A1,1 0 0 1 3,19 V8 A1,1 0 0 1 4,7 Z M15,13 A3,3 0 1 1 9,13 A3,3 0 1 1 15,13 Z"),
        new("mail", "메일", "M5,5 H19 A2,2 0 0 1 21,7 V17 A2,2 0 0 1 19,19 H5 A2,2 0 0 1 3,17 V7 A2,2 0 0 1 5,5 Z M4,8 L12,14 L20,8"),
        new("mic", "마이크", "M12,3 A3,3 0 0 1 15,6 V12 A3,3 0 0 1 9,12 V6 A3,3 0 0 1 12,3 Z M5,11 V12 A7,7 0 0 0 19,12 V11 M12,19 V22 M9,22 H15"),
        new("monitor", "모니터", "M5,4 H19 A2,2 0 0 1 21,6 V15 A2,2 0 0 1 19,17 H5 A2,2 0 0 1 3,15 V6 A2,2 0 0 1 5,4 Z M12,17 V21 M9,21 H15")
    ];
    private static readonly ColorChoice[] Colors =
    [
        new("#BFA9FF", "라벤더"), new("#9EDCF5", "하늘"), new("#B8F2D4", "민트"),
        new("#FFD9AE", "살구"), new("#FFBDCB", "로즈"), new("#CBD0DB", "실버"),
        new("#8FAEFB", "블루"), new("#DBC67D", "골드")
    ];

    private static readonly WindowsTool[] WindowsTools =
    [
        new("메모장", Path.Combine(Environment.SystemDirectory, "notepad.exe"), "notepad"),
        new("계산기", Path.Combine(Environment.SystemDirectory, "calc.exe"), "calculator"),
        new("작업 관리자", Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"), "metrics")
    ];

    internal static string ActionName(DeckAction action) => Actions.FirstOrDefault(option => option.Value == action)?.Label ?? "지원되지 않음";
    internal static FrameworkElement PickerGlyph(string key, double size) => Glyph(Icons.First(option => option.Value == key), size);

    internal static FrameworkElement Icon(DeckEntry entry, int size, bool tile = false)
    {
        var option = Icons.FirstOrDefault(icon => icon.Value == entry.Icon) ?? Icons.First(icon => icon.Value == "app");
        var border = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8) };
        if (!tile) border.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
        if (DeckIconImage.Read(entry.Icon) is { } image)
        {
            border.Child = new Image { Source = image, Margin = new Thickness(3), Stretch = Stretch.Uniform };
            return border;
        }
        var glyph = Glyph(option, size * (tile ? .72 : .52));
        glyph.Stroke = TileTint(entry.Color, "TextBrush", tile ? .30 : .12);
        border.Child = glyph;
        return border;
    }

    internal static SolidColorBrush TileTint(string color, string themeKey, double weight)
    {
        var accent = ((SolidColorBrush)ProductPanel.BrushFrom(color)).Color;
        var surface = ((SolidColorBrush)App.ThemeBrush(themeKey)).Color;
        var brush = new SolidColorBrush(Color.FromRgb(Blend(surface.R, accent.R), Blend(surface.G, accent.G), Blend(surface.B, accent.B)));
        brush.Freeze();
        return brush;

        byte Blend(byte background, byte foreground) => (byte)Math.Round(background + (foreground - background) * weight);
    }

    internal static Brush TileFill(string color)
    {
        var tint = TileTint(color, "CardBrush", .22).Color;
        var card = ((SolidColorBrush)App.ThemeBrush("CardBrush")).Color;
        var fill = new LinearGradientBrush(tint, card, new Point(.2, 0), new Point(.77, .9));
        fill.Freeze();
        return fill;
    }

    private static System.Windows.Shapes.Path Glyph(IconChoice option, double size)
    {
        var path = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(option.Geometry), StrokeThickness = 1.8,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            Stretch = Stretch.Uniform, Width = size, Height = size,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextBrush");
        return path;
    }

    internal static DeckEntry? Edit(DeckEntry? entry)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var scroll = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var (window, error) = CalendarDialogs.CreateWindow(entry is null ? "실행 버튼 추가" : "실행 버튼 편집", scroll, 630, null);
        window.MaxHeight = SystemParameters.WorkArea.Height;
        var name = CalendarDialogs.Input(entry?.Name ?? "");
        name.MaxLength = 64;
        var action = Select(Actions, nameof(ActionChoice.Label), nameof(ActionChoice.Value), entry?.Action ?? DeckAction.App);
        var defaultIcon = Actions.First(choice => choice.Value == (entry?.Action ?? DeckAction.App)).Icon;
        var selectedIcon = entry?.Icon ?? DeckIconImage.Automatic;
        var followsActionDefault = entry is null || entry.Icon == defaultIcon || DeckIconImage.IsAutomatic(entry.Icon);
        var iconRequest = 0;
        var readingIcon = false;
        Button? saveButton = null;
        var selectedColor = entry?.Color ?? Colors[0].Value;
        var iconButtons = new Dictionary<string, Button>();
        var colorButtons = new Dictionary<string, Button>();
        var automaticButton = new Button
        {
            Content = "프로그램 아이콘 자동", HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(10, 5, 10, 5)
        };
        AutomationProperties.SetName(automaticButton, "프로그램 아이콘 자동");
        var iconStatus = new TextBlock { Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        iconStatus.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var preview = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var previewBox = new Border { Child = preview, MinHeight = 118, VerticalAlignment = VerticalAlignment.Center };
        var favorite = new CheckBox { Content = "홈 즐겨찾기에 표시", Margin = new Thickness(0, 10, 0, 5), IsChecked = entry?.Favorite ?? false };
        Add("버튼 이름", name);
        var directTool = new WindowsTool("직접 지정", "", "app");
        var available = WindowsTools.Where(tool => File.Exists(tool.Executable)).Prepend(directTool);
        if (FindWindowsTerminal() is { } terminal)
            available = available.Append(new WindowsTool("Windows Terminal", terminal, "terminal"));
        var tools = available.ToArray();
        var preset = Select(tools, nameof(WindowsTool.Label), nameof(WindowsTool.Executable),
            tools.FirstOrDefault(tool => entry?.Action == DeckAction.App && string.Equals(entry.Target, tool.Executable, StringComparison.OrdinalIgnoreCase))?.Executable ?? "");
        var selectors = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        selectors.ColumnDefinitions.Add(new ColumnDefinition());
        selectors.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        selectors.ColumnDefinitions.Add(new ColumnDefinition());
        var actionField = new StackPanel();
        var presetField = new StackPanel();
        CalendarDialogs.AddField(actionField, "동작", action);
        CalendarDialogs.AddField(presetField, "Windows 기본 도구", preset);
        Grid.SetColumn(presetField, 2);
        selectors.Children.Add(actionField);
        selectors.Children.Add(presetField);
        form.Children.Add(selectors);

        var currentAction = (DeckAction)action.SelectedValue;
        var target = CalendarDialogs.Input(entry?.Target ?? "");
        AutomationProperties.SetName(target, "대상");
        var (targetInput, browse) = TargetInput(window, target, () => currentAction);
        var targetLabel = new TextBlock { Margin = new Thickness(0, 2, 0, 3) };
        var targetRow = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        targetRow.Children.Add(targetLabel);
        targetRow.Children.Add(targetInput);
        form.Children.Add(targetRow);
        var targets = (entry?.LaunchTargets ?? []).ToList();
        var projectRow = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var addTarget = ProjectTargets(window, projectRow, targets);
        form.Children.Add(projectRow);
        var drafts = new Dictionary<DeckAction, string>();
        RefreshTarget();
        action.SelectionChanged += (_, _) =>
        {
            drafts[currentAction] = target.Text;
            var next = (DeckAction)action.SelectedValue;
            if (followsActionDefault)
                selectedIcon = next == DeckAction.App ? DeckIconImage.Automatic : Actions.First(choice => choice.Value == next).Icon;
            currentAction = next;
            var destination = drafts.TryGetValue(currentAction, out var draft) ? draft : currentAction == DeckAction.Volume ? "10" : "";
            error.Text = "";
            if (currentAction != DeckAction.App) preset.SelectedItem = directTool;
            RefreshTarget();
            if (target.Text != destination) target.Text = destination;
            else ReadProgramIcon();
        };
        var applyingPreset = false;
        preset.SelectionChanged += (_, _) =>
        {
            if (preset.SelectedItem is not WindowsTool { Executable.Length: > 0 } tool) return;
            applyingPreset = true;
            action.SelectedValue = DeckAction.App;
            name.Text = tool.Label;
            target.Text = tool.Executable;
            applyingPreset = false;
            error.Text = "";
        };
        target.TextChanged += (_, _) =>
        {
            if (!applyingPreset && preset.SelectedItem is WindowsTool { Executable.Length: > 0 } tool &&
                !string.Equals(tool.Executable, target.Text, StringComparison.OrdinalIgnoreCase))
                preset.SelectedItem = directTool;
            if (DeckIconImage.IsAutomatic(selectedIcon)) ReadProgramIcon();
        };

        var appearance = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        appearance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(3, GridUnitType.Star) });
        appearance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        appearance.ColumnDefinitions.Add(new ColumnDefinition());
        var iconField = new StackPanel();
        var iconGrid = new WrapPanel();
        automaticButton.Click += (_, _) =>
        {
            followsActionDefault = true;
            selectedIcon = DeckIconImage.Automatic;
            ReadProgramIcon();
        };
        iconField.Children.Add(automaticButton);
        iconField.Children.Add(iconStatus);
        CalendarDialogs.AddField(iconField, "DayBox 기본 아이콘", iconGrid);
        foreach (var option in Icons)
        {
            var button = AppearanceButton(option.Label, Glyph(option, 18), () => ChooseIcon(option.Value));
            iconButtons.Add(option.Value, button);
            iconGrid.Children.Add(button);
        }
        var chooseImage = CalendarDialogs.DialogButton("이미지 선택", () =>
        {
            var file = DayBoxFilePicker.Pick("버튼 아이콘 이미지 선택", DayBoxFilePicker.Mode.OpenFile, window,
                extensions: [".png", ".jpg", ".jpeg", ".ico", ".bmp", ".gif", ".tif", ".tiff"]);
            if (file is null) return;
            try { ChooseIcon(DeckIconImage.Import(file)); }
            catch (Exception ex) when (DeckIconImage.IsImageError(ex))
            {
                error.Text = ex is FormatException ? ex.Message : "이미지를 읽을 수 없습니다. 지원되는 이미지 파일을 선택하세요.";
                return;
            }
            error.Text = "";
        });
        var imageControls = new StackPanel { Orientation = Orientation.Horizontal };
        imageControls.Children.Add(chooseImage);
        imageControls.Children.Add(CalendarDialogs.DialogButton("이미지 지우기", () =>
            ChooseIcon(Actions.First(choice => choice.Value == currentAction).Icon)));
        iconField.Children.Add(imageControls);
        var colorGrid = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) };
        CalendarDialogs.AddField(iconField, "타일 색상", colorGrid);
        foreach (var option in Colors)
        {
            var swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Background = ProductPanel.BrushFrom(option.Value) };
            var button = AppearanceButton(option.Label, swatch, () => { selectedColor = option.Value; RefreshAppearance(); });
            colorButtons.Add(option.Value, button);
            colorGrid.Children.Add(button);
        }
        var customColor = new DayBoxColorField(selectedColor, "AccentBrush") { Width = 36, Height = 36 };
        AutomationProperties.SetName(customColor, "사용자 지정 색");
        customColor.ColorChanged += (_, _) => { selectedColor = customColor.Value!; RefreshAppearance(); };
        colorGrid.Children.Add(customColor);
        previewBox.SetResourceReference(FrameworkElement.StyleProperty, "PanelCard");
        var previewColumn = new StackPanel();
        CalendarDialogs.AddField(previewColumn, "버튼 미리보기", previewBox);
        Grid.SetColumn(previewColumn, 2);
        appearance.Children.Add(iconField);
        appearance.Children.Add(previewColumn);
        form.Children.Add(appearance);
        form.Children.Add(favorite);
        form.Children.Add(error);
        name.TextChanged += (_, _) => RefreshAppearance();
        RefreshAppearance();

        DeckEntry? result = null;
        var actions = CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            var title = name.Text.Trim();
            var destination = targetRow.Visibility == Visibility.Visible ? target.Text.Trim() : "";
            var invalid = title.Length == 0 ? "버튼 이름을 입력하세요." : DeckRunner.ValidateTarget(currentAction, destination);
            if (invalid is not null) { error.Text = invalid; Keyboard.Focus(title.Length == 0 ? name : target); return; }
            if (currentAction == DeckAction.Project && targets.Count < 2)
            {
                error.Text = "프로젝트 런처에 대상을 두 개 이상 추가하세요.";
                Keyboard.Focus(addTarget);
                return;
            }
            result = new DeckEntry(entry?.Id ?? 0, title, currentAction, destination, selectedIcon,
                selectedColor, favorite.IsChecked == true, currentAction == DeckAction.Project ? targets.ToArray() : null);
            window.DialogResult = true;
        });
        saveButton = (Button)actions.Children[1];
        window.Closed += (_, _) => iconRequest++;
        FocusManager.SetFocusedElement(window, name);
        window.ContentRendered += (_, _) => { window.Activate(); Keyboard.Focus(name); };
        return window.ShowDialog() == true ? result : null;

        void ChooseIcon(string icon)
        {
            iconRequest++;
            readingIcon = false;
            followsActionDefault = false;
            selectedIcon = icon;
            RefreshAppearance();
        }

        async void ReadProgramIcon()
        {
            var request = ++iconRequest;
            var destination = target.Text.Trim();
            var automatic = currentAction == DeckAction.App && DeckIconImage.IsAutomatic(selectedIcon);
            if (automatic) selectedIcon = DeckIconImage.Automatic;
            readingIcon = automatic && DeckRunner.ValidateTarget(DeckAction.App, destination) is null;
            RefreshAppearance();
            if (!readingIcon) return;

            await Task.Delay(200);
            if (request != iconRequest) return;

            string icon;
            try
            {
                icon = await Task.Run(() => DeckIconImage.FromProgram(destination)).WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch (TimeoutException) { icon = DeckIconImage.Automatic; }
            if (request != iconRequest) return;
            selectedIcon = icon;
            readingIcon = false;
            RefreshAppearance();
        }

        void RefreshAppearance()
        {
            var automatic = DeckIconImage.IsAutomatic(selectedIcon);
            automaticButton.Visibility = currentAction == DeckAction.App ? Visibility.Visible : Visibility.Collapsed;
            Highlight(automaticButton, automatic);
            iconStatus.Visibility = automatic ? Visibility.Visible : Visibility.Collapsed;
            iconStatus.Text = readingIcon ? "프로그램 아이콘을 불러오는 중…" :
                selectedIcon != DeckIconImage.Automatic ? "프로그램 아이콘 적용 중" :
                target.Text.Trim().Length == 0 ? "프로그램을 선택하면 아이콘을 표시합니다." :
                "프로그램 아이콘이 없어 DayBox 기본 앱 아이콘을 표시합니다.";
            if (saveButton is not null) saveButton.IsEnabled = !readingIcon;
            foreach (var (key, button) in iconButtons) Highlight(button, key == selectedIcon);
            foreach (var (key, button) in colorButtons) Highlight(button, string.Equals(key, selectedColor, StringComparison.OrdinalIgnoreCase));
            preview.Children.Clear();
            previewBox.Background = TileFill(selectedColor);
            previewBox.BorderBrush = TileTint(selectedColor, "OutlineBrush", .30);
            var sample = new DeckEntry(0, name.Text.Trim(), currentAction, "", selectedIcon, selectedColor, false);
            preview.Children.Add(Icon(sample, 37, tile: true));
            preview.Children.Add(new TextBlock { Text = sample.Name.Length == 0 ? "버튼 이름" : sample.Name, FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 7, 0, 3), TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap });
            preview.Children.Add(new TextBlock { Text = ActionName(currentAction), TextAlignment = TextAlignment.Center });
        }

        static void Highlight(Button button, bool active)
        {
            button.SetResourceReference(Control.BorderBrushProperty, active ? "FocusBrush" : "OutlineBrush");
            button.SetResourceReference(Control.BackgroundProperty, active ? "SelectionBrush" : "CardBrush");
        }

        static Button AppearanceButton(string label, FrameworkElement image, Action choose)
        {
            var button = CalendarDialogs.DialogButton(label, choose);
            button.Content = image;
            button.MinWidth = 36;
            button.Height = 36;
            button.Padding = new Thickness(0);
            button.Margin = new Thickness(0, 0, 5, 5);
            button.ToolTip = label;
            AutomationProperties.SetName(button, label);
            return button;
        }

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

    private static Button ProjectTargets(Window owner, Panel form, List<DeckTarget> targets)
    {
        var list = new ListBox { Height = 185 };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        CalendarDialogs.AddField(form, "실행 순서", list);
        var actions = new WrapPanel();
        var add = CalendarDialogs.DialogButton("대상 추가", () =>
        {
            if (EditProjectTarget(owner, null) is not { } added) return;
            targets.Add(added);
            Refresh(targets.Count - 1);
        });
        DayBoxIcons.SetButtonLabel(add, "대상 추가", DayBoxIcons.Plus);
        actions.Children.Add(add);
        var edit = CalendarDialogs.DialogButton("대상 편집", () =>
        {
            var index = list.SelectedIndex;
            if (index < 0 || EditProjectTarget(owner, targets[index]) is not { } changed) return;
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
        Refresh(targets.Count == 0 ? -1 : 0);
        UpdateButtons();
        return add;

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
                if (DayBoxFilePicker.Pick("폴더 선택", DayBoxFilePicker.Mode.OpenFolder, window, target.Text) is { } folder) target.Text = folder;
            }
            else
            {
                var extensions = action == DeckAction.App ? new[] { ".exe", ".lnk" } : Array.Empty<string>();
                if (DayBoxFilePicker.Pick("파일 선택", DayBoxFilePicker.Mode.OpenFile, window, target.Text, extensions: extensions) is { } file) target.Text = file;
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
        var picker = new ComboBox { ItemsSource = items, SelectedValuePath = value,
            SelectedValue = selected, ItemContainerStyle = itemStyle };
        picker.SetResourceReference(ItemsControl.ItemTemplateProperty, "IconChoice");
        return picker;
    }
}
