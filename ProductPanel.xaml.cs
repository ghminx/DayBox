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
    private long? calendarSearchMatch;
    private Button? calendarSearchButton;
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
        brightness = new BrightnessController(store);
        Dispatcher.ShutdownStarted += (_, _) => brightness.Dispose();
        InitializeTheme();
        InitializeSettings();
        InitializeDeckAndHome();
        Unloaded += (_, _) => TabPicker.IsOpen = false;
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
        var today = DateTime.Today;
        MonthTitle.Text = options.MonthView ? anchor.ToString("yyyy년 M월", Korean) : $"오늘은 {today.ToString("yyyy년 M월 d일 dddd", Korean)}";
        CalendarRange.Visibility = options.MonthView ? Visibility.Collapsed : Visibility.Visible;
        if (!options.MonthView)
            CalendarRange.Text = $"{first.ToString("M월 d일", Korean)} – {end.AddDays(-1).ToString("M월 d일", Korean)}";
        UpdateCalendarMode();
        Weekdays.Children.Clear();
        for (var index = 0; index < 7; index++)
        {
            var name = Korean.DateTimeFormat.GetDayName((DayOfWeek)(((int)options.WeekStart + index) % 7));
            Weekdays.Children.Add(new TextBlock
            {
                Text = compact ? name[..1] : name, Foreground = App.ThemeBrush("MutedBrush"),
                FontSize = 10, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center
            });
        }

        selectedButton = null;
        calendarSearchButton = null;
        var useDefaultFont = options.Font == CalendarOptions.DefaultFont;
        var dateFont = useDefaultFont ? App.UiFont : new FontFamily(options.Font);
        var dateBrush = CalendarBrush(options.DateColor, CalendarOptions.DefaultDateColor, "TextBrush");
        var eventBrush = CalendarBrush(options.EventColor, CalendarOptions.DefaultEventColor, "CalendarEventBrush");
        var opacity = editingLayout ? PanelOpacity.Value / 100 : appearance.BackgroundOpacity / 100.0;
        calendarDayFill = new SolidColorBrush(((SolidColorBrush)CalendarBrush(options.CellColor, CalendarOptions.DefaultCellColor, "CardBrush")).Color) { Opacity = opacity };
        calendarWeekendFill = new SolidColorBrush(((SolidColorBrush)App.ThemeBrush("RaisedBrush")).Color) { Opacity = opacity };
        CalendarDialogs.BuildDateGrid(Days, first, end, !options.MonthView, options.Gap, day =>
        {
            var dayItems = items.Where(item => item.Overlaps(day)).ToList();
            var contents = new StackPanel { IsHitTestVisible = false };
            contents.Children.Add(new TextBlock
            {
                Text = day.Day.ToString(Korean),
                FontFamily = useDefaultFont ? App.UiSemiBold : dateFont,
                FontSize = options.DateSize, FontWeight = FontWeights.SemiBold,
                Foreground = dateBrush, TextTrimming = TextTrimming.CharacterEllipsis
            });
            var button = new Button
            {
                Tag = day, Content = contents, Padding = new Thickness(compact ? 2 : 6, 3, 2, 2),
                Margin = new Thickness(options.Gap / 2.0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Top,
                Background = options.HighlightWeekend && day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
                    ? calendarWeekendFill : calendarDayFill,
                Opacity = options.MonthView && day.Month != anchor.Month ? 0.65 : 1,
                ToolTip = dayItems.Count == 0 ? null : string.Join(Environment.NewLine, dayItems.Select(item => Describe(item, day)))
            };
            AutomationProperties.SetName(button, $"{day:yyyy-MM-dd} 일정 {dayItems.Count}건");
            button.BorderBrush = options.HighlightToday && day == today ? App.ThemeBrush("SuccessBrush") : NeutralBorder;
            button.Resources["dayBorder"] = button.BorderBrush;
            var date = day;
            button.Click += (_, _) => SelectDay(date, button);
            button.MouseDoubleClick += (_, e) =>
            {
                if (e.ChangedButton != MouseButton.Left) return;
                e.Handled = true;
                SelectDay(date, button);
                EditSchedule(date);
            };
            var cell = new Grid { ClipToBounds = true };
            cell.Children.Add(button);
            if (dayItems.Count > 0)
            {
                var lines = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(options.Gap / 2.0 + 3, options.DateSize * 1.35 + options.Gap / 2.0 + 5, options.Gap / 2.0 + 3, 0),
                    Opacity = button.Opacity
                };
                var previewCount = compact ? 0 : Math.Min(2, dayItems.Count);
                foreach (var item in dayItems.Take(previewCount))
                {
                    var label = Describe(item, day);
                    var entry = AddPreview(label, () =>
                    {
                        SelectDay(date, button);
                        if (CalendarDialogs.Edit(store, date, item)) RenderCalendar();
                    }, accented: true);
                    entry.ToolTip = label;
                    if (date == selected && item.Id == calendarSearchMatch)
                    {
                        entry.SetResourceReference(BackgroundProperty, "SelectionBrush");
                        entry.SetResourceReference(BorderBrushProperty, "FocusBrush");
                        calendarSearchButton = entry;
                    }
                }
                if (dayItems.Count > previewCount)
                {
                    var link = AddPreview(compact ? $"{dayItems.Count}건" : $"외 {dayItems.Count - previewCount}건", () =>
                    {
                        SelectDay(date, button);
                        ViewDay();
                    });
                    AutomationProperties.SetName(link, $"{day:yyyy-MM-dd} 일정 목록 {dayItems.Count}건");
                }
                cell.Children.Add(lines);

                Button AddPreview(string label, Action onClick, bool accented = false)
                {
                    FrameworkElement content = Preview(label, dateFont, eventBrush);
                    if (accented)
                    {
                        var border = new Border { Child = content, BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(3, 0, 0, 0) };
                        border.SetResourceReference(Border.BorderBrushProperty, "FocusBrush");
                        content = border;
                    }
                    var link = new Button
                    {
                        Content = content, Background = Brushes.Transparent,
                        BorderBrush = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                        Padding = new Thickness(2, 0, 2, 0), Margin = new Thickness(0, 0, 0, 1), MinHeight = 0
                    };
                    if (accented) link.SetResourceReference(BackgroundProperty, "RaisedBrush");
                    AutomationProperties.SetName(link, label);
                    link.Click += (_, _) => onClick();
                    lines.Children.Add(link);
                    return link;
                }
            }
            if (day == selected) SelectDay(day, button);
            return cell;
        });
        SelectionLabel.Text = selected.ToString("M월 d일 dddd 선택됨", Korean);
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
        SelectionLabel.Text = date.ToString("M월 d일 dddd 선택됨", Korean);
    }

    private void SearchSchedules_Click(object sender, RoutedEventArgs e)
    {
        if (CalendarDialogs.Search(store, Window.GetWindow(this)) is not { } item) return;
        anchor = selected = item.Start.Date;
        calendarSearchMatch = item.Id;
        RenderCalendar();
        selectedButton?.BringIntoView();
        if (calendarSearchButton is { } match)
        {
            match.BringIntoView();
            match.Focus();
        }
        else
        {
            CalendarDialogs.ViewDay(store, selected, item.Id);
            RenderCalendar();
            selectedButton?.BringIntoView();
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
        UpdateHomeTimer();
    }

    private void UpdateTabHighlights()
    {
        HomeTab.Background = HomePage.Visibility == Visibility.Visible && !state.CustomTabId.HasValue && settingsSection is null ? ActiveBrush : InactiveBrush;
        CalendarTab.Background = CalendarPage.Visibility == Visibility.Visible ? ActiveBrush : InactiveBrush;
        DeckTab.Background = DeckPage.Visibility == Visibility.Visible && !manageDeck ? ActiveBrush : InactiveBrush;
    }

    private void EditSchedule(DateTime day)
    {
        if (CalendarDialogs.Edit(store, day, null)) RenderCalendar();
    }

    private void ViewDay()
    {
        CalendarDialogs.ViewDay(store, selected);
        RenderCalendar();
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
    private void AddSchedule_Click(object sender, RoutedEventArgs e) => EditSchedule(selected);
    private void ViewDay_Click(object sender, RoutedEventArgs e) => ViewDay();
    private void Hide_Click(object sender, RoutedEventArgs e) => HideRequested?.Invoke();
    private void Quit_Click(object sender, RoutedEventArgs e) => QuitRequested?.Invoke();
    private void PanelMenu_Opened(object sender, RoutedEventArgs e)
    {
        EmptyTabManageMenuItem.Visibility = HomePage.IsVisible && ActiveUserTab is { Widgets.Length: 0 }
            ? Visibility.Visible : Visibility.Collapsed;
    }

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
