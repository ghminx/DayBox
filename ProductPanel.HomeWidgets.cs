using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DayBox;

internal partial class ProductPanel
{
    private HomeWidget[] homeWidgets = [];
    private readonly Dictionary<HomeWidgetKind, WebPanelWidget> webWidgets = [];
    private ProcessWidget? processWidget;
    private BatteryWidget? batteryWidget;
    private HomeWidget[]? widgetDraft;
    private const string WidgetSpaceError = "넓은 배치 또는 좁은 배치에 공간이 부족합니다. 카드 위치나 크기를 조절해 주세요.";
    private HomeWidget[] EditedWidgets => widgetDraft ?? ActiveUserTab?.Widgets ?? homeWidgets;
    private bool movingWidget;
    private static bool IsWideHomeLayout(double width) => width >= 700;
    private double WidgetRowHeight => Math.Clamp(Math.Round(ActualHeight / 15), 32, 44);

    internal void OpenHomeSettings()
    {
        if (editingLayout) return;
        widgetDraft = null;
        HomeWidgetNotice.Text = "";
        ShowPage(HomePage, SettingsSection.Home);
    }

    private void EditTabWidgets_Click(object sender, RoutedEventArgs e) => StartWidgetEditing();

    private void StartWidgetEditing()
    {
        widgetDraft ??= (HomeWidget[])EditedWidgets.Clone();
        HomeWidgetNotice.Text = "";
        RenderHome();
    }

    private void CancelWidgetSettings_Click(object sender, RoutedEventArgs e)
    {
        widgetDraft = null;
        HomeWidgetNotice.Text = "";
        RenderHome();
    }

    private void ApplyWidgetSettings_Click(object sender, RoutedEventArgs e)
    {
        if (widgetDraft is not { } draft) return;
        if (!WidgetGrid.CanApply(draft))
        {
            HomeWidgetNotice.Text = WidgetSpaceError;
            return;
        }
        if (!CalendarDialogs.TrySave(HomeWidgetNotice, () =>
        {
            if (ActiveUserTab is { } tab) SaveUserTabWidgets(tab, draft);
            else
            {
                store.SaveHomeWidgets(draft);
                homeWidgets = draft;
            }
        })) return;
        CancelWidgetSettings_Click(sender, e);
    }

