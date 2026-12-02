using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace DayBox;

internal partial class ProductPanel
{
    internal bool CanChangeLoginStartup { get; set; }
    internal bool IsLoginStartupEnabled { get; set; }
    private DayBoxTheme themeMode;

    private void InitializeTheme()
    {
        themeMode = store.ReadTheme().Mode;
        SystemEvents.UserPreferenceChanged += WindowsTheme_Changed;
        Dispatcher.ShutdownStarted += (_, _) => SystemEvents.UserPreferenceChanged -= WindowsTheme_Changed;
    }

    private void WindowsTheme_Changed(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
            Dispatcher.BeginInvoke(() => { if (themeMode == DayBoxTheme.System) RefreshTheme(); });
    }

    private void RefreshTheme()
    {
        themeMode = store.ReadTheme().Mode;
        if (!App.ApplyTheme(themeMode)) return;
        SetBackgroundOpacity(appearance.BackgroundOpacity);
        PanelFrame.SetResourceReference(Border.BorderBrushProperty, editingLayout ? "AccentBrush" : "OutlineBrush");
        UpdateTabHighlights();
        RenderTabStrip();
        RenderCalendar();
        if (DeckPage.Visibility == Visibility.Visible) RenderDeck();
        if (HomePage.Visibility == Visibility.Visible) RenderHome();
    }

    private enum SettingsSection { Calendar, Deck, Data }
    private SettingsSection? settingsSection;
    private static readonly (string Title, string Detail, string Icon)[] SettingsLinks =
    [
        ("달력 설정", "보기, 글꼴, 색상과 배경", DayBoxIcons.Calendar),
        ("Deck 설정", "실행 버튼, 아이콘 및 순서", DayBoxIcons.Edit),
        ("데이터", "백업, 다른 PC에서 가져오기 및 복원", DayBoxIcons.Database)
    ];

    private void InitializeSettings()
    {
        DayBoxIcons.SetButtonLabel(CancelDeckSettingsButton, "취소", DayBoxIcons.Close);
        DayBoxIcons.SetButtonLabel(ApplyDeckSettingsButton, "적용", DayBoxIcons.Check);
        DayBoxIcons.SetButtonLabel(CancelLayoutButton, "취소", DayBoxIcons.Close);
        DayBoxIcons.SetButtonLabel(ApplyLayoutButton, "적용", DayBoxIcons.Check);
        DayBoxIcons.SetButtonLabel(EditTabWidgetsButton, "위젯 편집", DayBoxIcons.Edit);
        DayBoxIcons.SetButtonLabel(AddHomeWidgetButton, "위젯 추가", DayBoxIcons.Plus);
        DayBoxIcons.SetButtonLabel(RecommendWidgetButton, "추천 배치", DayBoxIcons.Grid);
        DayBoxIcons.SetButtonLabel(CancelWidgetButton, "취소", DayBoxIcons.Close);
        DayBoxIcons.SetButtonLabel(ApplyWidgetButton, "적용", DayBoxIcons.Check);
        DeckAudioHeading.Content = DayBoxIcons.WidgetLabel("기본 오디오 장치", DayBoxIcons.Headphones, HomeWidgetKind.Audio);
        DeckSpeakerLabel.Content = DayBoxIcons.Label("스피커 · 출력", DayBoxIcons.Speaker);
        DeckMicLabel.Content = DayBoxIcons.Label("마이크 · 입력", DayBoxIcons.Mic);
        DayBoxIcons.SetButtonLabel(DeckSettingsButton, "Deck 설정", DayBoxIcons.Gear);
        WidgetAgendaTitle.Content = DayBoxIcons.WidgetLabel("오늘 일정", DayBoxIcons.Calendar, HomeWidgetKind.Agenda);
        WidgetFavoritesTitle.Content = DayBoxIcons.WidgetLabel("즐겨찾기", DayBoxIcons.Star, HomeWidgetKind.Favorites);
        WidgetClockTitle.Content = DayBoxIcons.WidgetLabel("시계", DayBoxIcons.Clock, HomeWidgetKind.Clock);
        DayBoxIcons.SetButtonLabel(ManageHomeTabButton, "탭 관리", DayBoxIcons.Edit);
        var menuIcons = new[] { DayBoxIcons.List, DayBoxIcons.Edit, DayBoxIcons.Move, DayBoxIcons.Eye, DayBoxIcons.Refresh, DayBoxIcons.Close };
        var menuIndex = 0;
        foreach (var item in PanelMenuButton.ContextMenu.Items)
        {
            if (item is not MenuItem { Header: string text } menu) continue;
            menu.Header = DayBoxIcons.Label(text, menuIcons[menuIndex++]);
            AutomationProperties.SetName(menu, text);
        }
        for (var index = 0; index < SettingsLinks.Length; index++)
        {
            var section = (SettingsSection)index;
            var link = SettingsLinks[index];
            var button = CommandButton(link.Title, link.Title, () => OpenSettingsSection(section));
            DayBoxIcons.SetButtonLabel(button, link.Title, link.Icon);
            SettingsSections.Children.Add(button);
        }
    }

