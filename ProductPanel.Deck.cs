using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private DeckPreferences deckPreferences = new();
    private readonly DispatcherTimer homeTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTime agendaRefreshedAt;
    private bool manageDeck;
    private bool panelVisible = true;
    private WidgetSize? agendaSize;
    private WidgetSize? clockSize;

    private void InitializeDeckAndHome()
    {
        deckPreferences = store.ReadDeckPreferences();
        homeWidgets = store.ReadHomeWidgets();
        DeckColumns.ItemsSource = Enumerable.Range(1, 6).ToArray();
        DeckColumns.SelectedItem = deckPreferences.Columns;
        homeTimer.Tick += (_, _) => UpdateHomeTime();
        Loaded += (_, _) => UpdateResourceSampling();
        Unloaded += (_, _) => StopResourceSampling();
        Dispatcher.ShutdownStarted += (_, _) => StopResourceSampling();
        Loaded += (_, _) => UpdateAgentSampling();
        Unloaded += (_, _) => StopAgentSampling();
        Dispatcher.ShutdownStarted += (_, _) => StopAgentSampling();
        Loaded += (_, _) => UpdateWebWidgets();
        Unloaded += (_, _) => UpdateWebWidgets(false);
        Dispatcher.ShutdownStarted += (_, _) =>
        {
            foreach (var widget in webWidgets.Values) widget.Dispose();
        };
        SizeChanged += (_, _) => UpdateWebWidgets();
        InitializeDeckAudio();
        HomeCards.SizeChanged += (_, e) =>
        {
            if (HomePage.Visibility == Visibility.Visible && IsWideHomeLayout(e.PreviousSize.Width) != IsWideHomeLayout(e.NewSize.Width))
                LayoutHomeWidgets();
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
        homeTimer.IsEnabled = panelVisible && HomePage.Visibility == Visibility.Visible;
        UpdateResourceSampling();
        UpdateAgentSampling();
        UpdateWebWidgets();
        UpdateDeckAudio();
    }

    private void UpdateDeckAndHomeLayout()
    {
        var contentWidth = Math.Max(0, ActualWidth - 32);
        HomeFavorites.Columns = contentWidth < 355 ? 1 : 2;
        DockPanel.SetDock(DeckToolbar, contentWidth < 470 ? Dock.Bottom : Dock.Right);
        DeckTiles.Columns = Math.Min(Math.Clamp(deckPreferences.Columns, 1, 6), Math.Max(1, (int)((contentWidth - 16) / 142)));
    }

    private void RenderHome()
    {
        var tab = ActiveUserTab;
        var widgets = tab?.Widgets ?? homeWidgets;
        agendaSize = widgets.FirstOrDefault(widget => widget.Kind == HomeWidgetKind.Agenda)?.Size;
        clockSize = widgets.FirstOrDefault(widget => widget.Kind == HomeWidgetKind.Clock)?.Size;
        HomeHeading.Text = tab?.Name ?? "Home";
        HomeHeading.ToolTip = tab?.Name;
        HomeHeaderClock.Visibility = tab is null ? Visibility.Visible : Visibility.Collapsed;
        EditTabWidgetsButton.Visibility = tab is null ? Visibility.Collapsed : Visibility.Visible;
        EmptyWidgetsText.Text = tab is null ? "설정의 홈 위젯에서 표시할 위젯을 추가할 수 있습니다." : "위젯 편집에서 이 탭에 표시할 위젯을 추가하세요.";
        LayoutHomeWidgets();
        UpdateHomeTime(refreshAgenda: true);
        if (widgets.FirstOrDefault(widget => widget.Kind == HomeWidgetKind.Favorites) is not { } favorites) return;
        var entries = store.ReadDeck().Where(entry => entry.Favorite).ToList();
        NoFavorites.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HomeFavorites.Children.Clear();
        var visibleCount = favorites.Size switch { WidgetSize.Small => 2, WidgetSize.Medium => 4, WidgetSize.Large => 8, _ => entries.Count };
        foreach (var entry in entries.Take(visibleCount)) HomeFavorites.Children.Add(RunTile(entry));
    }

    private void UpdateHomeTime(bool refreshAgenda = false)
    {
        var now = DateTime.Now;
        HomeClock.Text = now.ToString("HH:mm:ss", Korean);
        if (HomeClockCard.Parent is not null)
        {
            WidgetClock.Text = HomeClock.Text;
            WidgetClock.FontSize = clockSize switch { WidgetSize.Small => 21, WidgetSize.Large => 36, _ => 28 };
            WidgetClockDate.Visibility = clockSize is WidgetSize.Medium or WidgetSize.Large ? Visibility.Visible : Visibility.Collapsed;
            WidgetClockDate.Text = clockSize == WidgetSize.Large ? now.ToString("yyyy년 M월 d일 dddd", Korean) : now.ToString("M월 d일 dddd", Korean);
        }
        if (refreshAgenda || now < agendaRefreshedAt || now.Date != agendaRefreshedAt.Date ||
            now - agendaRefreshedAt >= TimeSpan.FromSeconds(15))
            RenderHomeAgenda(now);
    }

    private void RenderHomeAgenda(DateTime now)
    {
        agendaRefreshedAt = now;
        HomeDate.Text = now.ToString("M월 d일 dddd", Korean);
        if (HomeAgendaCard.Parent is null) return;
        var today = now.Date;
        var items = store.ReadSchedules(today, today.AddDays(1));
        HomeAgenda.Children.Clear();
        if (items.Count == 0) HomeAgenda.Children.Add(Detail("오늘 등록된 일정이 없습니다."));
        var visibleCount = agendaSize switch { WidgetSize.Small => 1, WidgetSize.Large => 8, _ => 4 };
        foreach (var item in items.Take(visibleCount)) HomeAgenda.Children.Add(Detail(Describe(item, today)));
        if (items.Count > visibleCount) HomeAgenda.Children.Add(Detail($"외 {items.Count - visibleCount}건"));
        TodayAgendaButton.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        var next = store.ReadNextSchedule(now);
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
        var entries = store.ReadDeck();
        EmptyDeck.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DeckTiles.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckRows.Visibility = manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckTitle.Text = manageDeck ? "Deck 설정" : "Deck";
        DeckToolbar.Visibility = manageDeck ? Visibility.Visible : Visibility.Collapsed;
        DeckAudioCard.Visibility = manageDeck ? Visibility.Collapsed : Visibility.Visible;
        DeckTiles.Children.Clear();
        DeckRows.Children.Clear();
        if (!manageDeck)
        {
            foreach (var entry in entries) DeckTiles.Children.Add(RunTile(entry));
            return;
        }

        for (int index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            var previous = index > 0 ? entries[index - 1] : null;
            var next = index + 1 < entries.Count ? entries[index + 1] : null;
            var commands = new WrapPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            var up = CommandButton("↑", $"{entry.Name} 위로", () => MoveButton(entry, previous));
            up.IsEnabled = previous is not null;
            var down = CommandButton("↓", $"{entry.Name} 아래로", () => MoveButton(entry, next));
            down.IsEnabled = next is not null;
            commands.Children.Add(up);
            commands.Children.Add(down);
            commands.Children.Add(CommandButton("편집", $"{entry.Name} 편집", () => EditButton(entry)));
            commands.Children.Add(CommandButton("삭제", $"{entry.Name} 삭제", () => DeleteButton(entry)));
            var row = new DockPanel();
            DockPanel.SetDock(commands, Dock.Right);
            row.Children.Add(commands);
            row.Children.Add(EntryLabel(entry, entry.Favorite ? $"홈 즐겨찾기 · {DeckDescription(entry)}" : DeckDescription(entry), out _));
            var border = new Border { Child = row, Margin = new Thickness(0, 2, 0, 4) };
            border.SetResourceReference(StyleProperty, "PanelCard");
            border.Padding = new Thickness(9, 7, 8, 7);
            DeckRows.Children.Add(border);
        }
    }

    private static Button RunTile(DeckEntry entry)
    {
        var content = EntryLabel(entry, DeckDescription(entry), out var status);
        var button = new Button { Content = content, ToolTip = entry.Target.Length == 0 ? entry.Name : entry.Target,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, MinHeight = 67, Margin = new Thickness(3), Padding = new Thickness(8) };
        AutomationProperties.SetName(button, entry.Name);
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

    private static DockPanel EntryLabel(DeckEntry entry, string message, out TextBlock status)
    {
        var row = new DockPanel();
        var icon = DeckDialogs.Icon(entry, 31);
        icon.Margin = new Thickness(0, 0, 8, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(icon);
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var heading = new TextBlock { Text = entry.Name, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis };
        label.Children.Add(heading);
        status = new TextBlock { Text = message, FontSize = 11, TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeights.Normal, Margin = new Thickness(0, 3, 0, 0) };
        status.SetResourceReference(ForegroundProperty, "MutedBrush");
        label.Children.Add(status);
        row.Children.Add(label);
        return row;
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

    private void EditButton(DeckEntry? entry)
    {
        if (DeckDialogs.Edit(store, entry)) { DeckNotice.Text = ""; RenderDeck(); }
    }

    private void DeleteButton(DeckEntry entry)
    {
        if (MessageBox.Show($"‘{entry.Name}’ 버튼을 삭제할까요?", "DayBox", MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        DeckNotice.Text = "";
        if (CalendarDialogs.TrySave(DeckNotice, () => store.DeleteDeckEntry(entry.Id))) RenderDeck();
    }

    private void MoveButton(DeckEntry entry, DeckEntry? neighbor)
    {
        if (neighbor is null) return;
        DeckNotice.Text = "";
        if (CalendarDialogs.TrySave(DeckNotice, () => store.SwapDeckEntries(entry.Id, neighbor.Id))) RenderDeck();
    }

    private void AddDeck_Click(object sender, RoutedEventArgs e) => EditButton(null);

    internal void OpenDeckSettings()
    {
        manageDeck = true;
        ShowPage(DeckPage);
    }

    private void DeckColumns_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (DeckColumns.SelectedItem is not int columns || columns == deckPreferences.Columns) return;
        var next = deckPreferences with { Columns = columns };
        DeckNotice.Text = "";
        if (CalendarDialogs.TrySave(DeckNotice, () => store.SaveDeckPreferences(next)))
        {
            deckPreferences = next;
            UpdateDeckAndHomeLayout();
        }
        else DeckColumns.SelectedItem = deckPreferences.Columns;
    }

    private void HomeAgenda_Click(object sender, RoutedEventArgs e)
    {
        CalendarDialogs.ViewDay(store, DateTime.Today);
        UpdateHomeTime(refreshAgenda: true);
    }
}