    private void LayoutHomeWidgets()
    {
        var widgets = EditedWidgets;
        var edit = widgetDraft is not null;
        var tab = ActiveUserTab;
        var empty = widgets.Length == 0 && !edit;
        var settingsPreview = settingsSection == SettingsSection.Home;
        HomeHeader.Visibility = settingsPreview || empty && tab is not null ? Visibility.Collapsed : Visibility.Visible;
        EditTabWidgetsButton.Visibility = !edit && !empty ? Visibility.Visible : Visibility.Collapsed;
        WidgetEditToolbar.Visibility = empty || settingsPreview ? Visibility.Collapsed : Visibility.Visible;
        CancelWidgetButton.Visibility = ApplyWidgetButton.Visibility = edit ? Visibility.Visible : Visibility.Collapsed;
        EmptyHomeWidgets.Visibility = empty && !settingsPreview ? Visibility.Visible : Visibility.Collapsed;
        AddHomeWidgetButton.IsEnabled = AvailableWidgetKinds(widgets).Length > 0;
        HomeCards.Children.Clear();
        HomeCards.RowDefinitions.Clear();
        HomeCards.ColumnDefinitions.Clear();
        resourcePanel = null;
        resourceDrives = null;
        agentPanel = null;
        weatherPanel = null;
        PruneWebWidgets();
        var width = HomeCards.ActualWidth > 0 ? HomeCards.ActualWidth : Math.Max(1, ActualWidth - 40);
        var wide = IsWideHomeLayout(width);
        var columns = WidgetGrid.Columns(wide);
        for (var column = 0; column < columns; column++) HomeCards.ColumnDefinitions.Add(new ColumnDefinition());
        var slots = WidgetGrid.Arrange(widgets, wide);
        var usedRows = slots.Select(slot => slot.Y + slot.Height).DefaultIfEmpty().Max();
        EnsureWidgetRows(usedRows + (edit ? 4 : 0));

        var noteNumber = 0;
        for (var index = 0; index < widgets.Length; index++)
        {
            var widget = widgets[index];
            var cell = slots[index];
            var density = WidgetGrid.Density(width / columns * cell.Width - 8, WidgetRowHeight * cell.Height - 8, widget.Kind);
            var card = widget.Kind switch
            {
                HomeWidgetKind.Agenda => HomeAgendaCard,
                HomeWidgetKind.Favorites => HomeFavoritesCard,
                HomeWidgetKind.Clock => HomeClockCard,
                HomeWidgetKind.Note => StickyNoteCard(tab?.Id, widget, NoteName(++noteNumber)),
                HomeWidgetKind.PcResources => CreateResourceCard(widget.ResourceMetrics ?? PcMetric.All, density),
                HomeWidgetKind.Agents => CreateAgentCard(density, widget.AgentProviders ?? AgentProvider.All),
                HomeWidgetKind.Weather => CreateWeatherCard(density),
                HomeWidgetKind.Processes => processWidget ??= new ProcessWidget(),
                HomeWidgetKind.Brightness => brightnessWidget ??= new BrightnessWidget(brightness, () => OpenBrightnessShortcuts()),
                HomeWidgetKind.Batteries => batteryWidget ??= new BatteryWidget(),
                _ when WebWidgetSite.Supports(widget.Kind) => edit ? WebWidgetPreview(widget.Kind) : GetWebWidget(widget.Kind, tab!.Id),
                _ => throw new InvalidOperationException("지원하지 않는 홈 위젯입니다.")
            };
            card.VerticalAlignment = VerticalAlignment.Stretch;
            card.IsHitTestVisible = !edit && !settingsPreview;
            card.Focusable = false;
            KeyboardNavigation.SetTabNavigation(card, edit || settingsPreview ? KeyboardNavigationMode.None : KeyboardNavigationMode.Continue);
            card.ClipToBounds = true;
            card.Margin = new Thickness(4);
            var accent = ((SolidColorBrush)App.ThemeBrush(DayBoxIcons.WidgetAccent(widget.Kind))).Color.ToString();
            var surface = ((SolidColorBrush)App.ThemeBrush("CardBrush")).Color;
            var tinted = DeckDialogs.TileTint(accent, "CardBrush", .08).Color;
            var fill = new LinearGradientBrush(tinted, surface, new Point(0, 0), new Point(.85, 1));
            fill.Freeze();
            card.Background = fill;
            card.BorderBrush = DeckDialogs.TileTint(accent, "OutlineBrush", .13);
            PositionWidget(card, cell);
            HomeCards.Children.Add(card);
            ApplyWidgetDensity(widget.Kind, density, render: false);
            if (edit)
            {
                var controls = WidgetHandles(index, widget, slots, wide, card);
                PositionWidget(controls, cell);
                HomeCards.Children.Add(controls);
            }
        }
        UpdateResourceSampling();
        UpdateAgentSampling();
        UpdateWeatherSampling();
        UpdateProcessSampling();
        UpdateBrightnessWidget();
        UpdateBatteryWidget();
        UpdateWebWidgets();
    }

    private void UpdateProcessSampling() => processWidget?.SetActive(IsLoaded && panelVisible &&
        HomePage.Visibility == Visibility.Visible && processWidget.Parent == HomeCards && widgetDraft is null &&
        settingsSection is null && !editingLayout);

    private void UpdateBatteryWidget() => batteryWidget?.SetActive(IsLoaded && panelVisible &&
        HomePage.Visibility == Visibility.Visible && batteryWidget.Parent == HomeCards && widgetDraft is null &&
        settingsSection is null && !editingLayout);

    private static Border WebWidgetPreview(HomeWidgetKind kind)
    {
        var content = new StackPanel();
        var site = WebWidgetSite.For(kind);
        var heading = DayBoxIcons.WidgetLabel(site.Title, site.Symbol, kind);
        content.Children.Add(heading);
        content.Children.Add(Detail(site.Description));
        var open = new Button { HorizontalAlignment = HorizontalAlignment.Left, IsEnabled = false };
        DayBoxIcons.SetButtonLabel(open, "열기", DayBoxIcons.External);
        content.Children.Add(open);
        var card = new Border { Child = content };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return card;
    }

