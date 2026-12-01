using System;
using System.Collections.Generic;
using System.Linq;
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
    private int? draggingDeckTile;
    private int? droppingDeckTile;
    private readonly DispatcherTimer homeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime agendaRefreshedAt;
    private bool manageDeck;
    private bool panelVisible = true;
    private WidgetSize? agendaSize;
    private WidgetSize? clockSize;
    private WidgetSize favoritesSize;

    private void InitializeDeckAndHome()
    {
        homeWidgets = store.ReadHomeWidgets();
        homeTimer.Tick += (_, _) => UpdateHomeTime();
        HomeFavoritesCard.SizeChanged += (_, e) => HomeFavorites.Columns = e.NewSize.Width >= 320 ? 2 : 1;
        Loaded += (_, _) => UpdateResourceSampling();
        Unloaded += (_, _) => StopResourceSampling();
        Dispatcher.ShutdownStarted += (_, _) => StopResourceSampling();
        Loaded += (_, _) => UpdateAgentSampling();
        Unloaded += (_, _) => StopAgentSampling();
        Dispatcher.ShutdownStarted += (_, _) => StopAgentSampling();
        Loaded += (_, _) => UpdateWebWidgets();
        Unloaded += (_, _) => UpdateWebWidgets(false);
        Loaded += (_, _) => UpdateProcessSampling();
        Unloaded += (_, _) => processWidget?.SetActive(false);
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateProcessSampling();
        Loaded += (_, _) => UpdateBrightnessWidget();
        Unloaded += (_, _) => brightnessWidget?.SetActive(false);
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateBrightnessWidget();
        Loaded += (_, _) => UpdateBatteryWidget();
        Unloaded += (_, _) => batteryWidget?.SetActive(false);
        LayoutEditor.IsVisibleChanged += (_, _) => UpdateBatteryWidget();
        Dispatcher.ShutdownStarted += (_, _) =>
        {
            processWidget?.SetActive(false);
            batteryWidget?.SetActive(false);
            foreach (var widget in webWidgets.Values) widget.Dispose();
        };
        SizeChanged += (_, _) => UpdateWebWidgets();
        InitializeDeckAudio();
        InitializeWeather();
        HomeCards.SizeChanged += (_, e) =>
        {
            if (!movingWidget && HomePage.Visibility == Visibility.Visible && e.WidthChanged) RenderHome();
        };
        SizeChanged += (_, e) =>
        {
            if (!movingWidget && HomePage.Visibility == Visibility.Visible && e.HeightChanged) RenderHome();
        };
    }

    internal void SetPanelVisible(bool visible)
    {
        panelVisible = visible;
        if (!visible) TabPicker.IsOpen = false;
        if (visible && HomePage.Visibility == Visibility.Visible) UpdateHomeTime(refreshAgenda: true);
        UpdateHomeTimer();
    }

    private void UpdateHomeTimer()
    {
        UpdateHomeTick();
        UpdateResourceSampling();
        UpdateAgentSampling();
        UpdateWeatherSampling();
        UpdateProcessSampling();
        UpdateBrightnessWidget();
        UpdateBatteryWidget();
        UpdateWebWidgets();
        UpdateDeckAudio();
    }

    private void UpdateHomeTick()
    {
        var clockVisible = HomeClockCard.Parent is not null;
        homeTimer.Interval = TimeSpan.FromSeconds(clockVisible ? 1 : 15);
        homeTimer.IsEnabled = panelVisible && HomePage.Visibility == Visibility.Visible &&
            (clockVisible || HomeAgendaCard.Parent is not null);
    }

    private void UpdateDeckAndHomeLayout()
    {
        var columns = Math.Max(1, (int)((ActualWidth - 44) / 136));
        if (DeckTiles.ColumnDefinitions.Count != columns) ArrangeDeckTiles(columns);
    }

    private void RenderHome()
    {
        var tab = ActiveUserTab;
        HomeHeading.Text = tab?.Name ?? "Home";
        HomeHeading.ToolTip = tab?.Name;
        LayoutHomeWidgets();
        UpdateHomeTime(refreshAgenda: true);
        if (HomeFavoritesCard.Parent is not null) RenderHomeFavorites();
        UpdateHomeTick();
    }

    private void RenderHomeFavorites()
    {
        var entries = store.ReadDeck().Where(entry => entry.Favorite).ToList();
        NoFavorites.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HomeFavorites.Children.Clear();
        var visibleCount = favoritesSize switch { WidgetSize.Small => 2, WidgetSize.Medium => 4, _ => 8 };
        foreach (var entry in entries.Take(visibleCount)) HomeFavorites.Children.Add(RunTile(entry));
    }

    private void ApplyWidgetDensity(HomeWidgetKind kind, WidgetSize size, bool render)
    {
        switch (kind)
        {
            case HomeWidgetKind.Agenda when agendaSize != size:
                agendaSize = size;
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
            case HomeWidgetKind.Agents when agentSize != size:
                agentSize = size;
                RenderAgents();
                break;
            case HomeWidgetKind.PcResources when resourceSize != size:
                resourceSize = size;
                if (lastSnapshot is { } snapshot) RenderResources(snapshot);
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
            var dateFormat = clockSize switch { WidgetSize.Large => "yyyy년 M월 d일 dddd", WidgetSize.Medium => "M월 d일 dddd", _ => "M월 d일" };
            WidgetClockDate.Text = now.ToString(dateFormat, Korean);
        }
        if (refreshAgenda || now < agendaRefreshedAt || now.Date != agendaRefreshedAt.Date ||
            now - agendaRefreshedAt >= TimeSpan.FromSeconds(15))
            RenderHomeAgenda(now);
    }

    private void RenderHomeAgenda(DateTime now)
    {
        agendaRefreshedAt = now;
        if (HomeAgendaCard.Parent is null) return;
        var today = now.Date;
        var items = store.ReadSchedules(today, today.AddDays(1));
        var next = store.ReadNextSchedule(now);
        HomeAgenda.Children.Clear();
        if (items.Count == 0) HomeAgenda.Children.Add(Detail("오늘 등록된 일정이 없습니다."));
        var visibleCount = agendaSize switch { WidgetSize.Small => 1, WidgetSize.Large => 5, _ => 2 };
        foreach (var item in items.Take(visibleCount))
        {
            var row = new DockPanel();
            var badge = new Border { Child = row, Margin = new Thickness(0, 0, 0, 2), Padding = new Thickness(6, 2, 6, 2),
                CornerRadius = new CornerRadius(6), ToolTip = Describe(item, today) };
            badge.SetResourceReference(Border.BackgroundProperty, item.Id == next?.Id ? "SelectionBrush" : "PanelBrush");
            var time = new TextBlock
            {
                Text = item.AllDay ? "종일" : item.Start.Date == today ? item.Start.ToString("HH:mm", Korean) : "계속",
                Width = 42
            };
            time.SetResourceReference(ForegroundProperty, item.Id == next?.Id ? "AccentBrush" : "MutedBrush");
            row.Children.Add(time);
            row.Children.Add(new TextBlock { Text = item.Text.Split('\n', 2)[0].TrimEnd(), TextTrimming = TextTrimming.CharacterEllipsis });
            HomeAgenda.Children.Add(badge);
        }
        TodayAgendaButton.Content = items.Count > visibleCount ? $"일정 보기 · +{items.Count - visibleCount}" : "일정 보기";
        TodayAgendaButton.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        HomeNextSection.Visibility = agendaSize == WidgetSize.Small ? Visibility.Collapsed : Visibility.Visible;
        HomeNextBadge.SetResourceReference(Border.BackgroundProperty, next is null ? "CardBrush" : "SuccessFill");
        HomeNext.SetResourceReference(ForegroundProperty, next is null ? "MutedBrush" : "SuccessBrush");
        HomeNext.Text = next is null ? "예정된 일정이 없습니다." :
            $"{next.Start.ToString(next.AllDay ? "M월 d일" : "M월 d일 HH:mm", Korean)} · {next.Text}";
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
        UpdateDeckAndHomeLayout();
        var entries = deckDraft ?? store.ReadDeck();
        EmptyDeck.Visibility = entries.Count == 0 && !manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckTitle.Text = manageDeck ? "Deck 설정" : "Deck";
        DeckTitle.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckSettingsButton.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckEditHint.Visibility = manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckAudioCard.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckHeader.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckBoardOutline.Visibility = manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckTiles.Margin = new Thickness(manageDeck ? 7 : 0);
        DeckTiles.Children.Clear();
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
    }

    private void ArrangeDeckTiles(int columns)
    {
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
        var outline = tile.BorderBrush;
        tile.Cursor = Cursors.Hand;
        tile.AllowDrop = true;
        tile.Click += (_, _) => EditButton(index);
        Point? start = null;
        tile.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(tile);
        tile.PreviewMouseLeftButtonUp += (_, _) => start = null;
        tile.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || start is not { } origin) return;
            var delta = e.GetPosition(tile) - origin;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            start = null;
            e.Handled = true;
            tile.ReleaseMouseCapture();
            draggingDeckTile = index;
            droppingDeckTile = null;
            try
            {
                if (DragDrop.DoDragDrop(tile, "DayBox.DeckTile", DragDropEffects.Move) == DragDropEffects.Move && droppingDeckTile is { } to)
                    MoveDeckTile(index, to);
            }
            finally { draggingDeckTile = droppingDeckTile = null; }
        };
        tile.DragOver += (_, e) =>
        {
            e.Effects = draggingDeckTile is { } from && from != index ? DragDropEffects.Move : DragDropEffects.None;
            if (e.Effects == DragDropEffects.Move) tile.SetResourceReference(BorderBrushProperty, "SuccessBrush");
            e.Handled = true;
        };
        tile.DragLeave += (_, _) => tile.BorderBrush = outline;
        tile.Drop += (_, e) =>
        {
            if (draggingDeckTile is { } from && from != index)
            {
                droppingDeckTile = index;
                e.Effects = DragDropEffects.Move;
            }
            else e.Effects = DragDropEffects.None;
            e.Handled = true;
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
        if (deckDraft is not { } entries || from == to || from < 0 || from >= entries.Count || to < 0 || to >= entries.Count) return;
        var entry = entries[from];
        entries.RemoveAt(from);
        entries.Insert(to, entry);
        RenderDeck();
        ((Button)DeckTiles.Children[to]).Focus();
    }

    private static Button RunTile(DeckEntry entry, bool centered = false)
    {
        var button = TileButton(entry, centered, out var status);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        button.Click += async (_, _) =>
        {
            if (!button.IsEnabled) return;
            button.IsEnabled = false;
            try
            {
                var result = await DeckRunner.RunAsync(entry);
                status.Text = result.Message;
                status.SetResourceReference(ForegroundProperty, result.HasError ? "ErrorBrush" : "SuccessBrush");
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or ArgumentException)
            {
                status.Text = ex.Message;
                status.SetResourceReference(ForegroundProperty, "ErrorBrush");
            }
            finally
            {
                button.ToolTip = status.Text;
                AutomationProperties.SetHelpText(button, status.Text);
                button.IsEnabled = true;
            }
        };
        return button;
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
        var missing = DeckRunner.HasPath(entry.Action) && !(entry.Action == DeckAction.App && DeckTarget.TryInstalledApp(entry.Target, out _)) && !(entry.Action == DeckAction.Folder
            ? System.IO.Directory.Exists(entry.Target) : System.IO.File.Exists(entry.Target));
        status = new TextBlock { Text = missing ? "대상 확인 필요" : DeckDescription(entry), FontSize = 11,
            TextWrapping = centered ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
            FontWeight = FontWeights.Normal, Margin = new Thickness(0, 3, 0, 0), TextAlignment = heading.TextAlignment };
        status.SetResourceReference(ForegroundProperty, missing ? "ErrorBrush" : "MutedBrush");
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
        if (deckDraft is { } entries && CalendarDialogs.TrySave(DeckNotice, () => store.SaveDeckLayout(entries)))
            SelectPanelTab(PanelTab.Deck);
    }

    private void OpenDeckSettings_Click(object sender, RoutedEventArgs e) => OpenDeckSettings();

    internal void OpenDeckSettings()
    {
        deckDraft ??= store.ReadDeck();
        manageDeck = true;
        ShowPage(DeckPage, SettingsSection.Deck);
    }

    private void HomeAgenda_Click(object sender, RoutedEventArgs e)
    {
        CalendarDialogs.ViewDay(store, DateTime.Today);
        UpdateHomeTime(refreshAgenda: true);
    }
}
