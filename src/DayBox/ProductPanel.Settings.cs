using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace DayBox;

internal partial class ProductPanel
{
    internal bool CanChangeLoginStartup { get; set; }
    internal bool IsLoginStartupEnabled { get; set; }
    internal PortableUpdateController? Updates { get; init; }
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
        DayBoxIcons.SetButtonLabel(AddDraftWidgetButton, "위젯 추가", DayBoxIcons.Plus);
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
        ManageTabsButton.Content = DayBoxIcons.Draw(DayBoxIcons.Edit, 15);
        var menuIcons = new[] { DayBoxIcons.List, DayBoxIcons.Move, DayBoxIcons.Eye, DayBoxIcons.Refresh, DayBoxIcons.Close };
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

    internal void OpenAbout() => ShowAboutDayBox(null);

    internal void ShowStartupUpdate()
    {
        if (Updates is not { Release: { } release } updates) return;
        var body = new StackPanel { Margin = new Thickness(18, 13, 18, 16) };
        var (window, error) = CalendarDialogs.CreateWindow("업데이트가 있습니다", body, 420, null,
            titleIcon: DayBoxIcons.Refresh);
        var version = $"DayBox {release.Version}{(release.Preview ? " 프리뷰" : "")}";
        var heading = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        var description = Detail("");
        description.Margin = new Thickness(0, 5, 0, 0);
        description.TextWrapping = TextWrapping.Wrap;
        var status = Detail("");
        status.TextWrapping = TextWrapping.Wrap;
        status.Margin = new Thickness(0, 7, 0, 0);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        error.Visibility = Visibility.Collapsed;
        error.Margin = new Thickness(0, 7, 0, 0);
        body.Children.Add(heading);
        body.Children.Add(description);
        body.Children.Add(status);
        body.Children.Add(error);
        var divider = new Border { Height = 1, Margin = new Thickness(0, 14, 0, 9) };
        divider.SetResourceReference(Border.BackgroundProperty, "OutlineBrush");
        body.Children.Add(divider);
        var actions = CalendarDialogs.ActionButtons("업데이트", window.Close, async () =>
        {
            if (updates.ManualRequired) OpenAboutTarget(release.Page.AbsoluteUri, error, "릴리스 페이지를 열 수 없습니다.");
            else await InstallUpdateAsync(updates, error);
        });
        body.Children.Add(actions);
        var later = (Button)actions.Children[0];
        var apply = (Button)actions.Children[1];
        DayBoxIcons.SetButtonLabel(later, "나중에", DayBoxIcons.Close);
        window.ContentRendered += (_, _) => later.Focus();
        window.Closing += (_, args) => args.Cancel = updates.Installing;
        window.PreviewKeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape) return;
            args.Handled = true;
            window.Close();
        };

        var initialStatus = updates.Status;
        void Refresh()
        {
            heading.Text = updates.ManualRequired ? $"새 버전 · {version}" : $"{version}로 업데이트할까요?";
            description.Text = updates.ManualRequired ? "릴리스 페이지에서 Windows용 ZIP을 확인하세요." :
                "업데이트가 끝나면 DayBox가 다시 시작됩니다.";
            status.Text = updates.Installing || updates.Status == initialStatus ? "" : updates.Status;
            status.Visibility = status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (updates.ManualRequired) DayBoxIcons.SetButtonLabel(apply, "릴리스 보기", DayBoxIcons.External);
            else SetUpdateButtonLabel(apply, "업데이트", updates.Installing);
            apply.IsEnabled = !updates.Busy;
            later.IsEnabled = !updates.Installing;
        }

        Refresh();
        var closed = false;
        updates.Changed += Refresh;
        ComponentDispatcher.EnterThreadModal += HideForDialog;
        ComponentDispatcher.LeaveThreadModal += ResumeAfterDialog;
        window.Closed += (_, _) =>
        {
            closed = true;
            updates.Changed -= Refresh;
            ComponentDispatcher.EnterThreadModal -= HideForDialog;
            ComponentDispatcher.LeaveThreadModal -= ResumeAfterDialog;
        };
        ShowWhenAvailable();

        void HideForDialog(object? sender, EventArgs args)
        {
            if (window.IsVisible) window.Hide();
        }

        void ResumeAfterDialog(object? sender, EventArgs args) =>
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(ShowWhenAvailable));

        void ShowWhenAvailable()
        {
            if (!closed && !ComponentDispatcher.IsThreadModal && !window.IsVisible) window.Show();
        }
    }

    private async Task InstallUpdateAsync(PortableUpdateController updates, TextBlock error)
    {
        if (editingLayout || widgetDraft is not null || deckDraft is not null || settingsSection == SettingsSection.Calendar)
        {
            error.Text = "열려 있는 편집을 적용하거나 취소한 뒤 업데이트하세요.";
            error.Visibility = Visibility.Visible;
            return;
        }
        error.Visibility = Visibility.Collapsed;
        await updates.InstallAsync();
    }

    private static void SetUpdateButtonLabel(Button button, string text, bool installing)
    {
        DayBoxIcons.SetButtonLabel(button, text, DayBoxIcons.Check);
        if (!installing) return;

        var label = (StackPanel)button.Content;
        var icon = (FrameworkElement)label.Children[0];
        var spinner = new ProgressBar { Width = icon.Width, Height = icon.Height, Margin = icon.Margin };
        spinner.SetResourceReference(StyleProperty, "UpdateSpinner");
        spinner.SetBinding(Control.ForegroundProperty, new Binding(nameof(Control.Foreground)) { Source = button });
        label.Children.RemoveAt(0);
        label.Children.Insert(0, spinner);
        AutomationProperties.SetName(button, "업데이트 중");
    }

    private void ShowAboutDayBox(Window? owner)
    {
        const string repository = "https://github.com/ghminx/DayBox";
        var body = new StackPanel { Margin = new Thickness(21, 14, 21, 16) };
        var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var (window, error) = CalendarDialogs.CreateWindow("About DayBox", scroll, 470, owner,
            new TextBlock { Text = "Windows desktop dashboard", TextWrapping = TextWrapping.Wrap }, closeLabel: "Close");
        window.Language = System.Windows.Markup.XmlLanguage.GetLanguage("en-US");

        var details = new StackPanel();
        AddDetail("Version", PortableUpdateController.VersionText);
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
        if (Updates is { } updates)
        {
            var section = new StackPanel();
            section.Language = System.Windows.Markup.XmlLanguage.GetLanguage("ko-KR");
            var row = new WrapPanel();
            var autoCheck = new CheckBox
            {
                Content = "시작할 때 업데이트 확인", IsChecked = store.ReadUpdatePreference().CheckAtStartup,
                Margin = new Thickness(0, 0, 12, 5), VerticalAlignment = VerticalAlignment.Center
            };
            autoCheck.Click += (_, _) =>
            {
                if (!CalendarDialogs.TrySave(error, () => store.SaveUpdatePreference(new UpdatePreference(autoCheck.IsChecked == true))))
                    autoCheck.IsChecked = autoCheck.IsChecked != true;
            };
            var check = CalendarDialogs.DialogButton("업데이트 확인", async () => await updates.CheckAsync(manual: true));
            check.Margin = new Thickness(0, 0, 0, 5);
            row.Children.Add(autoCheck);
            row.Children.Add(check);
            section.Children.Add(row);
            var status = Detail("");
            status.TextWrapping = TextWrapping.Wrap;
            status.Margin = new Thickness(0, 5, 0, 5);
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            section.Children.Add(status);
            var actions = new WrapPanel();
            var releasePage = CalendarDialogs.DialogButton("릴리스 보기", () =>
            {
                if (updates.Release is { } release)
                    OpenAboutTarget(release.Page.AbsoluteUri, error, "릴리스 페이지를 열 수 없습니다.");
            });
            releasePage.Margin = new Thickness(0, 0, 5, 0);
            var install = CalendarDialogs.DialogButton("업데이트하고 다시 시작", async () => await InstallUpdateAsync(updates, error));
            install.Margin = new Thickness(0);
            install.SetResourceReference(StyleProperty, "PrimaryButton");
            actions.Children.Add(releasePage);
            actions.Children.Add(install);
            section.Children.Add(actions);
            body.Children.Add(SettingsCard(section));

            void RefreshUpdate()
            {
                status.Text = updates.Status;
                status.Visibility = status.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                check.IsEnabled = !updates.Busy;
                actions.Visibility = updates.Release is null ? Visibility.Collapsed : Visibility.Visible;
                install.Visibility = updates.ManualRequired ? Visibility.Collapsed : Visibility.Visible;
                install.IsEnabled = !updates.Busy;
                SetUpdateButtonLabel(install, "업데이트하고 다시 시작", updates.Installing);
            }
            RefreshUpdate();
            updates.Changed += RefreshUpdate;
            window.Closing += (_, args) => args.Cancel = updates.Installing;
            try { window.ShowDialog(); }
            finally { updates.Changed -= RefreshUpdate; }
        }
        else window.ShowDialog();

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
            var button = CalendarDialogs.DialogButton(label, () => OpenAboutTarget(target, error, $"Could not open {label}."));
            DayBoxIcons.SetButtonLabel(button, label, DayBoxIcons.External);
            button.Margin = new Thickness(0, 0, 6, 6);
            links.Children.Add(button);
        }
    }

    private static void OpenAboutTarget(string target, TextBlock error, string failure)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            error.Visibility = Visibility.Collapsed;
        }
        catch (Win32Exception)
        {
            error.Text = failure;
            error.Visibility = Visibility.Visible;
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