    private WebPanelWidget GetWebWidget(HomeWidgetKind kind, Guid tabId)
    {
        if (webWidgets.TryGetValue(kind, out var widget)) return widget;
        widget = new WebPanelWidget(tabId, WebWidgetSite.For(kind), store.WebProfileDirectory(kind));
        webWidgets.Add(kind, widget);
        return widget;
    }

    private void PruneWebWidgets()
    {
        var tab = ActiveUserTab;
        foreach (var (kind, browser) in webWidgets.ToArray())
        {
            var keep = WebWidgetSite.For(kind).KeepsSession
                ? userTabs.Any(saved => saved.Widgets.Any(widget => widget.Kind == kind))
                : userTabs.Any(saved => saved.Id == browser.TabId && saved.Widgets.Any(widget => widget.Kind == kind)) &&
                  (HomePage.Visibility != Visibility.Visible || tab?.Id == browser.TabId);
            if (keep) continue;
            browser.Dispose();
            webWidgets.Remove(kind);
        }
    }

    private void UpdateWebWidgets(bool enabled = true)
    {
        PruneWebWidgets();
        var active = enabled && IsLoaded && panelVisible && HomePage.Visibility == Visibility.Visible && widgetDraft is null;
        foreach (var widget in webWidgets.Values)
            widget.SetActive(active && widget.Parent == HomeCards);
    }

    private HomeWidgetKind[] AvailableWidgetKinds(HomeWidget[] widgets) => Enum.GetValues<HomeWidgetKind>()
        .Where(kind => kind == HomeWidgetKind.Note || widgets.All(widget => widget.Kind != kind))
        .Where(kind => !WebWidgetSite.Supports(kind) || ActiveUserTab is not null)
        .ToArray();

