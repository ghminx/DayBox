using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace DayBox;

internal partial class ProductPanel : UserControl
{
    private static readonly CultureInfo Korean = CultureInfo.GetCultureInfo("ko-KR");
    private static Brush ActiveBrush => App.ThemeBrush("SelectionBrush");
    private static Brush InactiveBrush => App.ThemeBrush("CardBrush");
    private static Brush NeutralBorder => App.ThemeBrush("OutlineBrush");
    private readonly CalendarStore store;
    private CalendarOptions options;
    private DateTime selected = DateTime.Today;
    private DateTime anchor = DateTime.Today;
    private Button? selectedButton;
    private (Window Window, Action<DateTime, long?> Select)? dayList;
    private DateTime calendarRenderDate;
    private long? calendarSearchMatch;
    private FrameworkElement? calendarSearchPreview;
    private bool compact;
    private PanelState state;

    public event Action? HideRequested;
    public event Action? QuitRequested;
    public event Action? LoginStartupRequested;

    internal ProductPanel(CalendarStore store)
    {
        this.store = store;
        options = store.ReadOptions();
        (state, userTabs) = store.ReadPanelConfiguration();
        panelVisible = state.Visible;
        InitializeComponent();
        // Application의 테마 변경 알림에서 제외되는 HwndSource 바탕화면 패널에도 팔레트 공유
        Resources.MergedDictionaries.Add(App.ThemePalette);
        InitializeStickyNotes();
        brightness = new BrightnessController(store);
        Dispatcher.ShutdownStarted += (_, _) => brightness.Dispose();
        InitializeTheme();
        InitializeSettings();
        InitializeDeckAndHome();
        Unloaded += (_, _) => { TabPicker.IsOpen = false; dayList?.Window.Close(); };
        PanelNavigation.SizeChanged += (_, _) => RenderTabStrip();
        BuiltinTabs.SizeChanged += (_, _) => RenderTabStrip();
        PanelTools.SizeChanged += (_, _) => RenderTabStrip();
        CalendarScroll.ScrollChanged += (_, _) => ResizeDays();
        SizeChanged += (_, _) => UpdateLayoutMode();
        ShowSavedTab();
    }

    internal void OpenSettings()
    {
        if (editingLayout) return;
        var (body, actions) = CalendarDialogs.Settings(store, options, appearance, () => SelectPanelTab(PanelTab.Calendar), (draft, panelAppearance) =>
        {
            options = draft;
            appearance = panelAppearance;
            SetBackgroundOpacity(appearance.BackgroundOpacity);
            SelectPanelTab(PanelTab.Calendar);
        }, preview => SetBackgroundOpacity(preview.BackgroundOpacity, preview.BackgroundColor));
        SettingsBody.Content = body;
        CalendarSettingsActions.Content = actions;
        ShowPage(SettingsPage, SettingsSection.Calendar);
    }

    private void UpdateLayoutMode()
    {
        BrandName.Visibility = ActualWidth >= 560 ? Visibility.Visible : Visibility.Collapsed;
        BrandMark.Visibility = ActualWidth >= 410 ? Visibility.Visible : Visibility.Collapsed;
        var compactTabs = ActualWidth < 500;
        foreach (var tab in new[] { HomeTab, CalendarTab, DeckTab })
        {
            tab.Padding = compactTabs ? new Thickness(1, 5, 1, 5) : new Thickness(10, 5, 10, 5);
            tab.Margin = compactTabs ? new Thickness(1, 2, 1, 2) : new Thickness(2);
            tab.FontSize = compactTabs ? 12 : 13;
        }
        PanelMenuButton.Width = compactTabs ? 34 : double.NaN;
        PanelMenuButton.Padding = compactTabs ? new Thickness(0) : new Thickness(12, 6, 12, 6);
        foreach (Button tool in PanelTools.Children)
            tool.Margin = compactTabs ? new Thickness(1, 2, 1, 2) : new Thickness(2);
        DockPanel.SetDock(CalendarNavigation, ActualWidth < 480 ? Dock.Bottom : Dock.Right);
        UpdateDeckAndHomeLayout();
        var narrow = ActualWidth < 540;
        if (narrow == compact) return;
        compact = narrow;
        RenderCalendar();
    }