    private void OpenSettingsSection(SettingsSection section)
    {
        if (settingsSection == section) return;
        switch (section)
        {
            case SettingsSection.Calendar: OpenSettings(); break;
            case SettingsSection.Deck: OpenDeckSettings(); break;
            case SettingsSection.Data: OpenDataSettings(); break;
        }
    }

    private void UpdateSettingsChrome(SettingsSection? section)
    {
        settingsSection = section;
        SettingsChrome.Visibility = section is null ? Visibility.Collapsed : Visibility.Visible;
        DeckToolbar.Visibility = section == SettingsSection.Deck ? Visibility.Visible : Visibility.Collapsed;
        CalendarSettingsActions.Visibility = section == SettingsSection.Calendar ? Visibility.Visible : Visibility.Collapsed;
        if (section != SettingsSection.Calendar) CalendarSettingsActions.Content = null;
        if (section is not { } active) return;
        SettingsPageTitle.Text = active == SettingsSection.Data ? "데이터 관리" : SettingsLinks[(int)active].Title;
        for (var index = 0; index < SettingsLinks.Length; index++)
        {
            var button = (Button)SettingsSections.Children[index];
            button.SetResourceReference(Control.BackgroundProperty, index == (int)active ? "SelectionBrush" : "CardBrush");
        }
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        var content = new StackPanel { Margin = new Thickness(21, 14, 21, 16) };
        var scroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var (window, error) = CalendarDialogs.CreateWindow("설정", scroll, 680, null);
        var theme = new StackPanel { Orientation = Orientation.Horizontal };
        var themeOptions = new (string Label, DayBoxTheme Mode)[] { ("화이트", DayBoxTheme.Light), ("다크", DayBoxTheme.Dark), ("시스템", DayBoxTheme.System) };
        foreach (var (label, mode) in themeOptions)
        {
            var option = new RadioButton { Content = label, GroupName = "DayBoxTheme", IsChecked = themeMode == mode };
            option.SetResourceReference(StyleProperty, "ThemeSegmentButton");
            option.Click += (_, _) =>
            {
                if (mode == themeMode) return;
                if (CalendarDialogs.TrySave(error, () => store.SaveTheme(new ThemePreference(mode)))) RefreshTheme();
                else
                    for (var index = 0; index < themeOptions.Length; index++)
                        ((RadioButton)theme.Children[index]).IsChecked = themeMode == themeOptions[index].Mode;
            };
            theme.Children.Add(option);
        }
        var themeFrame = new Border { Child = theme, Padding = new Thickness(3), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
        themeFrame.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
        themeFrame.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
        content.Children.Add(SettingsCard(SettingsRow("화면 테마", null, DayBoxIcons.Tune, themeFrame)));
        SettingsSection? selected = null;
        for (var index = 0; index < SettingsLinks.Length; index++)
        {
            var section = (SettingsSection)index;
            var link = SettingsLinks[index];
            var button = new Button
            {
                Content = SettingsRow(link.Title, link.Detail, link.Icon, DayBoxIcons.Draw(DayBoxIcons.Right, 12, "MutedBrush")),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(9, 9, 11, 9),
                Margin = new Thickness(0, 0, 0, 7)
            };
            AutomationProperties.SetName(button, link.Title);
            button.Click += (_, _) => { selected = section; window.Close(); };
            content.Children.Add(button);
        }

        var shortcut = CalendarDialogs.DialogButton("", () => OpenBrightnessShortcuts(window));
        shortcut.Content = SettingsRow("밝기 단축키", "대상 화면과 올리기·내리기 키 설정", DayBoxIcons.WeatherSun,
            DayBoxIcons.Draw(DayBoxIcons.Right, 12, "MutedBrush"));
        shortcut.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        shortcut.Padding = new Thickness(9, 9, 11, 9);
        shortcut.Margin = new Thickness(0, 0, 0, 7);
        AutomationProperties.SetName(shortcut, "밝기 단축키");
        content.Children.Add(shortcut);
        var startup = new ToggleButton { IsChecked = IsLoginStartupEnabled, IsEnabled = CanChangeLoginStartup };
        startup.SetResourceReference(StyleProperty, "SettingsSwitch");
        startup.Click += (_, _) => { LoginStartupRequested?.Invoke(); startup.IsChecked = IsLoginStartupEnabled; };
        AutomationProperties.SetName(startup, "Windows 로그인 시 시작");
        content.Children.Add(SettingsCard(SettingsRow("Windows 로그인 시 시작", "로그인 후 DayBox 자동 실행", DayBoxIcons.Monitor, startup)));
        var about = new Button
        {
            Content = SettingsRow("About DayBox", "Version, developer, and license", DayBoxIcons.Info,
                DayBoxIcons.Draw(DayBoxIcons.Right, 12, "MutedBrush")),
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(9, 9, 11, 9),
            Margin = new Thickness(0, 0, 0, 7)
        };
        AutomationProperties.SetName(about, "About DayBox");
        about.Click += (_, _) => ShowAboutDayBox(window);
        content.Children.Add(about);
        content.Children.Add(error);
        var done = CalendarDialogs.DialogButton("완료", window.Close);
        DayBoxIcons.SetButtonLabel(done, "완료", DayBoxIcons.Check);
        done.HorizontalAlignment = HorizontalAlignment.Right;
        done.SetResourceReference(StyleProperty, "PrimaryButton");
        content.Children.Add(done);
        window.ShowDialog();
        if (selected is { } target)
        {
            if (settingsSection == target) return;
            OpenSettingsSection(target);
        }
    }

    private static void ShowAboutDayBox(Window owner)
    {
        const string repository = "https://github.com/ghminx/DayBox";
        var body = new StackPanel { Margin = new Thickness(21, 14, 21, 16) };
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var (window, error) = CalendarDialogs.CreateWindow("About DayBox", scroll, 470, owner,
            new TextBlock { Text = "Windows desktop dashboard", TextWrapping = TextWrapping.Wrap }, closeLabel: "Close");
        window.Language = System.Windows.Markup.XmlLanguage.GetLanguage("en-US");

        var assembly = typeof(ProductPanel).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version!.ToString(3);
        var details = new StackPanel();
        AddDetail("Version", version);
        AddDetail("Developer", "ghmin");
        AddDetail("App License", "MIT License");
        body.Children.Add(SettingsCard(details));

        var links = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
        AddLink("GitHub", repository);
        AddLink("Releases", repository + "/releases");
        AddLink("View License", Path.Combine(AppContext.BaseDirectory, "LICENSE.txt"));
        AddLink("Third-Party Notices", Path.Combine(AppContext.BaseDirectory, "ThirdPartyNotices.txt"));
        body.Children.Add(links);
        body.Children.Add(error);
        window.ShowDialog();

        void AddDetail(string label, string value)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var valueText = new TextBlock { Text = value, FontWeight = FontWeights.Bold, Margin = new Thickness(10, 0, 0, 0) };
            DockPanel.SetDock(valueText, Dock.Right);
            row.Children.Add(valueText);
            row.Children.Add(Detail(label));
            details.Children.Add(row);
        }

        void AddLink(string label, string target)
        {
            var button = CalendarDialogs.DialogButton(label, () =>
            {
                try
                {
                    using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
                    error.Visibility = Visibility.Collapsed;
                }
                catch (Win32Exception)
                {
                    error.Text = $"Could not open {label}.";
                    error.Visibility = Visibility.Visible;
                }
            });
            DayBoxIcons.SetButtonLabel(button, label, DayBoxIcons.External);
            button.Margin = new Thickness(0, 0, 6, 6);
            links.Children.Add(button);
        }
    }

    private static Border SettingsCard(FrameworkElement row)
    {
        var card = new Border { Child = row, Padding = new Thickness(10, 9, 10, 9), Margin = new Thickness(0, 0, 0, 7) };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return card;
    }

    private static DockPanel SettingsRow(string title, string? detail, string icon, FrameworkElement action)
    {
        var row = new DockPanel();
        DockPanel.SetDock(action, Dock.Right);
        action.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(action);
        var badge = DayBoxIcons.Badge(icon);
        badge.Margin = new Thickness(0, 0, 9, 0);
        row.Children.Add(badge);
        var labels = new StackPanel { Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.Bold });
        if (detail is not null) labels.Children.Add(Detail(detail));
        row.Children.Add(labels);
        return row;
    }
}