    private void AddHomeWidget_Click(object sender, RoutedEventArgs e)
    {
        var widgets = EditedWidgets;
        var available = AvailableWidgetKinds(widgets);
        var form = new StackPanel { Margin = new Thickness(20) };
        var scroll = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var subtitle = new TextBlock { Text = ActiveUserTab?.Name ?? "Home" };
        var (window, _) = CalendarDialogs.CreateWindow("위젯 추가", scroll, 410, null, subtitle);
        window.MaxHeight = SystemParameters.WorkArea.Height;
        var search = CalendarDialogs.Input("");
        CalendarDialogs.AddField(form, "위젯 검색", search);
        var results = new StackPanel();
        form.Children.Add(results);
        HomeWidgetKind? selected = null;
        foreach (var kind in available)
        {
            var choice = CalendarDialogs.DialogButton(WidgetName(kind), () =>
            {
                selected = kind;
                window.DialogResult = true;
            });
            var row = new DockPanel();
            var (glyph, description) = WidgetPresentation(kind, 20);
            glyph.Margin = new Thickness(2, 0, 11, 0);
            DockPanel.SetDock(glyph, Dock.Left);
            row.Children.Add(glyph);
            var labels = new StackPanel();
            labels.Children.Add(new TextBlock { Text = WidgetName(kind), FontWeight = FontWeights.Bold });
            labels.Children.Add(Detail(description));
            row.Children.Add(labels);
            choice.Content = row;
            AutomationProperties.SetName(choice, WidgetName(kind));
            choice.HorizontalContentAlignment = HorizontalAlignment.Left;
            choice.Tag = WidgetName(kind) + " " + description;
            results.Children.Add(choice);
        }
        var empty = Detail("일치하는 위젯이 없습니다.");
        empty.Visibility = Visibility.Collapsed;
        form.Children.Add(empty);
        search.TextChanged += (_, _) =>
        {
            var query = search.Text.Trim();
            var found = false;
            foreach (Button choice in results.Children)
            {
                var matches = ((string)choice.Tag).Contains(query, StringComparison.CurrentCultureIgnoreCase);
                choice.Visibility = matches ? Visibility.Visible : Visibility.Collapsed;
                found |= matches;
            }
            empty.Visibility = found ? Visibility.Collapsed : Visibility.Visible;
        };
        form.Children.Add(new Button { Content = "닫기", IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) });
        FocusManager.SetFocusedElement(window, search);
        if (window.ShowDialog() != true || selected is not { } picked) return;
        var widget = picked == HomeWidgetKind.Note
            ? new HomeWidget(picked, NoteId: Guid.NewGuid(), NoteText: "")
            : new HomeWidget(picked, FullWidth: WebWidgetSite.Supports(picked));
        HomeWidget[] next = [.. widgets, widget];
        if (!WidgetGrid.CanApply(next))
        {
            HomeWidgetNotice.Text = WidgetSpaceError;
            HomeScroll.ScrollToTop();
            return;
        }
        StageHomeWidgets(next);
        HomeScroll.ScrollToEnd();
    }

    private void StageHomeWidgets(HomeWidget[] next)
    {
        widgetDraft = next;
        HomeWidgetNotice.Text = "";
        RenderHome();
    }

    private void SaveUserTabWidgets(UserTab tab, HomeWidget[] widgets)
    {
        var nextTabs = userTabs.Select(item => item.Id == tab.Id ? item with { Widgets = widgets } : item).ToArray();
        store.SaveUserTabs(nextTabs);
        userTabs = nextTabs;
        PruneWebWidgets();
    }

    private static string WidgetName(HomeWidgetKind kind) => kind switch
    {
        HomeWidgetKind.Agenda => "오늘 일정",
        HomeWidgetKind.Favorites => "즐겨찾기",
        HomeWidgetKind.Clock => "시계",
        HomeWidgetKind.Note => "스티커 메모",
        HomeWidgetKind.PcResources => "PC 자원",
        HomeWidgetKind.Agents => "AI Usage",
        HomeWidgetKind.Weather => "날씨",
        HomeWidgetKind.Processes => "프로세스",
        HomeWidgetKind.Brightness => "화면 밝기",
        HomeWidgetKind.Batteries => "무선 기기 배터리",
        _ => WebWidgetSite.For(kind).Title
    };

    private static (FrameworkElement Glyph, string Description) WidgetPresentation(HomeWidgetKind kind, double size)
    {
        if (WebWidgetSite.Find(kind) is { } site) return (DayBoxIcons.Draw(site.Symbol, size), site.Description);
        if (kind == HomeWidgetKind.Weather) return (DayBoxIcons.Draw(DayBoxIcons.WeatherSun, size), "현재 위치의 기온과 시간별·주간 예보를 표시합니다.");
        if (kind == HomeWidgetKind.Brightness) return (DayBoxIcons.Draw(DayBoxIcons.WeatherSun, size), "연결된 화면의 밝기와 밝기 단축키를 설정합니다.");
        if (kind == HomeWidgetKind.Batteries) return (DayBoxIcons.Draw(DayBoxIcons.Battery, size), "연결된 무선 기기의 배터리 잔량을 표시합니다.");
        if (kind == HomeWidgetKind.Clock) return (DayBoxIcons.Draw(DayBoxIcons.Clock, size), "현재 날짜와 시간을 초 단위로 표시합니다.");
        var (icon, description) = kind switch
        {
            HomeWidgetKind.Agenda => ("calendar", "오늘과 다음 일정을 확인합니다."),
            HomeWidgetKind.Favorites => ("star", "즐겨찾기에 등록한 Deck 버튼을 실행합니다."),
            HomeWidgetKind.Note => ("notepad", "이 탭에 메모를 남깁니다."),
            HomeWidgetKind.PcResources => ("metrics", "CPU·RAM과 외장 GPU의 사용량을 표시합니다."),
            HomeWidgetKind.Processes => ("metrics", "실행 중인 앱의 CPU·메모리와 프로세스 수를 표시합니다."),
            HomeWidgetKind.Agents => ("editor", "연결된 에이전트의 사용량과 최근 세션을 표시합니다."),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return (DeckDialogs.PickerGlyph(icon, size), description);
    }
}
