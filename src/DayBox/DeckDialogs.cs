using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DayBox;

internal static class DeckDialogs
{
    private sealed record ActionChoice(DeckAction Value, string Label, string Icon)
    {
        public string IconGeometry => Icons.First(option => option.Value == Icon).Geometry;
    }
    private sealed record IconChoice(string Value, string Label, string Geometry);
    private sealed record ColorChoice(string Value, string Label);
    private sealed record WindowsTool(string Label, string Executable, string Icon, string? Description = null,
        string? PackageId = null, string? SearchTerms = null)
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
        new("#BFA9FF", "라벤더"), new("#9EDCF5", "하늘"), new("#B8F2D4", "민트"), new("#73C5BD", "청록"), new("#FFD9AE", "살구"),
        new("#FFBDCB", "로즈"), new("#CBD0DB", "실버"), new("#8FAEFB", "블루"), new("#DBC67D", "골드"), new("#EE9E87", "코랄")
    ];

    private static readonly WindowsTool[] WindowsTools =
    [
        new("메모장", Path.Combine(Environment.SystemDirectory, "notepad.exe"), "notepad", PackageId: "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"),
        new("계산기", Path.Combine(Environment.SystemDirectory, "calc.exe"), "calculator", PackageId: "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
        new("작업 관리자", Path.Combine(Environment.SystemDirectory, "Taskmgr.exe"), "metrics")
    ];
    private static readonly WindowsTool ControlPanelTool =
        new("제어판", Path.Combine(Environment.SystemDirectory, "control.exe"), "monitor", "Windows 제어판", SearchTerms: "control panel");

    internal static string ActionName(DeckAction action) => Actions.FirstOrDefault(option => option.Value == action)?.Label ?? "지원되지 않음";
    internal static FrameworkElement PickerGlyph(string key, double size) => Glyph(Icons.First(option => option.Value == key), size);

    internal static FrameworkElement Icon(DeckEntry entry, int size, bool tile = false)
    {
        var terminal = entry.Action == DeckAction.App && DeckIconImage.IsAutomatic(entry.Icon) && DeckIconImage.IsWindowsTerminalAlias(entry.Target);
        var imageKey = terminal ? DeckIconImage.FromProgram(entry.Target) : entry.Icon;
        var fallback = terminal ? "terminal" : "app";
        var option = Icons.FirstOrDefault(icon => icon.Value == imageKey) ?? Icons.First(icon => icon.Value == fallback);
        var border = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8) };
        if (!tile) border.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
        if (DeckIconImage.Read(imageKey) is { } image)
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
        var (window, error) = CalendarDialogs.CreateWindow(entry is null ? "버튼 추가" : "버튼 편집", scroll, 620, null);
        window.MaxHeight = SystemParameters.WorkArea.Height;
        var name = CalendarDialogs.Input(entry?.Name ?? "");
        name.MaxLength = 64;
        var actionChoices = Actions.Where(choice => DeckTarget.CanOpen(choice.Value) || choice.Value == DeckAction.Project || choice.Value == entry?.Action).ToArray();
        var action = Select(actionChoices, nameof(ActionChoice.Label), nameof(ActionChoice.Value), entry?.Action ?? DeckAction.App);
        var defaultIcon = Actions.First(choice => choice.Value == (entry?.Action ?? DeckAction.App)).Icon;
        var selectedIcon = entry?.Icon ?? DeckIconImage.Automatic;
        var followsActionDefault = entry is null || entry.Icon == defaultIcon || DeckIconImage.IsAutomatic(entry.Icon);
        var iconRequest = 0;
        var readingIcon = false;
        Button? saveButton = null;
        var selectedColor = entry?.Color ?? Colors[0].Value;
        var customColor = new DayBoxColorField(selectedColor, "AccentBrush") { Width = 36 };
        var hex = CalendarDialogs.Input(selectedColor, 34);
        hex.Margin = new Thickness(5, 0, 0, 0);
        var syncingColor = false;
        var iconButtons = new Dictionary<string, Button>();
        var colorButtons = new Dictionary<string, Button>();
        var automaticButton = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(10, 5, 10, 5)
        };
        DayBoxIcons.SetButtonLabel(automaticButton, "프로그램 아이콘 자동", DayBoxIcons.Code);
        var iconStatus = new TextBlock { Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        iconStatus.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var preview = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var previewBox = new Border { Child = preview, MinHeight = 103 };
        var favorite = new CheckBox { Content = "홈 즐겨찾기", Margin = new Thickness(0, 10, 0, 5), IsChecked = entry?.Favorite ?? false };
        Add("동작", action);

        var currentAction = (DeckAction)action.SelectedValue;
        var target = CalendarDialogs.Input(entry?.Target ?? "");
        AutomationProperties.SetName(target, "대상");
        string? suggestedName = null;
        string? selectedAppName = entry?.Action == DeckAction.App
            ? DeckWindowsSettings.Find(entry.Target)?.Label ??
                (entry.Target.Equals(ControlPanelTool.Executable, StringComparison.OrdinalIgnoreCase) ? ControlPanelTool.Label :
                    DeckTarget.TryInstalledApp(entry.Target, out _) ? entry.Name : null)
            : null;
        var selectedName = new TextBlock { FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
        var selectedPath = new TextBlock { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
        var browse = CalendarDialogs.DialogButton("앱 선택", () =>
        {
            if (currentAction == DeckAction.App)
            {
                if (PickInstalledApp(window, target.Text) is not { } picked) return;
                selectedAppName = picked.Label;
                SuggestName(picked.Label);
                target.Text = picked.Executable;
                RefreshTargetDisplay();
            }
            else if (PickLaunchTarget(window, currentAction, target.Text) is { } path) target.Text = path;
        });
        browse.Margin = new Thickness(0, 0, 10, 0);
        browse.VerticalAlignment = VerticalAlignment.Center;
        selectedPath.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var selectionText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        selectionText.Children.Add(selectedName);
        selectionText.Children.Add(selectedPath);
        var summary = new DockPanel();
        DockPanel.SetDock(browse, Dock.Left);
        summary.Children.Add(browse);
        summary.Children.Add(selectionText);
        var targetHelp = new TextBlock { Margin = new Thickness(0, 6, 0, 0), FontSize = 11, TextWrapping = TextWrapping.Wrap };
        targetHelp.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var selection = new StackPanel();
        selection.Children.Add(summary);
        selection.Children.Add(targetHelp);
        var targetCard = SectionCard(selection, raised: true);
        var targetLabel = new TextBlock { Margin = new Thickness(0, 2, 0, 3) };
        var targetRow = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        targetRow.Children.Add(targetCard);
        targetRow.Children.Add(targetLabel);
        targetRow.Children.Add(target);
        form.Children.Add(targetRow);
        Add("버튼 이름", name);
        var targets = (entry?.LaunchTargets ?? []).ToList();
        var projectRow = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var addTarget = ProjectTargets(window, projectRow, targets);
        form.Children.Add(projectRow);
        var drafts = new Dictionary<DeckAction, (string Target, string? Name, string? AppName)>();
        RefreshTarget();
        action.SelectionChanged += (_, _) =>
        {
            drafts[currentAction] = (target.Text, suggestedName, selectedAppName);
            var next = (DeckAction)action.SelectedValue;
            if (followsActionDefault)
                selectedIcon = next == DeckAction.App ? DeckIconImage.Automatic : Actions.First(choice => choice.Value == next).Icon;
            currentAction = next;
            var (destination, suggestion, appName) = drafts.TryGetValue(currentAction, out var draft) ? draft :
                (currentAction == DeckAction.Volume ? "10" : "", null, null);
            if (string.IsNullOrWhiteSpace(name.Text) || name.Text == suggestedName) name.Text = suggestion ?? "";
            suggestedName = suggestion;
            selectedAppName = appName;
            error.Text = "";
            RefreshTarget();
            if (target.Text != destination) target.Text = destination;
            else ReadProgramIcon();
        };
        target.TextChanged += (_, _) =>
        {
            error.Text = "";
            if (currentAction is DeckAction.File or DeckAction.Folder && Path.IsPathFullyQualified(target.Text))
                SuggestName(Path.GetFileName(Path.TrimEndingDirectorySeparator(target.Text)));
            RefreshTargetDisplay();
            if (DeckIconImage.IsAutomatic(selectedIcon)) ReadProgramIcon();
        };

        var appearance = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        appearance.ColumnDefinitions.Add(new ColumnDefinition());
        appearance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        appearance.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(154) });
        appearance.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        appearance.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var iconField = new DockPanel();
        var iconGrid = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) };
        AutomationProperties.SetName(iconGrid, "기본 아이콘 목록");
        automaticButton.Click += (_, _) =>
        {
            followsActionDefault = true;
            selectedIcon = DeckIconImage.Automatic;
            ReadProgramIcon();
        };
        DockPanel.SetDock(automaticButton, Dock.Top);
        DockPanel.SetDock(iconStatus, Dock.Top);
        iconField.Children.Add(automaticButton);
        iconField.Children.Add(iconStatus);
        foreach (var option in Icons.Where(option => option.Value != "checklist"))
        {
            var button = AppearanceButton(option.Label, Glyph(option, 18), () => ChooseIcon(option.Value));
            button.MinWidth = button.Width = button.Height = 32;
            button.Margin = new Thickness(0, 0, 5, 9);
            iconButtons.Add(option.Value, button);
            iconGrid.Children.Add(button);
        }
        var chooseImage = CalendarDialogs.DialogButton("이미지 선택", () =>
        {
            var file = PickFile(window, "버튼 아이콘 이미지 선택", "이미지 파일|*.png;*.jpg;*.jpeg;*.ico;*.bmp;*.gif;*.tif;*.tiff");
            if (file is null) return;
            try { ChooseIcon(DeckIconImage.Import(file)); }
            catch (Exception ex) when (DeckIconImage.IsImageError(ex))
            {
                error.Text = ex is FormatException ? ex.Message : "이미지를 읽을 수 없습니다. 지원되는 이미지 파일을 선택하세요.";
                return;
            }
            error.Text = "";
        });
        var imageControls = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        imageControls.Children.Add(chooseImage);
        var clearImage = CalendarDialogs.DialogButton("이미지 지우기", () =>
            ChooseIcon(Actions.First(choice => choice.Value == currentAction).Icon));
        DayBoxIcons.SetButtonLabel(clearImage, "이미지 지우기", DayBoxIcons.Close);
        imageControls.Children.Add(clearImage);
        DockPanel.SetDock(imageControls, Dock.Bottom);
        iconField.Children.Add(imageControls);
        iconField.Children.Add(iconGrid);
        var colorGrid = new UniformGrid { Columns = 5, Width = 130, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 5) };
        AutomationProperties.SetName(colorGrid, "타일 색상 표");
        foreach (var option in Colors)
        {
            var swatch = new Border { Width = 19, Height = 19, CornerRadius = new CornerRadius(4), Background = ProductPanel.BrushFrom(option.Value) };
            var button = AppearanceButton(option.Label, swatch, () => SetTileColor(option.Value, updateText: true));
            button.MinWidth = button.MinHeight = button.Width = button.Height = 22;
            button.Margin = new Thickness(0, 0, 0, 4);
            colorButtons.Add(option.Value, button);
            colorGrid.Children.Add(button);
        }
        AutomationProperties.SetName(customColor, "사용자 지정 색상");
        var customColorRow = new DockPanel();
        DockPanel.SetDock(customColor, Dock.Left);
        customColorRow.Children.Add(customColor);
        customColorRow.Children.Add(hex);
        customColor.ColorChanged += (_, _) =>
        {
            if (!syncingColor && customColor.Value is { } code) SetTileColor(code, updateText: true);
        };
        hex.TextChanged += (_, _) =>
        {
            if (!syncingColor && DayBoxColorField.NormalizeCode(hex.Text) is { } code) SetTileColor(code, updateText: false);
        };
        var colorField = new StackPanel();
        colorField.Children.Add(colorGrid);
        CalendarDialogs.AddField(colorField, "사용자 지정 색상", customColorRow);
        AutomationProperties.SetName(hex, "사용자 지정 색상 코드");
        previewBox.SetResourceReference(FrameworkElement.StyleProperty, "PanelCard");
        var previewColumn = new StackPanel();
        var previewCard = Section("버튼 미리보기", previewBox, raised: true);
        previewCard.Margin = new Thickness(0, 0, 0, 9);
        previewColumn.Children.Add(previewCard);
        previewColumn.Children.Add(Section("타일 색상", colorField));
        Grid.SetColumn(previewColumn, 2);
        var icons = Section("아이콘", iconField);
        appearance.Children.Add(icons);
        appearance.Children.Add(previewColumn);
        appearance.SizeChanged += (_, args) =>
        {
            if (!args.WidthChanged) return;
            var stacked = args.NewSize.Width < 555;
            appearance.ColumnDefinitions[1].Width = new GridLength(stacked ? 0 : 12);
            appearance.ColumnDefinitions[2].Width = new GridLength(stacked ? 0 : 154);
            Grid.SetColumn(previewColumn, stacked ? 0 : 2);
            Grid.SetRow(previewColumn, stacked ? 1 : 0);
            previewColumn.Margin = new Thickness(0, stacked ? 9 : 0, 0, 0);
        };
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
            if (invalid is not null) { error.Text = invalid; Keyboard.Focus(title.Length == 0 ? name : DeckRunner.HasPath(currentAction) ? browse : target); return; }
            if (DayBoxColorField.NormalizeCode(hex.Text) is not { } tileColor)
            {
                error.Text = DayBoxColorField.InvalidCodeMessage;
                Keyboard.Focus(hex);
                return;
            }
            if (currentAction == DeckAction.Project && targets.Count < 2)
            {
                error.Text = "프로젝트 런처에 대상을 두 개 이상 추가하세요.";
                Keyboard.Focus(addTarget);
                return;
            }
            result = new DeckEntry(entry?.Id ?? 0, title, currentAction, destination, selectedIcon,
                tileColor, favorite.IsChecked == true, currentAction == DeckAction.Project ? targets.ToArray() : null);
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

        void SetTileColor(string code, bool updateText)
        {
            selectedColor = code;
            syncingColor = true;
            if (customColor.Value != code) customColor.Value = code;
            if (updateText) hex.Text = code;
            syncingColor = false;
            if (error.Text == DayBoxColorField.InvalidCodeMessage) error.Text = "";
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
            var sample = new DeckEntry(0, name.Text.Trim(), currentAction, target.Text.Trim(), selectedIcon, selectedColor, false);
            preview.Children.Add(Icon(sample, 31, tile: true));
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
                DeckAction.Url => "웹 주소",
                DeckAction.Volume => "볼륨 변화량 (예: 10 또는 -10)",
                _ => "대상 경로"
            };
            var (label, glyph, help) = currentAction switch
            {
                DeckAction.App => ("앱 선택", DayBoxIcons.Code, ""),
                DeckAction.Folder => ("폴더 선택", Icons[0].Geometry, "선택한 폴더를 파일 탐색기에서 엽니다."),
                _ => ("파일 선택", Icons[1].Geometry, "문서나 사진 같은 파일을 연결된 앱에서 엽니다.")
            };
            DayBoxIcons.SetButtonLabel(browse, label, glyph);
            targetHelp.Text = help;
            targetHelp.Visibility = help.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            summary.HorizontalAlignment = currentAction == DeckAction.App ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            var path = DeckRunner.HasPath(currentAction);
            targetCard.Visibility = path ? Visibility.Visible : Visibility.Collapsed;
            target.Visibility = targetLabel.Visibility = path ? Visibility.Collapsed : Visibility.Visible;
            RefreshTargetDisplay();
            targetRow.Visibility = currentAction is DeckAction.Mute or DeckAction.Media or DeckAction.Project
                ? Visibility.Collapsed : Visibility.Visible;
            projectRow.Visibility = currentAction == DeckAction.Project ? Visibility.Visible : Visibility.Collapsed;
        }

        void SuggestName(string suggestion)
        {
            if (suggestion.Length > 0 && (string.IsNullOrWhiteSpace(name.Text) || name.Text == suggestedName))
                name.Text = suggestedName = suggestion;
        }

        void RefreshTargetDisplay()
        {
            var path = target.Text.Trim();
            var packaged = DeckTarget.TryInstalledApp(path, out _);
            var leaf = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            selectedName.Text = path.Length == 0 ? "선택한 대상 없음" :
                currentAction == DeckAction.App && selectedAppName is { Length: > 0 } appName ? appName :
                leaf.Length == 0 ? path : leaf;
            selectedPath.Text = packaged ? "Windows 앱" : path;
            selectedPath.ToolTip = selectedPath.Text;
            selectedPath.Visibility = path.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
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

    private static Border Section(string title, FrameworkElement content, bool raised = false)
    {
        var heading = new TextBlock { Text = title, FontWeight = FontWeights.Bold, FontSize = 12, Margin = new Thickness(0, 0, 0, 7) };
        heading.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var body = new DockPanel();
        DockPanel.SetDock(heading, Dock.Top);
        body.Children.Add(heading);
        body.Children.Add(content);
        return SectionCard(body, raised);
    }

    private static Border SectionCard(FrameworkElement content, bool raised)
    {
        var card = new Border { Child = content, Padding = new Thickness(9), CornerRadius = new CornerRadius(10) };
        card.SetResourceReference(FrameworkElement.StyleProperty, "PanelCard");
        card.SetResourceReference(Border.BackgroundProperty, raised ? "RaisedBrush" : "PanelBrush");
        return card;
    }

    private static (DockPanel Input, Button Browse) TargetInput(Window window, TextBox target, Func<DeckAction> currentAction)
    {
        var browse = CalendarDialogs.DialogButton("찾아보기", () =>
        {
            if (PickLaunchTarget(window, currentAction(), target.Text) is { } path) target.Text = path;
        });
        browse.Margin = new Thickness(6, 0, 0, 0);
        var input = new DockPanel();
        DockPanel.SetDock(browse, Dock.Right);
        input.Children.Add(browse);
        input.Children.Add(target);
        return (input, browse);
    }

    private static string? PickLaunchTarget(Window owner, DeckAction action, string initial)
    {
        if (action == DeckAction.Folder)
        {
            var dialog = new OpenFolderDialog { Title = "폴더 선택", InitialDirectory = Directory.Exists(initial) ? initial : "" };
            return dialog.ShowDialog(owner) == true ? dialog.FolderName : null;
        }
        return action == DeckAction.App
            ? PickFile(owner, "실행 파일 또는 바로가기 선택", "실행 파일 및 바로가기 (*.exe;*.lnk)|*.exe;*.lnk", initial, keepShortcut: true)
            : PickFile(owner, "파일 선택", "모든 파일 (*.*)|*.*", initial);
    }

    private static string? PickFile(Window owner, string title, string filter, string? initial = null, bool keepShortcut = false)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, DereferenceLinks = !keepShortcut, CheckFileExists = true };
        if (File.Exists(initial))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(initial)!;
            dialog.FileName = Path.GetFileName(initial);
        }
        return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
    }

    private static WindowsTool? PickInstalledApp(Window owner, string currentTarget)
    {
        var form = new StackPanel { Margin = new Thickness(20) };
        var subtitle = new TextBlock { Text = "Windows 설정, 기본 도구와 설치된 앱" };
        var (window, error) = CalendarDialogs.CreateWindow("앱 선택", form, 490, owner, subtitle);
        var search = CalendarDialogs.Input("");
        AutomationProperties.SetName(search, "검색");
        var searchHint = new TextBlock { Text = "이름이나 분류로 검색", VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(11, 0, 0, 0), IsHitTestVisible = false };
        searchHint.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        var searchField = new Grid();
        searchField.Children.Add(search);
        searchField.Children.Add(searchHint);
        CalendarDialogs.AddField(form, "검색", searchField);
        var list = new StackPanel { Margin = new Thickness(0, 0, 5, 0) };
        var iconScroll = new ScrollViewer { Content = list, MaxHeight = Math.Clamp(SystemParameters.WorkArea.Height - 325, 130, 320),
            Margin = new Thickness(0, 8, 0, 8), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        form.Children.Add(iconScroll);
        var iconRows = new List<(Button Row, string Path, Border Slot)>();
        var fetchingIcons = false;
        iconScroll.ScrollChanged += (_, _) => QueueIcons();
        var selectedSettings = DeckWindowsSettings.Find(currentTarget);
        var settingsOpenWithoutSearch = selectedSettings is not null ||
            currentTarget.Equals(ControlPanelTool.Executable, StringComparison.OrdinalIgnoreCase);
        var settingsBody = new StackPanel { Margin = new Thickness(0, 5, 0, 0) };
        var settings = new Expander
        {
            Header = new TextBlock { Text = "Windows 설정", FontWeight = FontWeights.Bold },
            Content = settingsBody, IsExpanded = settingsOpenWithoutSearch, Margin = new Thickness(0, 0, 0, 5)
        };
        AutomationProperties.SetName(settings, "Windows 설정");
        settings.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        settings.SetResourceReference(Control.BackgroundProperty, "RaisedBrush");
        list.Children.Add(settings);
        var basic = AddGroup("Windows 기본 도구");
        var installed = AddGroup("설치된 앱");
        var status = new TextBlock { Text = "시작 메뉴와 패키지 앱을 확인하는 중입니다.", TextWrapping = TextWrapping.Wrap };
        status.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        list.Children.Add(status);
        WindowsTool? selected = null;
        var tools = WindowsTools.Where(tool => File.Exists(tool.Executable)).ToList();
        if (FindWindowsTerminal() is { } terminal)
            tools.Add(new("Windows Terminal", terminal, "terminal", PackageId: DeckIconImage.WindowsTerminalAppId));
        var build = Environment.OSVersion.Version.Build;
        var settingsTools = DeckWindowsSettings.Pages.Where(page => page.IsAvailableOn(build)).Select(page =>
            new WindowsTool(page.Label, page.Target, "monitor", page.Description,
                SearchTerms: string.Join(" ", page.Keywords, page.Aliases))).ToList();
        if (File.Exists(ControlPanelTool.Executable)) settingsTools.Insert(1, ControlPanelTool);
        (WindowsTool Tool, Button Button)[]? settingsRows = null;
        settings.Expanded += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(search.Text)) settingsOpenWithoutSearch = true;
            settingsRows ??= CreateRows(settingsBody, settingsTools);
        };
        settings.Collapsed += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(search.Text)) settingsOpenWithoutSearch = false;
        };
        var basicRows = CreateRows(basic, tools);
        (WindowsTool Tool, Button Button)[] installedRows = [];
        var loaded = false;
        search.TextChanged += (_, _) =>
        {
            Filter();
            iconScroll.ScrollToTop();
        };
        var browse = CalendarDialogs.DialogButton("실행 파일 선택", () =>
        {
            error.Visibility = Visibility.Collapsed;
            if (PickLaunchTarget(window, DeckAction.App, currentTarget) is not { } file) return;
            if (DeckTarget.Validate(DeckAction.App, file) is { } invalid)
            {
                error.Text = invalid;
                error.Visibility = Visibility.Visible;
                return;
            }
            Choose(new WindowsTool(Path.GetFileNameWithoutExtension(file), file, "app"));
        });
        DayBoxIcons.SetButtonLabel(browse, "실행 파일 선택", Icons[0].Geometry);
        browse.MinWidth = 154;
        browse.MinHeight = 40;
        browse.HorizontalAlignment = HorizontalAlignment.Center;
        browse.Margin = new Thickness(0);
        var footer = new Border { Child = browse, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 20, 0, 0) };
        footer.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
        form.Children.Add(footer);
        error.Margin = new Thickness(0, 6, 0, 0);
        error.Visibility = Visibility.Collapsed;
        form.Children.Add(error);
        window.Loaded += async (_, _) =>
        {
            var apps = await Task.Run(() => ReadInstalledApps(currentTarget));
            if (!window.IsLoaded) return;
            var defaultTargets = tools.Select(tool => tool.Executable).ToHashSet(StringComparer.OrdinalIgnoreCase);
            defaultTargets.Add(ControlPanelTool.Executable);
            foreach (var tool in tools)
                if (tool.PackageId is { } packageId) defaultTargets.Add(DeckTarget.InstalledAppPrefix + packageId);
            var available = apps.Where(app => !defaultTargets.Contains(app.Executable)).ToArray();
            var names = tools.Select(tool => tool.Label).Concat(available.Select(app => app.Label))
                .GroupBy(name => name, StringComparer.CurrentCultureIgnoreCase)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
            installedRows = CreateRows(installed, available, names);
            loaded = true;
            Filter();
        };
        Filter();
        FocusManager.SetFocusedElement(window, search);
        return window.ShowDialog() == true ? selected : null;

        StackPanel AddGroup(string title)
        {
            var group = new StackPanel { Margin = new Thickness(0, 0, 0, 5) };
            var heading = new TextBlock { Text = title, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 5) };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            group.Children.Add(heading);
            list.Children.Add(group);
            return group;
        }

        (WindowsTool, Button)[] CreateRows(StackPanel group, IEnumerable<WindowsTool> apps, HashSet<string>? sharedNames = null) => apps.Select(tool =>
        {
            var button = CalendarDialogs.DialogButton(tool.Label, () => Choose(tool));
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Margin = new Thickness(0, 0, 0, 5);
            button.Padding = new Thickness(9, 6, 9, 6);
            var row = new DockPanel();
            var icon = DayBoxIcons.Draw(tool.IconGeometry, 17);
            var iconSlot = new Border { Child = icon, Width = 19, Height = 19, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0) };
            DockPanel.SetDock(iconSlot, Dock.Left);
            row.Children.Add(iconSlot);
            var copy = new StackPanel();
            copy.Children.Add(new TextBlock { Text = tool.Label, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
            var sourceText = tool.Description ?? tool.Executable;
            if (DeckTarget.TryInstalledApp(tool.Executable, out var appId))
                sourceText = sharedNames?.Contains(tool.Label) == true ? appId : "Windows 앱";
            var source = new TextBlock { Text = sourceText,
                FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
            source.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            copy.Children.Add(source);
            row.Children.Add(copy);
            button.Content = row;
            AutomationProperties.SetName(button, tool.Label);
            AutomationProperties.SetHelpText(button, source.Text);
            button.ToolTip = source.Text;
            var isCurrent = tool.Executable.Equals(selectedSettings?.Target ?? currentTarget, StringComparison.OrdinalIgnoreCase) ||
                tool.PackageId is { } packageId && (DeckTarget.InstalledAppPrefix + packageId).Equals(currentTarget, StringComparison.OrdinalIgnoreCase);
            button.SetResourceReference(Control.BackgroundProperty, isCurrent ? "SelectionBrush" : "RaisedBrush");
            group.Children.Add(button);
            if (!DeckTarget.IsWindowsSettingsPage(tool.Executable))
                iconRows.Add((button, tool.Executable, iconSlot));
            return (tool, button);
        }).ToArray();

        void Filter()
        {
            var text = search.Text.Trim();
            searchHint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            var terms = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var matchingSettings = settingsTools.Where(MatchesSettings).ToHashSet();
            settings.Visibility = matchingSettings.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            settings.IsExpanded = text.Length == 0 ? settingsOpenWithoutSearch : matchingSettings.Count > 0;
            if (settings.IsExpanded) settingsRows ??= CreateRows(settingsBody, settingsTools);
            if (settingsRows is not null)
                foreach (var (tool, row) in settingsRows)
                    row.Visibility = matchingSettings.Contains(tool) ? Visibility.Visible : Visibility.Collapsed;
            basic.Visibility = FilterGroup(basicRows, text);
            installed.Visibility = FilterGroup(installedRows, text);
            status.Visibility = !loaded || settings.Visibility == Visibility.Collapsed && basic.Visibility == Visibility.Collapsed &&
                installed.Visibility == Visibility.Collapsed
                ? Visibility.Visible : Visibility.Collapsed;
            if (loaded) status.Text = "일치하는 항목이 없습니다.";
            QueueIcons();

            bool MatchesSettings(WindowsTool tool)
            {
                var searchable = string.Join(" ", tool.Label, tool.Description, tool.SearchTerms, tool.Executable);
                return terms.All(term => searchable.Contains(term, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        static Visibility FilterGroup((WindowsTool Tool, Button Button)[] rows, string query)
        {
            var any = false;
            foreach (var (tool, button) in rows)
            {
                var visible = tool.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase);
                button.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                any |= visible;
            }
            return any ? Visibility.Visible : Visibility.Collapsed;
        }

        void QueueIcons()
        {
            if (fetchingIcons || !window.IsVisible) return;
            fetchingIcons = true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(async () =>
            {
                var rows = iconRows.Where(item => IsOnScreen(item.Row)).ToArray();
                foreach (var item in rows)
                {
                    if (!window.IsVisible) break;
                    iconRows.Remove(item);
                    var image = await Task.Run(() => DeckIconImage.ReadAppListIcon(item.Path));
                    if (image is not null && window.IsVisible)
                        item.Slot.Child = new Image { Source = image, Stretch = Stretch.Uniform };
                }
                fetchingIcons = false;
                if (window.IsVisible && iconRows.Any(item => IsOnScreen(item.Row))) QueueIcons();
            }));
        }

        bool IsOnScreen(Button row)
        {
            if (!row.IsVisible || row.ActualHeight <= 0 || iconScroll.ViewportHeight <= 0) return false;
            var y = row.TranslatePoint(new Point(), iconScroll).Y;
            return y + row.ActualHeight > 0 && y < iconScroll.ViewportHeight;
        }

        void Choose(WindowsTool tool)
        {
            selected = tool;
            window.DialogResult = true;
        }
    }

    private static async Task<WindowsTool[]> ReadInstalledApps(string currentTarget)
    {
        var apps = DeckStartMenu.Read(currentTarget).Select(app =>
            new WindowsTool(app.Label, app.Link, "app", string.Join(" ", app.Executable, app.Arguments).TrimEnd())).ToList();
        try
        {
            foreach (var package in new Windows.Management.Deployment.PackageManager().FindPackagesForUser(""))
            {
                if (package.IsFramework || package.IsResourcePackage) continue;
                try
                {
                    foreach (var app in await package.GetAppListEntriesAsync())
                    {
                        var target = DeckTarget.InstalledAppPrefix + app.AppUserModelId;
                        if (DeckTarget.TryInstalledApp(target, out _))
                            apps.Add(new(app.DisplayInfo.DisplayName, target, "app"));
                    }
                }
                catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
            }
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { }
        return apps.DistinctBy(app => app.Executable, StringComparer.OrdinalIgnoreCase)
            .OrderBy(app => app.Label, StringComparer.CurrentCultureIgnoreCase).ToArray();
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
