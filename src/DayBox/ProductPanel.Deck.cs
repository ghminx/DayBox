using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private List<DeckEntry>? deckDraft;
    private int deckColumns;
    private readonly DispatcherTimer homeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<Action<IReadOnlyList<DeckAppWindows.Window>>> deckAppIndicators = [];
    private DateTime agendaRefreshedAt;
    private bool manageDeck;
    private bool panelVisible = true;
    private WidgetSize? agendaSize;
    private WidgetSize? clockSize;
    private WidgetSize favoritesSize;

    private void InitializeDeckAndHome()
    {
        homeWidgets = store.ReadHomeWidgets();
        DeckColumnPicker.ItemsSource = new[] { "자동", "1열", "2열", "3열", "4열", "5열", "6열" };
        DeckColumnPicker.SelectionChanged += (_, _) => { if (manageDeck) UpdateDeckAndHomeLayout(); };
        DeckTiles.PreviewDragOver += DeckExternalDragOver;
        DeckTiles.PreviewDragLeave += (_, _) => DeckBoardOutline.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "OutlineBrush");
        DeckTiles.PreviewDrop += DeckExternalDrop;
        InitializeDeckDrag();
        homeTimer.Tick += (_, _) =>
        {
            if (DeckPage.Visibility == Visibility.Visible) RefreshDeckAppIndicators();
            else UpdateHomeTime();
        };
        HomeFavoritesCard.SizeChanged += (_, e) => HomeFavorites.Columns = e.NewSize.Width >= 320 ? 2 : 1;
        Loaded += (_, _) => UpdateResourceSampling();
        Unloaded += (_, _) => StopResourceSampling();
        Dispatcher.ShutdownStarted += (_, _) => StopResourceSampling();
        Loaded += (_, _) => UpdateAgentSampling();
        Unloaded += (_, _) => StopAgentSampling();
        Dispatcher.ShutdownStarted += (_, _) => StopAgentSampling();
        Loaded += (_, _) => UpdateProcessSampling();
        Unloaded += (_, _) => processWidget?.SetActive(false);
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateProcessSampling();
        Loaded += (_, _) => UpdateBrightnessWidget();
        Unloaded += (_, _) => brightnessWidget?.SetActive(false);
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateBrightnessWidget();
        Loaded += (_, _) => UpdateNetworkWidget();
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateNetworkWidget();
        Loaded += (_, _) => UpdateBatteryWidget();
        Unloaded += (_, _) => batteryWidget?.SetActive(false);
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateBatteryWidget();
        Loaded += (_, _) => UpdateMediaWidget();
        Loaded += (_, _) => UpdateHomeAssistantWidget();
        Unloaded += (_, _) => homeAssistantWidget?.SetActive(false);
        LayoutEditor.IsVisibleChanged += (_, _) => { UpdateMediaWidget(); UpdateHomeAssistantWidget(); UpdateDeckAudio(); };
        Dispatcher.ShutdownStarted += (_, _) =>
        {
            processWidget?.SetActive(false);
            batteryWidget?.SetActive(false);
            networkWidget?.SetActive(false);
            homeAssistantWidget?.SetActive(false);
        };
        InitializeDeckAudio();
        InitializeWeather();
        HomeScroll.ScrollChanged += (_, e) =>
        {
            if (e.ViewportWidthChange == 0 || e.ViewportWidth <= 0 || movingWidget || HomePage.Visibility != Visibility.Visible) return;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                if (!movingWidget && HomePage.Visibility == Visibility.Visible && HomeCards.Width != WidgetAreaWidth)
                    RenderHome();
            });
        };
    }

    internal void SetPanelVisible(bool visible)
    {
        if (!visible) FinishStickyNoteEdit();
        panelVisible = visible;
        if (!visible) { TabPicker.IsOpen = false; dayList?.Window.Close(); ResetDeckDragLayout(); }
        if (visible && HomePage.Visibility == Visibility.Visible) UpdateHomeTime(refreshAgenda: true);
        UpdateHomeTimer();
    }

    private void UpdateHomeTimer()
    {
        UpdateHomeTick();
        UpdateHomeWidgetActivity();
    }

    private void UpdateHomeWidgetActivity()
    {
        UpdateResourceSampling();
        UpdateAgentSampling();
        UpdateWeatherSampling();
        UpdateProcessSampling();
        UpdateBrightnessWidget();
        UpdateBatteryWidget();
        UpdateNetworkWidget();
        UpdateDeckAudio();
        UpdateMediaWidget();
        UpdateHomeAssistantWidget();
    }

    private void UpdateHomeTick()
    {
        var clockVisible = HomeClockCard.Parent is not null;
        var deckVisible = DeckPage.Visibility == Visibility.Visible && !manageDeck && deckAppIndicators.Count > 0;
        homeTimer.Interval = TimeSpan.FromSeconds(deckVisible ? 2 : clockVisible ? 1 : 15);
        homeTimer.IsEnabled = panelVisible && (deckVisible || HomePage.Visibility == Visibility.Visible &&
            (clockVisible || HomeAgendaCard.Parent is not null));
    }

    private void UpdateDeckAndHomeLayout()
    {
        var capacity = Math.Max(1, (int)((ActualWidth - 44) / 136));
        var preferred = manageDeck ? DeckColumnPicker.SelectedIndex : deckColumns;
        var columns = preferred > 0 ? Math.Min(preferred, capacity) : capacity;
        if (DeckTiles.ColumnDefinitions.Count != columns) ArrangeDeckTiles(columns);
    }

    private void RenderHome()
    {
        var tab = ActiveUserTab;
        HomeHeading.Text = tab?.Name ?? "Home";
        HomeHeading.ToolTip = tab?.Name;
        LayoutHomeWidgets();
        UpdateHomeTick();
    }

    private void RenderHomeFavorites()
    {
        var entries = store.ReadDeck().Where(entry => entry.Favorite).ToList();
        NoFavorites.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HomeFavorites.Children.Clear();
        var visibleCount = favoritesSize == WidgetSize.Small ? 2 : 4;
        foreach (var entry in entries.Take(visibleCount)) HomeFavorites.Children.Add(RunTile(entry));
    }

    private void ApplyWidgetDensity(HomeWidgetKind kind, WidgetSize size, bool render)
    {
        switch (kind)
        {
            case HomeWidgetKind.Agenda when agendaSize != size:
                agendaSize = size;
                WidgetAgendaTitle.Content = DayBoxIcons.WidgetLabel(size == WidgetSize.Small ? "다음 일정" : "오늘 일정",
                    DayBoxIcons.Calendar, HomeWidgetKind.Agenda);
                if (render) RenderHomeAgenda(DateTime.Now);
                break;
            case HomeWidgetKind.Clock when clockSize != size:
                clockSize = size;
                if (render) UpdateHomeTime();
                break;
            case HomeWidgetKind.Favorites when favoritesSize != size:
                favoritesSize = size;
                if (render) RenderHomeFavorites();
                break;
        }
    }

    private void UpdateHomeTime(bool refreshAgenda = false)
    {
        var now = DateTime.Now;
        if (HomeClockCard.Parent is not null)
        {
            ClockHourMinute.Text = now.ToString("HH:mm", Korean);
            ClockSeconds.Text = now.ToString(":ss", Korean);
            WidgetClock.FontSize = clockSize == WidgetSize.Large ? 43 : 31;
            ClockSeconds.FontSize = Math.Round(WidgetClock.FontSize * .54);
            WidgetClockDate.Text = now.ToString("yyyy년 M월 d일 dddd", Korean);
        }
        if (refreshAgenda || now < agendaRefreshedAt || now.Date != agendaRefreshedAt.Date ||
            now - agendaRefreshedAt >= TimeSpan.FromSeconds(15))
            RenderHomeAgenda(now);
        if (refreshAgenda == false && agendaRefreshedAt == now) QueueWidgetReflow();
    }

    private void RenderHomeAgenda(DateTime now)
    {
        agendaRefreshedAt = now;
        if (HomeAgendaCard.Parent is null) return;
        var today = now.Date;
        HomeAgenda.Children.Clear();
        TodayAgendaButton.Tag = today;
        if (agendaSize == WidgetSize.Small)
        {
            var upcoming = store.ReadNextSchedule(now);
            TodayAgendaButton.Content = "일정 보기";
            TodayAgendaButton.Visibility = upcoming is null ? Visibility.Collapsed : Visibility.Visible;
            if (upcoming is null)
            {
                HomeAgenda.Children.Add(Detail("예정된 일정이 없습니다."));
                return;
            }

            TodayAgendaButton.Tag = upcoming.Start.Date;
            var starts = upcoming.AllDay ? "종일" : upcoming.Start.ToString("HH:mm", Korean);
            if (upcoming.Start.Date != today) starts = $"{upcoming.Start.Month}/{upcoming.Start.Day} {starts}";
            var remaining = TimeSpan.FromMinutes(Math.Ceiling((upcoming.Start - now).TotalMinutes));
            var countdown = remaining.Days > 0 ? $"{remaining.Days}일 남음" :
                remaining.Hours > 0 ? $"{remaining.Hours}시간 {remaining.Minutes}분 남음" : $"{remaining.Minutes}분 남음";
            var label = Detail($"{starts} · {countdown}");
            label.FontSize = 12;
            label.Margin = new Thickness(0, 0, 0, 3);
            var content = new StackPanel { Children = { label, new TextBlock
            {
                Text = upcoming.Text.Split('\n', 2)[0].TrimEnd(), TextTrimming = TextTrimming.CharacterEllipsis,
                FontWeight = FontWeights.SemiBold
            } } };
            var card = new Border { Child = content, Padding = new Thickness(7, 4, 7, 4),
                CornerRadius = new CornerRadius(6), ToolTip = Describe(upcoming, upcoming.Start.Date) };
            card.SetResourceReference(Border.BackgroundProperty, "SelectionBrush");
            HomeAgenda.Children.Add(card);
            return;
        }
        var items = store.ReadSchedules(today, today.AddDays(1));
        if (items.Count == 0) HomeAgenda.Children.Add(Detail("오늘 등록된 일정이 없습니다."));
        var visibleCount = agendaSize == WidgetSize.Large ? 3 : 2;
        var rowGap = agendaSize == WidgetSize.Large ? 5 : 2;
        foreach (var item in items.Take(visibleCount))
        {
            var row = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            var badge = new Border { Child = row, Margin = new Thickness(0, HomeAgenda.Children.Count == 0 ? 0 : rowGap, 0, 0),
                Padding = new Thickness(7, 4, 7, 4),
                MinHeight = 26, CornerRadius = new CornerRadius(6), ToolTip = Describe(item, today) };
            badge.SetResourceReference(Border.BackgroundProperty, item == items[0] ? "SelectionBrush" : "PanelBrush");
            var time = new TextBlock
            {
                Text = item.AllDay ? "종일" : item.Start.Date == today ? item.Start.ToString("HH:mm", Korean) : "계속",
                Width = 42
            };
            time.SetResourceReference(ForegroundProperty, item == items[0] ? "AccentBrush" : "MutedBrush");
            row.Children.Add(time);
            row.Children.Add(new TextBlock { Text = item.Text.Split('\n', 2)[0].TrimEnd(), TextTrimming = TextTrimming.CharacterEllipsis });
            HomeAgenda.Children.Add(badge);
        }
        TodayAgendaButton.Content = items.Count > visibleCount ? $"외 {items.Count - visibleCount}건" : "일정 보기";
        TodayAgendaButton.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static TextBlock Detail(string text)
    {
        var detail = new TextBlock { Text = text.Split('\n')[0].TrimEnd(), TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = text, Margin = new Thickness(0, 0, 0, 4) };
        detail.SetResourceReference(ForegroundProperty, "MutedBrush");
        return detail;
    }

    private void RenderDeck()
    {
        ClearDeckDrag();
        if (!manageDeck) deckColumns = store.ReadDeckPreferences().Columns;
        UpdateDeckAndHomeLayout();
        var entries = deckDraft ?? store.ReadDeck();
        EmptyDeck.Visibility = entries.Count == 0 && !manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckTitle.Text = manageDeck ? "Deck 설정" : "Deck";
        DeckTitle.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckSettingsButton.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckEditToolbar.Visibility = manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckHeader.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckBoardOutline.Visibility = manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckTiles.AllowDrop = manageDeck;
        DeckTiles.Margin = new Thickness(manageDeck ? 7 : 0);
        DeckTiles.Children.Clear();
        deckAppIndicators.Clear();
        for (int index = 0; index < entries.Count; index++)
            DeckTiles.Children.Add(manageDeck ? EditTile(entries[index], index) : RunTile(entries[index], centered: true));
        if (manageDeck)
        {
            var add = CommandButton("버튼 추가", "버튼 추가", () => EditButton(deckDraft!.Count));
            DayBoxIcons.SetButtonLabel(add, "버튼 추가", DayBoxIcons.Plus);
            add.SetResourceReference(StyleProperty, "AddDeckTile");
            DeckTiles.Children.Add(add);
        }
        ArrangeDeckTiles(Math.Max(1, DeckTiles.ColumnDefinitions.Count));
        RefreshDeckAppIndicators();
        UpdateHomeTick();
    }

    private void RefreshDeckAppIndicators()
    {
        if (!panelVisible || manageDeck || DeckPage.Visibility != Visibility.Visible || deckAppIndicators.Count == 0) return;
        var windows = DeckAppWindows.Read();
        foreach (var refresh in deckAppIndicators) refresh(windows);
    }

    private void DeckExternalDragOver(object sender, DragEventArgs e)
    {
        if (!manageDeck || deckDrag is not null) return;
        e.Effects = e.Data.GetFormats(false).Any(format => format == DataFormats.FileDrop ||
            DeckUrlFormats.Contains(format) || format == DataFormats.UnicodeText) ? ExternalDeckEffect(e) : DragDropEffects.None;
        DeckBoardOutline.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,
            e.Effects == DragDropEffects.None ? "OutlineBrush" : "FocusBrush");
        e.Handled = true;
    }

    private static readonly string[] DeckUrlFormats = ["text/uri-list", "UniformResourceLocatorW", "UniformResourceLocator", "text/x-moz-url"];

    private static DragDropEffects ExternalDeckEffect(DragEventArgs e) => e.AllowedEffects.HasFlag(DragDropEffects.Copy) ?
        DragDropEffects.Copy : e.AllowedEffects & DragDropEffects.Link;

    private void DeckExternalDrop(object sender, DragEventArgs e)
    {
        if (!manageDeck || deckDrag is not null || deckDraft is not { } draft) return;
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        DeckBoardOutline.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "OutlineBrush");
        List<DeckEntry> entries = [];
        var skipped = 0;
        try
        {
            var formats = e.Data.GetFormats(false);
            var files = formats.Contains(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop, false) as string[] ?? [] : [];
            foreach (var file in files)
            {
                var entry = DeckDrop.FromPath(file);
                if (entry is { Action: DeckAction.App } && Path.GetExtension(entry.Target).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                    entry = entry with { Icon = DeckIconImage.FromProgram(entry.Target) };
                Add(entry);
            }
            var urlFormat = DeckUrlFormats.FirstOrDefault(format => formats.Contains(format)) ??
                (files.Length == 0 && formats.Contains(DataFormats.UnicodeText) ? DataFormats.UnicodeText : null);
            if (urlFormat is not null)
            {
                var content = e.Data.GetData(urlFormat, false);
                var urls = content switch
                {
                    string data => data,
                    MemoryStream stream when urlFormat is "UniformResourceLocatorW" or "text/x-moz-url" => Encoding.Unicode.GetString(stream.ToArray()),
                    MemoryStream stream => Encoding.UTF8.GetString(stream.ToArray()),
                    _ => ""
                };
                var lines = urls.Trim('\0', '\uFEFF').Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                foreach (var url in urlFormat == "text/uri-list" ? lines.Where(line => !line.StartsWith('#')) : lines.Take(1))
                    Add(DeckDrop.FromUrl(url.TrimEnd('\0')));
            }
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or IOException or ArgumentException)
        {
            skipped++;
        }

        if (entries.Count > 0)
        {
            draft.AddRange(entries);
            e.Effects = ExternalDeckEffect(e);
            RenderDeck();
        }
        DeckNotice.SetResourceReference(TextBlock.ForegroundProperty, entries.Count > 0 ? "MutedBrush" : "ErrorBrush");
        DeckNotice.Text = entries.Count > 0
            ? $"{entries.Count}개 추가. 적용을 누르면 저장됩니다." + (skipped > 0 ? $" 지원하지 않거나 읽을 수 없는 대상 {skipped}개 제외." : "")
            : "로컬 파일·폴더 또는 HTTP(S) 웹 주소를 놓아 주세요.";

        void Add(DeckEntry? tile)
        {
            if (tile is not null) entries.Add(tile);
            else skipped++;
        }
    }

    private void ArrangeDeckTiles(int columns)
    {
        if (deckDrag is { Settling: true }) { RenderDeck(); return; }
        ClearDeckDrag();
        DeckTiles.ColumnDefinitions.Clear();
        DeckTiles.RowDefinitions.Clear();
        for (var column = 0; column < columns; column++) DeckTiles.ColumnDefinitions.Add(new ColumnDefinition());
        for (var index = 0; index < DeckTiles.Children.Count; index++)
        {
            if (index % columns == 0) DeckTiles.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var tile = DeckTiles.Children[index];
            Grid.SetRow(tile, index / columns);
            Grid.SetColumn(tile, index % columns);
            Grid.SetColumnSpan(tile, manageDeck && index == DeckTiles.Children.Count - 1 ? columns - index % columns : 1);
        }
    }

    private Button EditTile(DeckEntry entry, int index)
    {
        var tile = TileButton(entry, centered: true, out _);
        tile.Cursor = Cursors.Hand;
        tile.Click += (_, _) => { if (deckDrag is null) EditButton(index); };
        (Point Pointer, Point Grip)? start = null;
        (TouchDevice Device, Point Pointer, Point Grip)? touchStart = null;
        tile.PreviewMouseLeftButtonDown += (_, e) => start = (e.GetPosition(DeckDragOverlay), e.GetPosition(tile));
        tile.PreviewMouseLeftButtonUp += (_, _) => start = null;
        tile.PreviewMouseMove += (_, e) =>
        {
            if (deckDrag is not null || e.LeftButton != MouseButtonState.Pressed || start is not { } origin ||
                touchStart.HasValue && e.StylusDevice is not null) return;
            var position = e.GetPosition(DeckDragOverlay);
            if (!PassedDragThreshold(position - origin.Pointer)) return;
            start = null;
            e.Handled = true;
            tile.ReleaseMouseCapture();
            BeginDeckDrag(tile, index, origin.Grip, position);
        };
        tile.PreviewTouchDown += (_, e) => touchStart ??= (e.TouchDevice,
            e.GetTouchPoint(DeckDragOverlay).Position, e.GetTouchPoint(tile).Position);
        tile.PreviewTouchUp += (_, e) => { if (touchStart?.Device == e.TouchDevice) touchStart = null; };
        tile.LostTouchCapture += (_, e) => { if (touchStart?.Device == e.TouchDevice) touchStart = null; };
        tile.PreviewTouchMove += (_, e) =>
        {
            if (deckDrag is not null || touchStart is not { } touch || touch.Device != e.TouchDevice) return;
            var position = e.GetTouchPoint(DeckDragOverlay).Position;
            if (!PassedDragThreshold(position - touch.Pointer)) return;
            touchStart = null;
            start = null;
            e.Handled = true;
            tile.ReleaseMouseCapture();
            BeginDeckDrag(tile, index, touch.Grip, position, touch.Device);
        };
        tile.PreviewKeyDown += (_, e) =>
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (Keyboard.Modifiers != ModifierKeys.Alt || key is not (Key.Left or Key.Right)) return;
            MoveDeckTile(index, index + (key == Key.Left ? -1 : 1));
            e.Handled = true;
        };
        var menu = new ContextMenu();
        var delete = new MenuItem { Header = "삭제" };
        delete.Click += (_, _) => { deckDraft!.RemoveAt(index); RenderDeck(); };
        menu.Items.Add(delete);
        tile.ContextMenu = menu;
        return tile;
    }

    private void MoveDeckTile(int from, int to)
    {
        if (deckDrag is not null || !ReorderDeckDraft(from, to)) return;
        RenderDeck();
        ((Button)DeckTiles.Children[to]).Focus();
    }

    private bool ReorderDeckDraft(int from, int to)
    {
        if (deckDraft is not { } entries || from == to || from < 0 || from >= entries.Count || to < 0 || to >= entries.Count) return false;
        var entry = entries[from];
        entries.RemoveAt(from);
        entries.Insert(to, entry);
        return true;
    }

    private Button RunTile(DeckEntry entry, bool centered = false)
    {
        var button = TileButton(entry, centered, out var status);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var originalToolTip = button.ToolTip;
        var launch = DeckTarget.CanOpen(entry.Action) || entry.Action == DeckAction.Project;
        var identity = centered ? DeckAppWindows.Resolve(entry) : null;
        var running = false;
        var showingResult = false;
        int latestRequest = 0;
        if (identity is not null)
            deckAppIndicators.Add(windows =>
            {
                var detected = DeckAppWindows.Find(windows, identity) is not null;
                if (running == detected) return;
                running = detected;
                AutomationProperties.SetName(button, running ? $"{entry.Name} · 실행 중" : entry.Name);
                if (!showingResult) ResetStatus();
            });
        button.Click += async (_, _) =>
        {
            if (identity is null || DeckAppWindows.Find(DeckAppWindows.Read(), identity) is null)
            {
                await Run(() => DeckRunner.RunAsync(entry));
                return;
            }
            if (identity.SingleWindow)
            {
                await Run(() => Task.FromResult(FocusExisting()));
                return;
            }
            var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            var focus = new MenuItem { Header = "기존 창으로 전환" };
            focus.Click += async (_, _) => await Run(() => Task.FromResult(FocusExisting()));
            var open = new MenuItem { Header = "새로 열기" };
            open.Click += async (_, _) => await Run(() => Task.FromResult(new DeckRunResult(
                DeckRunner.Open(entry.Action, entry.Target, identity.VisualStudioCode))));
            menu.Items.Add(focus);
            menu.Items.Add(open);
            menu.IsOpen = true;
        };
        return button;

        DeckRunResult FocusExisting()
        {
            var current = DeckAppWindows.Find(DeckAppWindows.Read(), identity!);
            return current is null ? new("기존 창을 찾을 수 없습니다.", true) : DeckAppWindows.Activate(current);
        }

        async Task Run(Func<Task<DeckRunResult>> action)
        {
            if (!button.IsEnabled) return;
            int request = ++latestRequest;
            var clear = false;
            button.IsEnabled = false;
            try
            {
                var result = await action();
                showingResult = true;
                SetStatus(result.Message, result.HasError ? "ErrorBrush" : "SuccessBrush");
                clear = launch && !result.HasError;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or ArgumentException)
            {
                showingResult = true;
                SetStatus(ex.Message, "ErrorBrush");
            }
            finally
            {
                button.IsEnabled = true;
            }

            if (!clear) return;
            await Task.Delay(2000);
            if (request != latestRequest) return;
            showingResult = false;
            ResetStatus();
        }

        void ResetStatus()
        {
            SetStatus(running ? "● 실행 중" : DeckDescription(entry), running ? "SuccessBrush" : "MutedBrush");
            button.ToolTip = originalToolTip;
            AutomationProperties.SetHelpText(button, "");
        }

        void SetStatus(string message, string brush)
        {
            status.Text = message;
            status.SetResourceReference(ForegroundProperty, brush);
            button.ToolTip = message;
            AutomationProperties.SetHelpText(button, message);
        }
    }

    private static string DeckDescription(DeckEntry entry) => entry.LaunchTargets is { } targets
        ? $"프로젝트 런처 · 대상 {targets.Length}개" : DeckDialogs.ActionName(entry.Action);

    private static Button TileButton(DeckEntry entry, bool centered, out TextBlock status)
    {
        Panel row = centered ? new StackPanel() : new DockPanel();
        var icon = DeckDialogs.Icon(entry, centered ? 30 : 25, tile: centered);
        icon.Margin = centered ? new Thickness(0, 0, 0, 5) : new Thickness(0, 0, 6, 0);
        if (centered) icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(icon);
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var heading = new TextBlock { Text = entry.Name, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = centered ? TextAlignment.Center : TextAlignment.Left };
        label.Children.Add(heading);
        // 복원된 타일을 표시할 때 공유 경로 확인으로 Windows 인증 요청이 발생하는 상황 방지
        status = new TextBlock { Text = DeckDescription(entry), FontSize = 11,
            TextWrapping = centered ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = FontWeights.Normal, Margin = new Thickness(0, 3, 0, 0), TextAlignment = heading.TextAlignment };
        status.SetResourceReference(ForegroundProperty, "MutedBrush");
        label.Children.Add(status);
        row.Children.Add(label);
        var button = new Button { Content = row, ToolTip = entry.Target.Length == 0 ? entry.Name : entry.Target,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, MinHeight = centered ? 102 : 42,
            Margin = new Thickness(centered ? 3 : 2), Padding = new Thickness(centered ? 8 : 4) };
        if (centered)
        {
            button.Background = DeckDialogs.TileFill(entry.Color);
            button.BorderBrush = DeckDialogs.TileTint(entry.Color, "OutlineBrush", .30);
        }
        AutomationProperties.SetName(button, entry.Name);
        return button;
    }

    private static Button CommandButton(string label, string accessibleName, Action click)
    {
        var button = CalendarDialogs.DialogButton(label, click);
        button.Margin = new Thickness(2);
        button.MinWidth = 0;
        button.ToolTip = accessibleName;
        AutomationProperties.SetName(button, accessibleName);
        return button;
    }

    private void EditButton(int index)
    {
        if (deckDraft is not { } entries || DeckDialogs.Edit(index == entries.Count ? null : entries[index]) is not { } value) return;
        if (index == entries.Count) entries.Add(value);
        else entries[index] = value;
        DeckNotice.Text = "";
        RenderDeck();
    }

    private void ApplyDeck_Click(object sender, RoutedEventArgs e)
    {
        DeckNotice.Text = "";
        DeckNotice.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
        if (deckDraft is { } entries && CalendarDialogs.TrySave(DeckNotice,
                () => store.SaveDeckLayout(entries, new DeckPreferences(DeckColumnPicker.SelectedIndex))))
            SelectPanelTab(PanelTab.Deck);
    }

    private void OpenDeckSettings_Click(object sender, RoutedEventArgs e) => OpenDeckSettings();

    internal void OpenDeckSettings()
    {
        if (deckDraft is null)
        {
            deckDraft = store.ReadDeck();
            DeckColumnPicker.SelectedIndex = store.ReadDeckPreferences().Columns;
        }
        manageDeck = true;
        ShowPage(DeckPage, SettingsSection.Deck);
    }

    private void HomeAgenda_Click(object sender, RoutedEventArgs e)
    {
        OpenDayList(TodayAgendaButton.Tag is DateTime date ? date : DateTime.Today);
    }
}