    private void ResizeDays()
    {
        if (CalendarScroll.ViewportHeight > 0)
        {
            var rowHeight = Math.Max(66, options.DateSize * 1.35 + options.EventSize * (compact ? 1.3 : 3.9) + options.Gap + 10);
            foreach (var row in Days.RowDefinitions)
                if (row.Height.IsStar) row.MinHeight = rowHeight;
            Days.MinHeight = CalendarScroll.ViewportHeight;
        }
        if (CalendarScroll.ViewportWidth > 0)
            WeekdayStrip.Margin = new Thickness(0, 0, Math.Max(0, CalendarScroll.ActualWidth - CalendarScroll.ViewportWidth), 0);
    }

    private void RenderCalendar()
    {
        var (first, weeks) = CalendarDialogs.DisplayRange(anchor, options);
        var end = first.AddDays(weeks * 7);
        var items = store.ReadSchedules(first, end);
        var today = calendarRenderDate = DateTime.Today;
        MonthTitle.Text = options.MonthView ? anchor.ToString("yyyy년 M월", Korean) : $"오늘은 {today.ToString("yyyy년 M월 d일 dddd", Korean)}";
        CalendarRange.Visibility = options.MonthView ? Visibility.Collapsed : Visibility.Visible;
        if (!options.MonthView)
            CalendarRange.Text = $"{first.ToString("M월 d일", Korean)} – {end.AddDays(-1).ToString("M월 d일", Korean)}";
        UpdateCalendarMode();
        Weekdays.Children.Clear();
        for (var index = 0; index < 7; index++)
        {
            var weekday = (DayOfWeek)(((int)options.WeekStart + index) % 7);
            var name = Korean.DateTimeFormat.GetDayName(weekday);
            Weekdays.Children.Add(new TextBlock
            {
                Text = compact ? name[..1] : name,
                Foreground = App.ThemeBrush(CalendarDialogs.WeekendAccent(weekday, options.HighlightWeekend) ?? "MutedBrush"),
                FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center
            });
        }

        selectedButton = null;
        calendarSearchPreview = null;
        var useDefaultFont = options.Font == CalendarOptions.DefaultFont;
        var dateFont = useDefaultFont ? App.UiFont : new FontFamily(options.Font);
        var dateBrush = CalendarBrush(options.DateColor, CalendarOptions.DefaultDateColor, "TextBrush");
        var useWeekendDateColor = string.Equals(options.DateColor, CalendarOptions.DefaultDateColor, StringComparison.OrdinalIgnoreCase);
        var eventBrush = CalendarBrush(options.EventColor, CalendarOptions.DefaultEventColor, "CalendarEventBrush");
        var opacity = editingLayout ? PanelOpacity.Value / 100 : appearance.BackgroundOpacity / 100.0;
        calendarDayFill = new SolidColorBrush(((SolidColorBrush)CalendarBrush(options.CellColor, CalendarOptions.DefaultCellColor, "CardBrush")).Color) { Opacity = opacity };
        calendarWeekendFill = new SolidColorBrush(((SolidColorBrush)App.ThemeBrush("CalendarWeekendBrush")).Color) { Opacity = opacity };
        CalendarDialogs.BuildDateGrid(Days, first, end, !options.MonthView, options.Gap, day =>
        {
            var dayItems = items.Where(item => item.Overlaps(day)).ToList();
            var holiday = options.ShowKoreanHolidays ? KoreanPublicHolidays.NameOn(day) : null;
            var weekendAccent = CalendarDialogs.WeekendAccent(day.DayOfWeek, options.HighlightWeekend);
            var contents = new StackPanel();
            contents.Children.Add(CalendarDialogs.DateHeading(new TextBlock
            {
                Text = day.Day.ToString(Korean),
                FontFamily = useDefaultFont ? App.UiSemiBold : dateFont,
                FontSize = options.DateSize, FontWeight = FontWeights.SemiBold,
                Foreground = useWeekendDateColor && weekendAccent is not null ? App.ThemeBrush(weekendAccent) : dateBrush,
                TextTrimming = TextTrimming.CharacterEllipsis
            }, holiday, compact));
            var tooltip = dayItems.Select(item => Describe(item, day));
            if (holiday is not null) tooltip = tooltip.Prepend(holiday);
            var button = new Button
            {
                Tag = day, Content = contents, ClipToBounds = true, Padding = new Thickness(compact ? 2 : 6, 3, 2, 2),
                Margin = new Thickness(options.Gap / 2.0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
                Background = weekendAccent is null ? calendarDayFill : calendarWeekendFill,
                Opacity = options.MonthView && day.Month != anchor.Month ? 0.65 : 1,
                ToolTip = dayItems.Count == 0 && holiday is null ? null : string.Join(Environment.NewLine, tooltip)
            };
            var accessibleDate = holiday is null ? $"{day:yyyy-MM-dd}" : $"{day:yyyy-MM-dd} {holiday}";
            AutomationProperties.SetName(button, $"{accessibleDate} 일정 {dayItems.Count}건");
            button.BorderBrush = options.HighlightToday && day == today ? App.ThemeBrush("SuccessBrush") : NeutralBorder;
            button.Resources["dayBorder"] = button.BorderBrush;
            button.Click += (_, _) =>
            {
                var matchId = selected == day ? calendarSearchMatch : null;
                SelectDay(day, button);
                OpenDayList(day, matchId);
            };
            var previewCount = compact ? 0 : Math.Min(2, dayItems.Count);
            foreach (var item in dayItems.Take(previewCount))
            {
                var entry = AddPreview(Describe(item, day), accented: true, countdown: item.DDay(today));
                EnableScheduleDrag(button, entry, item, day);
                if (day == selected && item.Id == calendarSearchMatch)
                {
                    entry.SetResourceReference(Border.BackgroundProperty, "SelectionBrush");
                    entry.SetResourceReference(Border.BorderBrushProperty, "FocusBrush");
                    calendarSearchPreview = entry;
                }
            }
            if (dayItems.Count > previewCount)
                AddPreview(compact ? $"{dayItems.Count}건" : $"외 {dayItems.Count - previewCount}건");
            if (day == selected) SelectDay(day, button);
            return button;

            Border AddPreview(string label, bool accented = false, string? countdown = null)
            {
                FrameworkElement content = Preview(label, dateFont, eventBrush);
                if (countdown is not null)
                {
                    var row = new DockPanel();
                    var suffix = Preview(" - " + countdown, dateFont, App.ThemeBrush("FocusBrush"));
                    DockPanel.SetDock(suffix, Dock.Right);
                    row.Children.Add(suffix);
                    row.Children.Add(content);
                    content = row;
                }
                var border = new Border
                {
                    Child = content, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 2, 0, 0),
                    Padding = new Thickness(accented ? 4 : 2, 0, 2, 0),
                    BorderThickness = accented ? new Thickness(2, 0, 0, 0) : new Thickness(0)
                };
                if (accented)
                {
                    border.SetResourceReference(BorderBrushProperty, "FocusBrush");
                    border.SetResourceReference(BackgroundProperty, "RaisedBrush");
                }
                contents.Children.Add(border);
                return border;
            }
        });
        ResizeDays();
    }

