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
    private MediaWidget? mediaWidget;
    private HomeAssistantWidget? homeAssistantWidget;
    private HomeWidget[]? widgetDraft;
    private const string WidgetSpaceError = "넓은 배치 또는 좁은 배치에 공간이 부족합니다. 카드 위치나 크기를 조절해 주세요.";
    private HomeWidget[] EditedWidgets => widgetDraft ?? ActiveUserTab?.Widgets ?? homeWidgets;
    private bool movingWidget;
    private static bool IsWideHomeLayout(double width) => width >= 700;
    private const double WidgetRowHeight = WidgetGrid.RowPitch;
    private Border[] renderedWidgetCards = [];
    private WidgetCell[] renderedWidgetCells = [];
    private bool widgetReflowPending;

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
        HomeHeader.Visibility = empty && tab is not null ? Visibility.Collapsed : Visibility.Visible;
        ManageHomeTabButton.Visibility = tab is not null && !empty && !edit ? Visibility.Visible : Visibility.Collapsed;
        EditTabWidgetsButton.Visibility = !edit && !empty ? Visibility.Visible : Visibility.Collapsed;
        WidgetEditToolbar.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        CancelWidgetButton.Visibility = ApplyWidgetButton.Visibility = edit ? Visibility.Visible : Visibility.Collapsed;
        RecommendWidgetButton.Visibility = edit && widgets.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyHomeWidgets.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        AddHomeWidgetButton.IsEnabled = AvailableWidgetKinds(widgets).Length > 0;
        HomeCards.Children.Clear();
        HomeCards.RowDefinitions.Clear();
        HomeCards.ColumnDefinitions.Clear();
        resourcePanel = null;
        resourceDrives = null;
        agentPanel = null;
        wakeRows.Clear();
        weatherPanel = null;
        PruneWebWidgets();
        HomeCards.MinWidth = widgets.Select(widget => WidgetGrid.MinimumPixels(widget.Kind).Width + 8).DefaultIfEmpty().Max();
        var width = WidgetAreaWidth;
        HomeCards.Width = width;
        var wide = IsWideHomeLayout(width);
        var columns = WidgetGrid.Columns(wide);
        for (var column = 0; column < columns; column++) HomeCards.ColumnDefinitions.Add(new ColumnDefinition());
        var slots = WidgetGrid.Arrange(widgets, wide);
        renderedWidgetCards = new Border[widgets.Length];

        var noteNumber = 0;
        for (var index = 0; index < widgets.Length; index++)
        {
            var widget = widgets[index];
            var cell = slots[index];
            var auto = (wide ? widget.WideCell : widget.NarrowCell)?.AutoHeight != false;
            var density = WidgetDensity(widget.Kind, width / columns * cell.Width - 8, WidgetRowHeight * cell.Height - 8,
                auto);
            var card = widget.Kind switch
            {
                HomeWidgetKind.Agenda => HomeAgendaCard,
                HomeWidgetKind.Favorites => HomeFavoritesCard,
                HomeWidgetKind.Clock => HomeClockCard,
                HomeWidgetKind.Note => StickyNoteCard(tab?.Id, widget, NoteName(++noteNumber)),
                HomeWidgetKind.PcResources => CreateResourceCard(widget.ResourceMetrics ?? PcMetric.All),
                HomeWidgetKind.Agents => CreateAgentCard(widget.AgentProviders ?? AgentProvider.All),
                HomeWidgetKind.Weather => CreateWeatherCard(density),
                HomeWidgetKind.Processes => processWidget ??= new ProcessWidget(),
                HomeWidgetKind.Brightness => brightnessWidget ??= new BrightnessWidget(brightness, () => OpenBrightnessShortcuts()),
                HomeWidgetKind.Batteries => batteryWidget ??= new BatteryWidget(),
                HomeWidgetKind.Audio => DeckAudioCard,
                HomeWidgetKind.Media => mediaWidget ??= CreateMediaWidget(),
                HomeWidgetKind.HomeAssistant => GetHomeAssistantWidget(tab?.Id, widget),
                HomeWidgetKind.WakeOnLan => CreateWakeCard(),
                _ when WebWidgetSite.Supports(widget.Kind) => edit ? WebWidgetPreview(widget.Kind) : GetWebWidget(widget.Kind, tab?.Id ?? Guid.Empty),
                _ => throw new InvalidOperationException("지원하지 않는 홈 위젯입니다.")
            };
            card.VerticalAlignment = VerticalAlignment.Stretch;
            card.Height = double.NaN;
            card.IsHitTestVisible = !edit;
            card.Focusable = false;
            KeyboardNavigation.SetTabNavigation(card, edit ? KeyboardNavigationMode.None : KeyboardNavigationMode.Continue);
            card.ClipToBounds = true;
            card.Margin = new Thickness(4);
            var accent = ((SolidColorBrush)App.ThemeBrush(DayBoxIcons.WidgetAccent(widget.Kind))).Color.ToString();
            var surface = ((SolidColorBrush)App.ThemeBrush("CardBrush")).Color;
            var tinted = DeckDialogs.TileTint(accent, "CardBrush", .08).Color;
            var fill = new LinearGradientBrush(tinted, surface, new Point(0, 0), new Point(.85, 1));
            fill.Freeze();
            card.Background = fill;
            card.BorderBrush = DeckDialogs.TileTint(accent, "OutlineBrush", .13);
            HomeCards.Children.Add(card);
            renderedWidgetCards[index] = card;
            ApplyWidgetDensity(widget.Kind, density, width / columns * cell.Width - 8, render: false);
        }
        UpdateHomeTime(refreshAgenda: true);
        if (HomeFavoritesCard.Parent is not null) RenderHomeFavorites();
        slots = MeasureWidgetLayout(widgets, width, wide);
        for (var index = 0; index < widgets.Length; index++)
        {
            if (edit)
            {
                var controls = WidgetHandles(index, widgets[index], slots, wide, renderedWidgetCards[index]);
                PositionWidget(controls, slots[index]);
                controls.VerticalAlignment = renderedWidgetCards[index].VerticalAlignment;
                controls.Height = renderedWidgetCards[index].Height;
                HomeCards.Children.Add(controls);
            }
        }
        UpdateResourceSampling();
        UpdateAgentSampling();
        UpdateWeatherSampling();
        UpdateProcessSampling();
        UpdateBrightnessWidget();
        UpdateBatteryWidget();
        UpdateDeckAudio();
        UpdateMediaWidget();
        UpdateHomeAssistantWidget();
        UpdateWebWidgets();
    }

    private double WidgetAreaWidth => Math.Max(HomeCards.MinWidth,
        Math.Floor(HomeScroll.ViewportWidth > 0 ? HomeScroll.ViewportWidth : Math.Max(1, ActualWidth - 40)));

    private MediaWidget CreateMediaWidget()
    {
        var widget = new MediaWidget();
        widget.ContentChanged += QueueWidgetReflow;
        return widget;
    }

    private static WidgetSize WidgetDensity(HomeWidgetKind kind, double width, double height, bool automatic)
    {
        if (automatic)
            return kind == HomeWidgetKind.Agenda || width >= 304 ? WidgetSize.Large :
                width >= 224 ? WidgetSize.Medium : WidgetSize.Small;
        return WidgetGrid.Density(width, height, kind);
    }

    private WidgetCell[] MeasureWidgetLayout(HomeWidget[] widgets, double width, bool wide)
    {
        var measured = new Dictionary<(int Index, int Width), WidgetGrid.Measurement>();
        WidgetGrid.Measurement Fit(int index, int span)
        {
            var key = (index, span);
            if (!measured.TryGetValue(key, out var fit))
                measured[key] = fit = MeasureWidget(widgets[index], renderedWidgetCards[index], width / WidgetGrid.Columns(wide) * span);
            return fit;
        }

        var cells = WidgetGrid.Arrange(widgets, wide, (index, span) => Fit(index, span).Rows, width);
        var rows = cells.Select(cell => cell.Y + cell.Height).DefaultIfEmpty().Max() + (widgetDraft is null ? 0 : 4);
        if (HomeCards.RowDefinitions.Count != rows)
        {
            HomeCards.RowDefinitions.Clear();
            EnsureWidgetRows(rows);
        }
        renderedWidgetCells = cells;
        var alignedHeights = cells.Select((cell, index) => (cell, index)).Where(item => item.cell.AlignRow)
            .GroupBy(item => item.cell.Y)
            .ToDictionary(row => row.Key, row => row.Max(item => Fit(item.index, item.cell.Width).Height));
        for (var index = 0; index < cells.Length; index++)
        {
            var cell = cells[index];
            var widget = widgets[index];
            var card = renderedWidgetCards[index];
            var cardWidth = width / WidgetGrid.Columns(wide) * cell.Width - 8;
            var gridHeight = WidgetRowHeight * cell.Height - 8;
            var height = cell.AlignRow ? alignedHeights[cell.Y]
                : cell.AutoHeight ? Fit(index, cell.Width).Height : double.NaN;
            var visibleHeight = double.IsNaN(height) ? gridHeight : height;
            var density = WidgetDensity(widget.Kind, cardWidth, visibleHeight, cell.AutoHeight);
            ApplyWidgetDensity(widget.Kind, density, cardWidth, render: true);
            if (widget.Kind == HomeWidgetKind.Agents) FitAgents(cardWidth, visibleHeight, cell.AutoHeight);
            if (card is MediaWidget media) media.ApplySize(cardWidth, visibleHeight, cell.AutoHeight);
            if (widget.Kind == HomeWidgetKind.Weather) FitWeather(cardWidth, visibleHeight, cell.AutoHeight);
            if (widget.Kind == HomeWidgetKind.PcResources) FitResources(cardWidth, visibleHeight);
            card.Height = height;
            card.VerticalAlignment = cell.AutoHeight ? VerticalAlignment.Top : VerticalAlignment.Stretch;
            PositionWidget(card, cell);
        }
        return cells;
    }

    private WidgetGrid.Measurement MeasureWidget(HomeWidget widget, Border card, double slotWidth)
    {
        var width = Math.Max(1, slotWidth - 8);
        ApplyWidgetDensity(widget.Kind, WidgetDensity(widget.Kind, width, 0, automatic: true), width, render: true);
        if (widget.Kind == HomeWidgetKind.Favorites) HomeFavorites.Columns = width >= 320 ? 2 : 1;
        if (widget.Kind == HomeWidgetKind.Audio) ArrangeAudioFields(width);
        if (card is MediaWidget media) media.MeasureForWidth(width);
        if (widget.Kind == HomeWidgetKind.Agents) FitAgents(width, 0, automatic: true);
        if (widget.Kind == HomeWidgetKind.Weather) FitWeather(width, 0, automatic: true);
        if (widget.Kind == HomeWidgetKind.PcResources) FitResources(width, width >= 513 ? 171 : 205);
        var height = card.Height;
        card.Height = double.NaN;
        card.Measure(new Size(slotWidth, double.PositiveInfinity));
        var natural = Math.Max(0, card.DesiredSize.Height - card.Margin.Top - card.Margin.Bottom);
        card.Height = height;
        var minimum = widget.Kind switch
        {
            HomeWidgetKind.Note => 72, HomeWidgetKind.Media => 64, HomeWidgetKind.Clock => 112,
            HomeWidgetKind.Brightness => 176, HomeWidgetKind.Processes => 192,
            HomeWidgetKind.Audio => WidgetGrid.MinimumHeightAtWidth(widget.Kind, width),
            HomeWidgetKind.Agents => agentMinimumMeasuredHeight,
            HomeWidgetKind.NaverMap => 232, HomeWidgetKind.SmartThings => 112,
            HomeWidgetKind.HomeAssistant => 129,
            HomeWidgetKind.PcResources when width >= 513 && lastSnapshot is not null => 171,
            _ => 72
        };
        var maximum = widget.Kind switch
        {
            HomeWidgetKind.Note => 216, HomeWidgetKind.Weather => 340, HomeWidgetKind.PcResources => 360,
            HomeWidgetKind.HomeAssistant => 440,
            HomeWidgetKind.WakeOnLan => 280,
            _ => 304
        };
        var fitted = (int)Math.Ceiling(Math.Clamp(natural, minimum, maximum));
        var visible = natural <= fitted + 1 ? 1 : fitted / natural;
        double information = widget.Kind switch
        {
            HomeWidgetKind.Note => string.IsNullOrWhiteSpace(widget.NoteText) ? 0 : 6 * visible,
            HomeWidgetKind.Weather when forecast is { } data =>
                (weatherSize == WidgetSize.Large && data.Daily.Length > 0 ? 4.5 : 0) +
                (weatherShowHourly ? 0.5 * Math.Min(weatherHourCount, data.Hourly.Length) : 0),
            HomeWidgetKind.Agents => AgentInformation(widget.AgentProviders ?? AgentProvider.All) * visible,
            HomeWidgetKind.PcResources => lastSnapshot is null ? 0 : (width >= 460 ? 6 : 3) * visible,
            HomeWidgetKind.Favorites => HomeFavorites.Children.Count * visible,
            _ => visible
        };
        return new(Math.Max(WidgetGrid.MinimumHeight, (int)Math.Ceiling((fitted + 8) / WidgetRowHeight)), information, fitted);
    }

    private double AgentInformation(AgentProvider providers)
    {
        var quota = (providers.HasFlag(AgentProvider.Codex) && lastCodex is { Limits.Length: > 0 } ? 3 : 0) +
            (providers.HasFlag(AgentProvider.Claude) && lastClaude is { Limits.Length: > 0 } ? 3 : 0);
        return quota + 2 * (agentPanel?.Children.OfType<StackPanel>().Sum(provider => provider.Children.OfType<Grid>().Count()) ?? 0);
    }

    private void QueueWidgetReflow()
    {
        if (widgetReflowPending || widgetDraft is not null || movingWidget || !panelVisible ||
            HomePage.Visibility != Visibility.Visible || !renderedWidgetCells.Any(cell => cell.AutoHeight)) return;
        widgetReflowPending = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
        {
            widgetReflowPending = false;
            if (widgetDraft is not null || movingWidget || !panelVisible || HomePage.Visibility != Visibility.Visible) return;
            MeasureWidgetLayout(EditedWidgets, WidgetAreaWidth, IsWideHomeLayout(WidgetAreaWidth));
        });
    }

    private void RecommendWidgets_Click(object sender, RoutedEventArgs e)
    {
        if (widgetDraft is not { } widgets) return;
        var width = WidgetAreaWidth;
        var wide = IsWideHomeLayout(width);
        var slots = WidgetGrid.Recommend(widgets, wide, renderedWidgetCells,
            (index, span) => MeasureWidget(widgets[index], renderedWidgetCards[index], width / WidgetGrid.Columns(wide) * span), width);
        if (slots is null) { RenderHome(); HomeWidgetNotice.Text = WidgetSpaceError; return; }
        StageHomeWidgets(widgets.Select((widget, index) => wide ? widget with { WideCell = slots[index] } :
            widget with { NarrowCell = slots[index] }).ToArray());
        HomeScroll.ScrollToTop();
    }

    private void UpdateMediaWidget() => mediaWidget?.SetActive(IsLoaded && panelVisible &&
        HomePage.Visibility == Visibility.Visible && mediaWidget.Parent == HomeCards &&
        widgetDraft is null && !editingLayout);

    private HomeAssistantWidget GetHomeAssistantWidget(Guid? tabId, HomeWidget widget)
    {
        if (homeAssistantWidget is null)
        {
            homeAssistantWidget = new HomeAssistantWidget(store.HomeAssistantProfilePath);
            homeAssistantWidget.ContentChanged += QueueWidgetReflow;
        }
        homeAssistantWidget.SetSelection(tabId, widget.DeviceTiles, widget.DeviceCards, (tiles, cards) =>
        {
            var tab = tabId is { } id ? userTabs.FirstOrDefault(item => item.Id == id) : null;
            if (tabId is not null && tab is null) return;
            var next = (tab?.Widgets ?? homeWidgets).Select(item => item.Kind == HomeWidgetKind.HomeAssistant
                ? item with { DeviceTiles = tiles, DeviceCards = cards } : item).ToArray();
            if (tab is not null) SaveUserTabWidgets(tab, next);
            else { store.SaveHomeWidgets(next); homeWidgets = next; }
            RenderHome();
        });
        return homeAssistantWidget;
    }

    private void UpdateHomeAssistantWidget() => homeAssistantWidget?.SetActive(IsLoaded && panelVisible &&
        HomePage.Visibility == Visibility.Visible && homeAssistantWidget.Parent == HomeCards && widgetDraft is null &&
        settingsSection is null && !editingLayout);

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
                ? homeWidgets.Any(widget => widget.Kind == kind) ||
                    userTabs.Any(saved => saved.Widgets.Any(widget => widget.Kind == kind))
                : (browser.TabId == Guid.Empty
                    ? homeWidgets.Any(widget => widget.Kind == kind)
                    : userTabs.Any(saved => saved.Id == browser.TabId && saved.Widgets.Any(widget => widget.Kind == kind))) &&
                  (HomePage.Visibility != Visibility.Visible || (tab?.Id ?? Guid.Empty) == browser.TabId);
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

    private static HomeWidgetKind[] AvailableWidgetKinds(HomeWidget[] widgets) => Enum.GetValues<HomeWidgetKind>()
        .Where(kind => kind == HomeWidgetKind.Note || widgets.All(widget => widget.Kind != kind))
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
            : new HomeWidget(picked, FullWidth: WebWidgetSite.Supports(picked) || picked == HomeWidgetKind.HomeAssistant);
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
        HomeWidgetKind.PcResources => "PC Status",
        HomeWidgetKind.Agents => "AI Usage",
        HomeWidgetKind.Weather => "날씨",
        HomeWidgetKind.Processes => "프로세스",
        HomeWidgetKind.Brightness => "화면 밝기",
        HomeWidgetKind.Batteries => "무선 기기 배터리",
        HomeWidgetKind.Audio => "기본 오디오 장치",
        HomeWidgetKind.Media => "미디어",
        HomeWidgetKind.HomeAssistant => "Home Assistant",
        HomeWidgetKind.WakeOnLan => "Wake-on-LAN",
        _ => WebWidgetSite.For(kind).Title
    };

    private static (FrameworkElement Glyph, string Description) WidgetPresentation(HomeWidgetKind kind, double size)
    {
        if (WebWidgetSite.Find(kind) is { } site) return (DayBoxIcons.Draw(site.Symbol, size), site.Description);
        if (kind == HomeWidgetKind.Weather) return (DayBoxIcons.Draw(DayBoxIcons.WeatherSun, size), "현재 위치의 기온과 시간별·주간 예보를 표시합니다.");
        if (kind == HomeWidgetKind.Brightness) return (DayBoxIcons.Draw(DayBoxIcons.WeatherSun, size), "연결된 화면의 밝기와 밝기 단축키를 설정합니다.");
        if (kind == HomeWidgetKind.Batteries) return (DayBoxIcons.Draw(DayBoxIcons.Battery, size), "연결된 무선 기기의 배터리 잔량을 표시합니다.");
        if (kind == HomeWidgetKind.Audio) return (DayBoxIcons.Draw(DayBoxIcons.Headphones, size), "기본 스피커와 마이크를 선택합니다.");
        if (kind == HomeWidgetKind.Media) return (DayBoxIcons.Draw(DayBoxIcons.Headphones, size), "재생 상태와 YouTube 바로가기를 표시합니다.");
        if (kind == HomeWidgetKind.HomeAssistant) return (DayBoxIcons.Draw(WebWidgetSite.For(HomeWidgetKind.SmartThings).Symbol, size), "연결된 조명·가전·센서 상태와 제어를 표시합니다.");
        if (kind == HomeWidgetKind.WakeOnLan) return (DayBoxIcons.Draw(DayBoxIcons.Power, size), "같은 네트워크의 PC를 켭니다.");
        if (kind == HomeWidgetKind.Clock) return (DayBoxIcons.Draw(DayBoxIcons.Clock, size), "현재 날짜와 시간을 초 단위로 표시합니다.");
        var (icon, description) = kind switch
        {
            HomeWidgetKind.Agenda => ("calendar", "오늘 일정과 전체 목록을 확인합니다."),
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