    private TextBlock Preview(string text, FontFamily font, Brush color) => new()
    {
        Text = text.Split('\n')[0].TrimEnd(), Foreground = color,
        FontFamily = font, FontSize = options.EventSize, TextTrimming = TextTrimming.CharacterEllipsis
    };

    internal static string Describe(Schedule item, DateTime day) =>
        item.AllDay || item.Start.Date != day ? item.Text : $"{item.Start:HH:mm} {item.Text}";

    internal static Brush BrushFrom(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    internal static Brush CalendarBrush(string value, string defaultValue, string themeKey) =>
        string.Equals(value, defaultValue, StringComparison.OrdinalIgnoreCase) ? App.ThemeBrush(themeKey) : BrushFrom(value);

    private void SelectDay(DateTime date, Button button)
    {
        if (selectedButton is not null) selectedButton.BorderBrush = (Brush)selectedButton.Resources["dayBorder"];
        selected = date;
        selectedButton = button;
        button.BorderBrush = App.ThemeBrush("FocusBrush");
    }

    private void SearchSchedules_Click(object sender, RoutedEventArgs e)
    {
        if (CalendarDialogs.Search(store, Window.GetWindow(this)) is { } item) FocusSchedule(item);
    }

    private void OpenDayList(DateTime day, long? matchId = null)
    {
        if (dayList is { } open)
        {
            open.Select(day, matchId);
            open.Window.Activate();
            return;
        }

        var list = CalendarDialogs.CreateDayList(store, this, () =>
        {
            if (CalendarPage.Visibility == Visibility.Visible) RenderCalendar();
            if (HomePage.Visibility == Visibility.Visible) UpdateHomeTime(refreshAgenda: true);
        });
        dayList = list;
        list.Window.Closed += (_, _) =>
        {
            dayList = null;
            if (CalendarPage.Visibility == Visibility.Visible) selectedButton?.Focus();
        };
        list.Select(day, matchId);
        list.Window.Show();
        PositionDayList(list.Window);
    }

    private void PositionDayList(Window window)
    {
        if (PresentationSource.FromVisual(this) is null) return;
        var first = PointToScreen(new Point());
        var last = PointToScreen(new Point(ActualWidth, ActualHeight));
        var center = new Point((first.X + last.X) / 2, (first.Y + last.Y) / 2);
        var work = System.Windows.Forms.Screen.FromPoint(new((int)center.X, (int)center.Y)).WorkingArea;
        var origin = window.PointToScreen(new Point());
        var size = window.PointToScreen(new Point(window.ActualWidth, window.ActualHeight)) - origin;
        var x = Math.Max(work.Left, Math.Min(center.X - size.X / 2, work.Right - size.X));
        var y = Math.Max(work.Top, Math.Min(center.Y - size.Y / 2, work.Bottom - size.Y));
        var offset = window.PointFromScreen(new Point(x, y));
        window.Left += offset.X;
        window.Top += offset.Y;
    }

    internal void OpenScheduleFromReminder(long scheduleId, DateTime occurrenceStart)
    {
        if (store.FindSchedule(scheduleId)?.OccurrenceAt(occurrenceStart) is not { } item) return;
        SelectPanelTab(PanelTab.Calendar);
        if (CalendarPage.Visibility == Visibility.Visible) FocusSchedule(item, focusEntry: false);
    }

    internal void RefreshCalendarDate()
    {
        if (CalendarPage.Visibility == Visibility.Visible && calendarRenderDate != DateTime.Today) RenderCalendar();
    }

    private void FocusSchedule(Schedule item, bool focusEntry = true)
    {
        anchor = selected = item.Start.Date;
        calendarSearchMatch = item.Id;
        RenderCalendar();
        selectedButton?.BringIntoView();
        if (calendarSearchPreview is not null)
        {
            if (focusEntry) selectedButton?.Focus();
        }
        else
        {
            OpenDayList(selected, item.Id);
        }
    }

    private void MoveCalendar(int step)
    {
        anchor = options.MonthView ? anchor.AddMonths(step) : anchor.AddDays(step * 7);
        selected = anchor;
        RenderCalendar();
        CalendarScroll.ScrollToTop();
    }

    private void SetView(bool month)
    {
        var next = options with { MonthView = month };
        try { store.SaveOptions(next); }
        catch (Microsoft.Data.Sqlite.SqliteException ex)
        {
            UpdateCalendarMode();
            CalendarDialogs.Alert("달력 보기 저장 실패", ex.Message);
            return;
        }
        options = next;
        anchor = selected;
        RenderCalendar();
        CalendarScroll.ScrollToTop();
    }

    private void UpdateCalendarMode()
    {
        MonthButton.IsChecked = options.MonthView;
        RollingButton.IsChecked = !options.MonthView;
    }

    private void ShowPage(UIElement page, SettingsSection? section = null)
    {
        FinishStickyNoteEdit();
        if (page != DeckPage) ClearDeckDrag();
        if (page != CalendarPage) dayList?.Window.Close();
        if (settingsSection == SettingsSection.Calendar && section != SettingsSection.Calendar)
            SetBackgroundOpacity(appearance.BackgroundOpacity);
        if (page != HomePage) widgetDraft = null;
        if (page != DeckPage) { deckDraft = null; manageDeck = false; }
        if (page != SettingsPage) SettingsBody.Content = null;
        UpdateSettingsChrome(section);
        HomePage.Visibility = page == HomePage ? Visibility.Visible : Visibility.Collapsed;
        CalendarPage.Visibility = page == CalendarPage ? Visibility.Visible : Visibility.Collapsed;
        DeckPage.Visibility = page == DeckPage ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == SettingsPage ? Visibility.Visible : Visibility.Collapsed;
        if (page == SettingsPage) SettingsPage.ScrollToTop();
        UpdateTabHighlights();
        if (page == CalendarPage) RenderCalendar();
        if (page == DeckPage) RenderDeck();
        if (page == HomePage) RenderHome();
        RenderTabStrip();
        if (page != HomePage) UpdateHomeTimer();
    }

    private void UpdateTabHighlights()
    {
        HomeTab.Background = HomePage.Visibility == Visibility.Visible && !state.CustomTabId.HasValue && settingsSection is null ? ActiveBrush : InactiveBrush;
        CalendarTab.Background = CalendarPage.Visibility == Visibility.Visible ? ActiveBrush : InactiveBrush;
        DeckTab.Background = DeckPage.Visibility == Visibility.Visible && !manageDeck ? ActiveBrush : InactiveBrush;
    }

    internal bool PanelVisible => state.Visible;

    internal bool SavePanelVisibility(bool visible) => SavePanelState(state with { Visible = visible });

    private bool SavePanelState(PanelState next)
    {
        if (next == state) return true;
        try { store.SavePanelState(next); }
        catch (Microsoft.Data.Sqlite.SqliteException ex)
        {
            CalendarDialogs.Alert("표시 상태 저장 실패", ex.Message);
            return false;
        }
        state = next;
        return true;
    }

    private void ShowSavedTab()
    {
        manageDeck = false;
        deckDraft = null;
        widgetDraft = null;
        ShowPage(state.CustomTabId.HasValue ? HomePage : state.Tab switch
        {
            PanelTab.Home => HomePage, PanelTab.Deck => DeckPage, _ => CalendarPage
        });
    }

    private void SelectPanelTab(PanelTab tab)
    {
        if (SavePanelState(state with { Tab = tab, CustomTabId = null })) ShowSavedTab();
    }

    private void Home_Click(object sender, RoutedEventArgs e)
    {
        SelectPanelTab(PanelTab.Home);
    }

    private void Calendar_Click(object sender, RoutedEventArgs e)
    {
        SelectPanelTab(PanelTab.Calendar);
    }
    private void Deck_Click(object sender, RoutedEventArgs e)
    {
        SelectPanelTab(PanelTab.Deck);
    }
    private void Previous_Click(object sender, RoutedEventArgs e) => MoveCalendar(-1);
    private void Next_Click(object sender, RoutedEventArgs e) => MoveCalendar(1);
    private void Today_Click(object sender, RoutedEventArgs e) { anchor = selected = DateTime.Today; RenderCalendar(); CalendarScroll.ScrollToTop(); }
    private void Rolling_Click(object sender, RoutedEventArgs e) => SetView(false);
    private void Month_Click(object sender, RoutedEventArgs e) => SetView(true);
    private void Hide_Click(object sender, RoutedEventArgs e) => HideRequested?.Invoke();
    private void Quit_Click(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();
    private void OpenMenu_Click(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = PlacementMode.Custom;
        button.ContextMenu.CustomPopupPlacementCallback = (menuSize, buttonSize, offset) =>
        [
            new(new Point(buttonSize.Width - menuSize.Width, buttonSize.Height + 4), PopupPrimaryAxis.Horizontal),
            new(new Point(buttonSize.Width - menuSize.Width, -menuSize.Height - 4), PopupPrimaryAxis.Horizontal)
        ];
        button.ContextMenu.IsOpen = true;
    }
}
