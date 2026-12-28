using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using Microsoft.Data.Sqlite;
using Calendar = System.Windows.Controls.Calendar;

namespace DayBox;

internal static class CalendarDialogs
{
    private static readonly CultureInfo Korean = CultureInfo.GetCultureInfo("ko-KR");
    internal static bool Edit(CalendarStore store, DateTime day, Schedule? item, Window? owner = null)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var dateLabel = new TextBlock { Text = day.ToString("M월 d일 dddd", Korean) };
        var content = new ScrollViewer { Content = form, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var (window, error) = CreateWindow(item is null ? "일정 추가" : "일정 수정", content, 470, owner, dateLabel);
        var allDay = new CheckBox { Content = "종일", IsChecked = item?.AllDay ?? true, Margin = new Thickness(0, 6, 0, 8) };
        var start = item?.Start ?? day;
        var end = item?.End ?? day.AddDays(1);
        var finish = allDay.IsChecked == true ? end.AddDays(-1) : end;
        var text = Input(item?.Text ?? "", 66, multiline: true);
        text.SetResourceReference(Control.BackgroundProperty, "CardBrush");
        var dates = new UniformGridForm(form);
        AddField(form, "일정 내용", text);
        form.Children.Add(allDay);
        var row = dates.Row();
        var (startDate, startDateField) = DateInput(start.Date, start.Date, "시작 날짜");
        var (endDate, endDateField) = DateInput(finish.Date, start.Date, "마지막 날짜");
        row.Left("시작 날짜", startDateField);
        row.Right("마지막 날짜", endDateField);
        var times = dates.Row();
        var (startTime, startInput) = TimeInput(item is { AllDay: false } ? start.ToString("HH:mm", CultureInfo.InvariantCulture) : "09:00", "시작 시각");
        var (endTime, endInput) = TimeInput(item is { AllDay: false } ? end.ToString("HH:mm", CultureInfo.InvariantCulture) : "10:00", "종료 시각");
        times.Left("시작 시각", startInput);
        times.Right("종료 시각", endInput);
        times.Container.Visibility = allDay.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
        var followStartTime = item is null;
        var followStartDate = item is null;
        var updatingEnd = false;
        allDay.Checked += (_, _) => { times.Container.Visibility = Visibility.Collapsed; UpdateDefaultEnd(suggest: true); };
        allDay.Unchecked += (_, _) => { times.Container.Visibility = Visibility.Visible; UpdateDefaultEnd(suggest: true); };
        endTime.TextChanged += (_, _) =>
        {
            if (updatingEnd) return;
            followStartTime = false;
            if (!endTime.IsKeyboardFocusWithin) UpdateDefaultEnd();
        };
        endDate.TextChanged += (_, _) =>
        {
            if (updatingEnd) return;
            followStartDate = false;
            if (!endDate.IsKeyboardFocusWithin) UpdateDefaultEnd();
        };
        endTime.LostKeyboardFocus += (_, _) => UpdateDefaultEnd();
        endDate.LostKeyboardFocus += (_, _) => UpdateDefaultEnd();
        startTime.TextChanged += (_, _) => UpdateDefaultEnd(suggest: true);
        startDate.TextChanged += (_, _) => UpdateDefaultEnd(suggest: true);

        void UpdateDefaultEnd(bool suggest = false)
        {
            updatingEnd = true;
            try
            {
                if (allDay.IsChecked == true)
                {
                    if (suggest && followStartDate) endDate.Text = startDate.Text;
                }
                else if (ReadDate(startDate) is { } date && TryReadTime(startTime, out var from))
                {
                    var needsCorrection = ReadDate(endDate) is { } last && TryReadTime(endTime, out var to) &&
                        last + to.ToTimeSpan() <= date + from.ToTimeSpan();
                    if (!needsCorrection && !(suggest && followStartTime)) return;

                    var suggested = from.AddHours(1, out var nextDay);
                    if (nextDay != 0 && date == DateTime.MaxValue.Date) return;
                    endTime.Text = suggested.ToString("HH:mm", CultureInfo.InvariantCulture);
                    if (needsCorrection || followStartDate) endDate.Text = FormatDate(date.AddDays(nextDay));
                    if (error.Text == "종료는 시작보다 늦어야 합니다.") error.Text = "";
                }
            }
            finally { updatingEnd = false; }
        }
        var monthly = new CheckBox { Content = "매달 같은 날짜에 반복", IsChecked = item?.RepeatMonthly == true, Margin = new Thickness(0, 6, 0, 4) };
        form.Children.Add(monthly);
        var repeatOptions = new StackPanel();
        var (repeatUntil, repeatUntilField) = DateInput(item?.RepeatUntil, start.Date, "반복 종료일");
        AddField(repeatOptions, "반복 종료일 (선택)", repeatUntilField);
        var repeatHint = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap };
        repeatHint.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        repeatOptions.Children.Add(repeatHint);
        form.Children.Add(repeatOptions);
        monthly.Checked += (_, _) => UpdateRepeat();
        monthly.Unchecked += (_, _) => UpdateRepeat();
        startDate.TextChanged += (_, _) => UpdateRepeat();
        UpdateRepeat();

        void UpdateRepeat()
        {
            repeatOptions.Visibility = monthly.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            var frequency = ReadDate(startDate) is { } date ? $"매달 {date.Day}일에 표시합니다. " : "";
            repeatHint.Text = frequency + "해당 날짜가 없는 달은 말일에 표시합니다. 수정·삭제는 반복 일정 전체에 적용됩니다.";
        }

        var dday = new CheckBox { Content = "D-Day 표시", IsChecked = item?.ShowDDay == true, Margin = new Thickness(0, 8, 0, 4) };
        form.Children.Add(dday);
        var reminder = new ComboBox();
        AutomationProperties.SetName(reminder, "알림");
        AddField(form, "알림", reminder);
        var alertTime = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        alertTime.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        form.Children.Add(alertTime);
        var timedChoices = new (ScheduleReminder Value, string Text)[]
        {
            (ScheduleReminder.AtStart, "시작 시각"), (ScheduleReminder.FiveMinutes, "5분 전"),
            (ScheduleReminder.TenMinutes, "10분 전"), (ScheduleReminder.ThirtyMinutes, "30분 전"),
            (ScheduleReminder.OneHour, "1시간 전")
        };
        var dailyChoices = new (ScheduleReminder Value, string Text)[]
        {
            (ScheduleReminder.SameDayAtNine, "당일 오전 9시"), (ScheduleReminder.PreviousDayAtNine, "전날 오전 9시")
        };
        ScheduleReminder SelectedReminder() => (reminder.SelectedItem as ComboBoxItem)?.Tag is ScheduleReminder value
            ? value : ScheduleReminder.None;

        void UpdateChoices(ScheduleReminder selected)
        {
            reminder.Items.Clear();
            reminder.Items.Add(new ComboBoxItem { Content = "없음", Tag = ScheduleReminder.None });
            foreach (var (value, label) in allDay.IsChecked == true ? dailyChoices : timedChoices)
                reminder.Items.Add(new ComboBoxItem { Content = label, Tag = value });
            reminder.SelectedItem = reminder.Items.Cast<ComboBoxItem>().FirstOrDefault(choice => Equals(choice.Tag, selected))
                ?? (ComboBoxItem)reminder.Items[0];
        }

        void UpdateAlertTime()
        {
            alertTime.Visibility = Visibility.Collapsed;
            if (ReadDate(startDate) is not { } date || SelectedReminder() == ScheduleReminder.None) return;
            var daily = allDay.IsChecked == true;
            if (!daily)
            {
                if (!TryReadTime(startTime, out var time)) return;
                date += time.ToTimeSpan();
            }
            if (new Schedule(0, "", daily, date, date, Reminder: SelectedReminder()).ReminderAt() is not { } when) return;
            alertTime.Text = $"{when.ToString("M월 d일 HH:mm", Korean)}에 알려줍니다.";
            alertTime.Visibility = Visibility.Visible;
        }

        reminder.SelectionChanged += (_, _) => UpdateAlertTime();
        startDate.TextChanged += (_, _) => UpdateAlertTime();
        startTime.TextChanged += (_, _) => UpdateAlertTime();
        allDay.Checked += (_, _) => UpdateChoices(ScheduleReminder.None);
        allDay.Unchecked += (_, _) => UpdateChoices(ScheduleReminder.None);
        UpdateChoices(item?.Reminder ?? ScheduleReminder.None);
        form.Children.Add(error);
        var actions = AddActions(form, window, "저장", () =>
        {
            UpdateDefaultEnd();
            var title = text.Text.Trim();
            if (title.Length == 0) { error.Text = "일정 내용을 입력하세요."; Keyboard.Focus(text); return; }
            if (ReadDate(startDate) is not { } startsAt || ReadDate(endDate) is not { } endsAt)
            {
                error.Text = "시작 날짜와 마지막 날짜를 YYYY-MM-DD 형식으로 입력하세요.";
                return;
            }

            if (allDay.IsChecked == true)
            {
                if (endsAt == DateTime.MaxValue.Date) { error.Text = "마지막 날짜를 확인하세요."; return; }
                endsAt = endsAt.AddDays(1);
            }
            else
            {
                if (!TryReadTime(startTime, out var from) || !TryReadTime(endTime, out var to))
                {
                    error.Text = "시각은 HH:mm 형식으로 입력하세요.";
                    return;
                }
                startsAt += from.ToTimeSpan();
                endsAt += to.ToTimeSpan();
            }
            if (endsAt <= startsAt) { error.Text = "종료는 시작보다 늦어야 합니다."; return; }
            var last = monthly.IsChecked == true ? ReadDate(repeatUntil) : null;
            if (monthly.IsChecked == true && last is null && !string.IsNullOrWhiteSpace(repeatUntil.Text))
            {
                error.Text = "반복 종료일을 YYYY-MM-DD 형식으로 입력하세요.";
                return;
            }
            if (last is { } date && date < startsAt.Date)
            {
                error.Text = "반복 종료일은 시작일 이후로 선택하세요.";
                return;
            }
            if (TrySave(error, () => store.SaveSchedule(new Schedule(item?.Id ?? 0, title, allDay.IsChecked == true,
                    startsAt, endsAt, dday.IsChecked == true, SelectedReminder(), monthly.IsChecked == true, last))))
                window.DialogResult = true;
        });
        if (item is not null)
        {
            var delete = DialogButton("삭제", () =>
            {
                if (ConfirmScheduleDelete(item, window) &&
                    TrySave(error, () => store.DeleteSchedule(item.Id))) window.DialogResult = true;
            });
            delete.SetResourceReference(Control.ForegroundProperty, "ErrorBrush");
            actions.Children.Insert(0, delete);
        }
        FocusManager.SetFocusedElement(window, text);
        window.ContentRendered += (_, _) => { window.Activate(); Keyboard.Focus(text); };
        return window.ShowDialog() == true;
    }

    internal static Schedule? Search(CalendarStore store, Window? owner)
    {
        var form = new DockPanel { Margin = new Thickness(18) };
        var (window, _) = CreateWindow("일정 검색", form, 560, owner);
        var fields = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(fields, Dock.Top);
        form.Children.Add(fields);
        Schedule? selected = null;
        var query = Input("", 32);
        query.MaxLength = 480;
        AutomationProperties.SetName(query, "검색어");
        var status = new TextBlock { Margin = new Thickness(0, 2, 0, 6), TextWrapping = TextWrapping.Wrap };
        status.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        DockPanel.SetDock(status, Dock.Top);
        form.Children.Add(status);
        var results = new StackPanel();
        var scroll = new ScrollViewer { Content = results, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        form.Children.Add(scroll);
        var search = DialogButton("검색", Refresh);
        search.IsDefault = true;
        search.Margin = new Thickness(8, 0, 0, 0);
        search.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        DockPanel.SetDock(search, Dock.Right);
        fields.Children.Add(search);
        fields.Children.Add(query);
        window.ContentRendered += (_, _) => Keyboard.Focus(query);
        return window.ShowDialog() == true ? selected : null;

        void Refresh()
        {
            results.Children.Clear();
            var keyword = query.Text.Trim();
            try
            {
                var matches = store.SearchSchedules(keyword);
                status.Text = keyword.Length == 0 ? "검색어를 입력하세요." : matches.Count == 0 ? "일치하는 일정이 없습니다." : $"일정 {matches.Count}건";
                foreach (var item in matches)
                {
                    var row = new StackPanel();
                    var when = item.AllDay ? $"{item.Start:yyyy-MM-dd} · 종일" : $"{item.Start:yyyy-MM-dd} · {item.Start:HH:mm}";
                    var date = new TextBlock { Text = when, FontSize = 11 };
                    date.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                    row.Children.Add(date);
                    var summary = new TextBlock { TextWrapping = TextWrapping.Wrap };
                    var text = item.Text.Replace('\n', ' ');
                    var index = item.Text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
                    if (index >= 0)
                    {
                        var start = Math.Max(0, index - 30);
                        var end = index + keyword.Length;
                        summary.Inlines.Add(new Run((start > 0 ? "…" : "") + text[start..index]));
                        var highlight = new Run(text[index..end]) { FontWeight = FontWeights.Bold };
                        highlight.SetResourceReference(TextElement.BackgroundProperty, "SelectionBrush");
                        summary.Inlines.Add(highlight);
                        summary.Inlines.Add(new Run(text[end..Math.Min(text.Length, end + 60)] + (end + 60 < text.Length ? "…" : "")));
                    }
                    else summary.Text = text;
                    row.Children.Add(summary);
                    var button = DialogButton("", () => { selected = item; window.DialogResult = true; });
                    button.Content = row;
                    button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    button.Margin = new Thickness(0, 0, 0, 6);
                    AutomationProperties.SetName(button, $"{when} {item.Text}");
                    results.Children.Add(button);
                }
                scroll.ScrollToTop();
            }
            catch (SqliteException ex) { status.Text = $"일정을 검색하지 못했습니다. {ex.Message}"; }
        }
    }

    private static bool ConfirmScheduleDelete(Schedule item, Window owner) =>
        Confirm("일정 삭제", item.RepeatMonthly ? "반복 일정 전체를 삭제할까요?" : "이 일정을 삭제할까요?", "삭제", owner);

    internal static (Window Window, Action<DateTime, long?> Select) CreateDayList(CalendarStore store, UIElement calendarPanel, Action changed)
    {
        var form = new DockPanel { Margin = new Thickness(18) };
        var heading = new TextBlock();
        var count = new TextBlock();
        var (window, _) = CreateWindow("", form, 420, Window.GetWindow(calendarPanel), count, titleLabel: heading);
        var day = DateTime.Today;
        long? matchId = null;
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(footer, Dock.Bottom);
        form.Children.Add(footer);
        var list = new StackPanel();
        var add = DialogButton("일정 추가", () => EditEntry(null));
        DayBoxIcons.SetButtonLabel(add, "일정 추가", DayBoxIcons.Plus);
        add.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        footer.Children.Add(add);
        var scroll = new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        form.Children.Add(scroll);
        window.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            window.Close();
        };
        return (window, (date, match) =>
        {
            day = date;
            matchId = match;
            heading.Text = day.ToString("M월 d일 dddd", Korean);
            window.Title = $"DayBox · {heading.Text}";
            scroll.ScrollToTop();
            Refresh();
        });

        void DeleteEntry(Schedule item)
        {
            var wasEnabled = calendarPanel.IsEnabled;
            calendarPanel.IsEnabled = false;
            try
            {
                if (!ConfirmScheduleDelete(item, window)) return;
                store.DeleteSchedule(item.Id);
            }
            catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
            {
                Alert("일정 삭제 실패", ex.Message, window);
                return;
            }
            finally { calendarPanel.IsEnabled = wasEnabled; }
            Refresh();
            changed();
        }

        void EditEntry(Schedule? item)
        {
            // 탐색기 자식 창에서도 편집 중 달력 입력 차단
            var wasEnabled = calendarPanel.IsEnabled;
            calendarPanel.IsEnabled = false;
            bool saved;
            try { saved = Edit(store, day, item, window); }
            finally { calendarPanel.IsEnabled = wasEnabled; }
            if (!saved) return;
            Refresh();
            changed();
        }

        void Refresh()
        {
            list.Children.Clear();
            var entries = store.ReadSchedules(day, day.AddDays(1));
            count.Text = $"일정 {entries.Count}건";
            if (entries.Count == 0)
            {
                var empty = new Border { Child = new TextBlock { Text = "등록된 일정이 없습니다.", TextWrapping = TextWrapping.Wrap } };
                empty.SetResourceReference(FrameworkElement.StyleProperty, "PanelCard");
                list.Children.Add(empty);
            }
            foreach (var item in entries)
            {
                var row = new DockPanel();
                var arrow = DayBoxIcons.Draw(DayBoxIcons.Right, 12, "MutedBrush");
                arrow.Margin = new Thickness(9, 0, 0, 0);
                DockPanel.SetDock(arrow, Dock.Right);
                row.Children.Add(arrow);
                var date = item.AllDay ? "종일" : item.Start.ToString("HH:mm");
                var time = new TextBlock { Text = date, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center };
                time.SetResourceReference(TextBlock.ForegroundProperty, "FocusBrush");
                var badge = new Border { Child = time, Width = 49, Padding = new Thickness(4), CornerRadius = new CornerRadius(5),
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) };
                badge.SetResourceReference(Border.BackgroundProperty, "SelectionBrush");
                DockPanel.SetDock(badge, Dock.Left);
                row.Children.Add(badge);
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var parts = item.Text.Split('\n', 2);
                text.Children.Add(new TextBlock { Text = item.DDay(DateTime.Today) is { } countdown ? $"{parts[0].TrimEnd()} - {countdown}" : parts[0].TrimEnd(), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.Bold });
                if (parts.Length == 2)
                {
                    var notes = new TextBlock { Text = parts[1], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
                    notes.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                    text.Children.Add(notes);
                }
                var period = item.AllDay ? item.End > item.Start.AddDays(1) ? $"{item.Start:M/d}–{item.End.AddDays(-1):M/d}" : "" :
                    $"{item.Start:M/d HH:mm} – {item.End:M/d HH:mm}";
                if (item.RepeatMonthly) period = period.Length == 0 ? "매달 반복" : $"{period} · 매달 반복";
                if (period.Length != 0)
                {
                    var detail = new TextBlock { Text = period, FontSize = 11, Margin = new Thickness(0, 3, 0, 0) };
                    detail.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                    text.Children.Add(detail);
                }
                row.Children.Add(text);
                var button = new Button { Content = row, HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6) };
                AutomationProperties.SetName(button, $"{date} {item.Text} 편집");
                AutomationProperties.SetHelpText(button, "오른쪽 클릭 또는 Shift+F10으로 삭제 메뉴 열기");
                var delete = new MenuItem { Header = "삭제" };
                delete.SetResourceReference(Control.ForegroundProperty, "ErrorBrush");
                delete.Click += (_, _) => DeleteEntry(item);
                button.ContextMenu = new ContextMenu { Items = { delete } };
                if (item.Id == matchId)
                {
                    button.SetResourceReference(Control.BackgroundProperty, "SelectionBrush");
                    button.SetResourceReference(Control.BorderBrushProperty, "FocusBrush");
                    button.Loaded += (_, _) => { button.BringIntoView(); Keyboard.Focus(button); };
                }
                button.Click += (_, _) =>
                {
                    if (store.FindSchedule(item.Id) is { } saved) EditEntry(saved);
                };
                list.Children.Add(button);
            }
        }
    }

    internal static (FrameworkElement Body, Panel Actions) Settings(CalendarStore store, CalendarOptions current, PanelAppearance appearance,
        Action cancel, Action<CalendarOptions, PanelAppearance> applied, Action<PanelAppearance> previewAppearance)
    {
        var form = new StackPanel();
        var error = ErrorText();
        var layoutContent = new StackPanel();
        var appearanceContent = new StackPanel();
        var layoutCard = SettingsGroup("표시 범위와 강조", DayBoxIcons.Calendar, layoutContent);
        var appearanceCard = SettingsGroup("배경과 글자", DayBoxIcons.Tune, appearanceContent);
        var groups = new Grid();
        groups.ColumnDefinitions.Add(new ColumnDefinition());
        groups.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        groups.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        groups.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        groups.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        groups.Children.Add(appearanceCard);
        groups.Children.Add(layoutCard);
        Grid.SetRow(layoutCard, 1);
        groups.SizeChanged += (_, e) =>
        {
            var wide = e.NewSize.Width >= 620;
            Grid.SetColumn(layoutCard, wide ? 2 : 0);
            Grid.SetRow(layoutCard, wide ? 0 : 1);
            groups.ColumnDefinitions[1].Width = new GridLength(wide ? 8 : 0);
            groups.ColumnDefinitions[2].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        };
        form.Children.Add(groups);
        var row = new UniformGridForm(layoutContent);
        var appearanceRow = new UniformGridForm(appearanceContent);
        var fonts = Choice(new[] {
            KeyValuePair.Create(CalendarOptions.DefaultFont, "나눔스퀘어"), KeyValuePair.Create("Malgun Gothic", "시스템 고딕"),
            KeyValuePair.Create("Batang", "명조"), KeyValuePair.Create("Consolas", "고정폭")
        }, current.Font, current.Font);
        var gap = Input(current.Gap.ToString());
        var style = row.Row();
        style.Left("글꼴", fonts);
        style.Right("셀 간격", gap);

        var days = new[] { DayOfWeek.Sunday, DayOfWeek.Monday }.Select(day => KeyValuePair.Create(day, Korean.DateTimeFormat.GetDayName(day)));
        var start = Choice(days, current.WeekStart, Korean.DateTimeFormat.GetDayName(current.WeekStart));
        var weekRow = row.Row();
        weekRow.Left("시작 요일", start);
        var today = new CheckBox { Content = "오늘 강조", IsChecked = current.HighlightToday };
        var weekend = new CheckBox { Content = "주말 강조", IsChecked = current.HighlightWeekend };
        var holidays = new CheckBox { Content = "한국 공휴일 표시", IsChecked = current.ShowKoreanHolidays };
        var flags = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
        flags.Children.Add(today);
        flags.Children.Add(weekend);
        flags.Children.Add(holidays);
        Grid.SetColumn(flags, 2);
        weekRow.Container.Children.Add(flags);
        var divider = new Border { Height = 1, Margin = new Thickness(0, 4, 0, 8) };
        divider.SetResourceReference(Border.BackgroundProperty, "OutlineBrush");
        layoutContent.Children.Add(divider);
        layoutContent.Children.Add(new TextBlock { Text = "이어 보기 범위", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 5) });
        var period = row.Row();
        var weeks = Choice(Enumerable.Range(3, 4).Select(value => KeyValuePair.Create(value, $"{value}주")), current.Weeks, $"{current.Weeks}주");
        var pastWeeks = Choice(new[] { KeyValuePair.Create(0, "이번 주부터"), KeyValuePair.Create(1, "1주 전부터"), KeyValuePair.Create(2, "2주 전부터") },
            current.PastWeeks, $"{current.PastWeeks}주 전부터");
        period.Left("표시할 전체 주 수", weeks);
        period.Right("표시 시작 주", pastWeeks);

        var background = appearanceRow.Row();
        var panelColor = new DayBoxColorField(appearance.BackgroundColor, "PanelBrush");
        background.Left("패널 배경색", panelColor);
        var opacity = new Slider
        {
            Minimum = Math.Min(35, appearance.BackgroundOpacity), Maximum = 100, TickFrequency = 1,
            IsSnapToTickEnabled = true, Value = appearance.BackgroundOpacity, Height = 34
        };
        var opacityLabel = new TextBlock { Margin = new Thickness(0, 2, 0, 3), FontWeight = FontWeights.Bold };
        var opacityField = new StackPanel();
        opacityField.Children.Add(opacityLabel);
        opacityField.Children.Add(opacity);
        Grid.SetColumn(opacityField, 2);
        background.Container.Children.Add(opacityField);
        AutomationProperties.SetName(opacity, "배경 불투명도");

        var colors = appearanceRow.Row();
        var dateColor = new DayBoxColorField(ThemeColor(current.DateColor, CalendarOptions.DefaultDateColor), "TextBrush");
        var eventColor = new DayBoxColorField(ThemeColor(current.EventColor, CalendarOptions.DefaultEventColor), "CalendarEventBrush");
        colors.Left("날짜 색", dateColor);
        colors.Right("일정 글자 색", eventColor);
        var sizes = appearanceRow.Row();
        var dateSize = Input(current.DateSize.ToString());
        var eventSize = Input(current.EventSize.ToString());
        sizes.Left("날짜 글자 크기", dateSize);
        sizes.Right("일정 글자 크기", eventSize);
        var reset = DialogButton("테마 기본 색으로 되돌리기", () =>
        {
            panelColor.Value = null;
            dateColor.Value = null;
            eventColor.Value = null;
        });
        DayBoxIcons.SetButtonLabel(reset, "테마 기본 색으로 되돌리기", DayBoxIcons.Refresh);
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        reset.Margin = new Thickness(0, 2, 0, 0);
        appearanceContent.Children.Add(reset);

        var reference = DateTime.Today;
        var previewEvents = store.ReadSchedules(reference.AddDays(-55), reference.AddDays(56));
        var previewBody = new StackPanel();
        var previewCard = SettingsGroup("이어 보기 미리보기", DayBoxIcons.Eye, previewBody);
        form.Children.Add(previewCard);
        foreach (var field in new[] { gap, dateSize, eventSize })
            field.TextChanged += (_, _) => RefreshPreview();
        foreach (var field in new[] { start, fonts, weeks, pastWeeks })
            field.SelectionChanged += (_, _) => RefreshPreview();
        foreach (var field in new[] { panelColor, dateColor, eventColor })
            field.ColorChanged += (_, _) => RefreshPreview();
        foreach (var field in new[] { today, weekend, holidays })
        {
            field.Checked += (_, _) => RefreshPreview();
            field.Unchecked += (_, _) => RefreshPreview();
        }
        opacity.ValueChanged += (_, _) => RefreshPreview();
        RefreshPreview();
        form.Children.Add(error);
        var actions = ActionButtons("적용", cancel, () =>
        {
            var nextAppearance = DraftAppearance();
            if (!TryBuildOptions(out var next) || !TrySave(error, () => store.SaveCalendarAppearance(next, nextAppearance))) return;
            applied(next, nextAppearance);
        });
        return (form, actions);

        PanelAppearance DraftAppearance() => appearance with { BackgroundOpacity = (int)opacity.Value, BackgroundColor = panelColor.Value };

        void RefreshPreview()
        {
            opacityLabel.Text = $"배경 불투명도 {opacity.Value:0}%";
            previewAppearance(DraftAppearance());
            if (!TryBuildOptions(out var next)) return;
            var (first, count) = DisplayRange(reference, next with { MonthView = false });
            var last = first.AddDays(count * 7 - 1);
            var font = next.Font == CalendarOptions.DefaultFont ? App.UiFont : new FontFamily(next.Font);
            previewBody.Children.Clear();
            var relative = new[] { next.PastWeeks == 0 ? "" : $"지난 {next.PastWeeks}주", "이번 주",
                count - next.PastWeeks == 1 ? "" : $"다음 {count - next.PastWeeks - 1}주" };
            previewBody.Children.Add(new TextBlock { Text = $"{first:M월 d일} – {last:M월 d일}   {string.Join(" + ", relative.Where(s => s.Length != 0))}",
                FontWeight = FontWeights.Bold, Margin = new Thickness(2, 0, 2, 8), TextWrapping = TextWrapping.Wrap });
            var weekdays = new UniformGrid { Columns = 7, Rows = 1, Margin = new Thickness(0, 0, 0, 4) };
            for (var column = 0; column < 7; column++)
            {
                var weekday = first.AddDays(column).DayOfWeek;
                var label = new TextBlock { Text = Korean.DateTimeFormat.GetShortestDayName(weekday), HorizontalAlignment = HorizontalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty, WeekendAccent(weekday, next.HighlightWeekend) ?? "MutedBrush");
                weekdays.Children.Add(label);
            }
            previewBody.Children.Add(weekdays);
            var grid = new Grid();
            previewBody.Children.Add(grid);
            BuildDateGrid(grid, first, last.AddDays(1), true, next.Gap, day =>
            {
                var sample = previewEvents.FirstOrDefault(item => item.Overlaps(day))?.Text;
                var labels = new StackPanel { Margin = new Thickness(4), ClipToBounds = true };
                var weekendAccent = WeekendAccent(day.DayOfWeek, next.HighlightWeekend);
                var dateLabel = PreviewLabel(day.Day.ToString(Korean), next.DateSize, next.DateColor,
                    CalendarOptions.DefaultDateColor, weekendAccent ?? "TextBrush");
                labels.Children.Add(DateHeading(dateLabel, next.ShowKoreanHolidays ? KoreanPublicHolidays.NameOn(day) : null));
                labels.Children.Add(PreviewLabel(sample ?? (day == reference ? "예시 일정" : ""), next.EventSize,
                    next.EventColor, CalendarOptions.DefaultEventColor, "CalendarEventBrush"));
                var inner = new Grid();
                var fill = new Border { Opacity = opacity.Value / 100, CornerRadius = new CornerRadius(4) };
                if (weekendAccent is not null)
                    fill.SetResourceReference(Border.BackgroundProperty, "CalendarWeekendBrush");
                else if (string.Equals(next.CellColor, CalendarOptions.DefaultCellColor, StringComparison.OrdinalIgnoreCase))
                    fill.SetResourceReference(Border.BackgroundProperty, "CardBrush");
                else fill.Background = ProductPanel.BrushFrom(next.CellColor);
                inner.Children.Add(fill);
                inner.Children.Add(labels);
                var cell = new Border { Child = inner, CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(next.Gap / 2.0), BorderThickness = new Thickness(1) };
                cell.SetResourceReference(Border.BorderBrushProperty, next.HighlightToday && day == reference ? "SuccessBrush" : "OutlineBrush");
                return cell;

                TextBlock PreviewLabel(string value, double size, string color, string themeDefault, string themeKey)
                {
                    var text = new TextBlock { Text = value, FontFamily = font, FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis };
                    if (ThemeColor(color, themeDefault) is null)
                        text.SetResourceReference(TextBlock.ForegroundProperty, themeKey);
                    else text.Foreground = ProductPanel.BrushFrom(color);
                    return text;
                }
            });
        }

        bool TryBuildOptions(out CalendarOptions result)
        {
            result = current;
            if (weeks.SelectedValue is not int weekCount || pastWeeks.SelectedValue is not int pastCount || pastCount >= weekCount ||
                !Within(gap, 0, Math.Max(9, current.Gap), out var space) ||
                !Within(dateSize, 9, 24, out var daySize) || !Within(eventSize, 9, 22, out var textSize))
            {
                error.Text = "표시 주 범위, 셀 간격 또는 글자 크기를 확인하세요.";
                return false;
            }
            error.Text = "";
            result = new CalendarOptions
            {
                MonthView = current.MonthView, WeekStart = (DayOfWeek)start.SelectedValue,
                Weeks = weekCount, PastWeeks = pastCount, Gap = space, Font = (string)fonts.SelectedValue,
                DateSize = daySize, EventSize = textSize, DateColor = dateColor.Value ?? CalendarOptions.DefaultDateColor,
                EventColor = eventColor.Value ?? CalendarOptions.DefaultEventColor, CellColor = current.CellColor,
                HighlightToday = today.IsChecked == true, HighlightWeekend = weekend.IsChecked == true,
                ShowKoreanHolidays = holidays.IsChecked == true
            };
            return true;
        }
    }

    internal static string? WeekendAccent(DayOfWeek day, bool highlight) => highlight ? day switch
    {
        DayOfWeek.Saturday => "CalendarSaturdayBrush",
        DayOfWeek.Sunday => "CalendarSundayBrush",
        _ => null
    } : null;

    internal static FrameworkElement DateHeading(TextBlock date, string? holiday, bool compact = false)
    {
        if (holiday is null) return date;
        var heading = new DockPanel();
        var label = new TextBlock
        {
            Text = holiday, FontFamily = date.FontFamily, FontSize = compact ? 9 : Math.Clamp(date.FontSize - 2, 9, 12),
            Margin = compact ? new Thickness(0) : new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = compact ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        label.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
        DockPanel.SetDock(date, compact ? Dock.Top : Dock.Left);
        heading.Children.Add(date);
        heading.Children.Add(label);
        return heading;
    }

    private static string? ThemeColor(string value, string original) =>
        string.Equals(value, original, StringComparison.OrdinalIgnoreCase) ? null : value;

    private static ComboBox Choice<T>(IEnumerable<KeyValuePair<T, string>> options, T selected, string selectedLabel)
    {
        var entries = options.ToList();
        if (!entries.Any(entry => EqualityComparer<T>.Default.Equals(entry.Key, selected)))
            entries.Add(KeyValuePair.Create(selected, selectedLabel));
        return new ComboBox { ItemsSource = entries, DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedValue = selected };
    }

    private static Border SettingsGroup(string title, string icon, StackPanel content)
    {
        var root = new StackPanel();
        var heading = DayBoxIcons.Label(title, icon);
        heading.SetValue(TextElement.FontWeightProperty, FontWeights.Bold);
        heading.SetValue(TextElement.FontSizeProperty, 16.0);
        heading.Margin = new Thickness(0, 0, 0, 9);
        root.Children.Add(heading);
        root.Children.Add(content);
        var card = new Border { Child = root, Margin = new Thickness(0, 0, 0, 8) };
        card.SetResourceReference(FrameworkElement.StyleProperty, "PanelCard");
        return card;
    }

    internal static DateTime WeekStart(DateTime day, DayOfWeek start) => day.Date.AddDays(-((7 + (int)day.DayOfWeek - (int)start) % 7));

    internal static (DateTime First, int Weeks) DisplayRange(DateTime anchor, CalendarOptions options)
    {
        if (!options.MonthView) return (WeekStart(anchor, options.WeekStart).AddDays(-options.PastWeeks * 7), options.Weeks);
        var month = new DateTime(anchor.Year, anchor.Month, 1);
        var first = WeekStart(month, options.WeekStart);
        var last = WeekStart(month.AddMonths(1).AddDays(-1), options.WeekStart);
        return (first, (last - first).Days / 7 + 1);
    }

    internal static void BuildDateGrid(Grid grid, DateTime first, DateTime end, bool splitMonths, int gap,
        Func<DateTime, FrameworkElement> createCell)
    {
        grid.Children.Clear();
        grid.RowDefinitions.Clear();
        if (grid.ColumnDefinitions.Count == 0)
            for (var column = 0; column < 7; column++) grid.ColumnDefinitions.Add(new ColumnDefinition());

        for (var day = first; day < end; day = day.AddDays(1))
        {
            var column = (day - first).Days % 7;
            if (column == 0) grid.RowDefinitions.Add(new RowDefinition());
            if (splitMonths && day.Day == 1)
            {
                if (column == 0) grid.RowDefinitions[^1].Height = GridLength.Auto;
                var label = new TextBlock { Text = $"{day.Month}월", FontSize = 12, FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                AutomationProperties.SetName(label, $"{day.Year}년 {day.Month}월");
                var marker = new Border { Child = label, VerticalAlignment = VerticalAlignment.Bottom,
                    CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(1, 3, 1, 3),
                    Margin = new Thickness(gap / 2.0), IsHitTestVisible = false };
                marker.SetResourceReference(Border.BackgroundProperty, "SelectionBrush");
                marker.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
                AddAt(marker, column);
                grid.RowDefinitions.Add(new RowDefinition());
            }
            AddAt(createCell(day), column);
        }

        void AddAt(FrameworkElement item, int column)
        {
            Grid.SetRow(item, grid.RowDefinitions.Count - 1);
            Grid.SetColumn(item, column);
            grid.Children.Add(item);
        }
    }

    private static bool Within(TextBox field, int min, int max, out int value) => int.TryParse(field.Text, out value) && value >= min && value <= max;

    internal static bool TrySave(TextBlock status, Action save)
    {
        try { save(); return true; }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            status.Text = $"저장하지 못했습니다. {ex.Message}";
            return false;
        }
    }

    internal static (Window Window, TextBlock Error) CreateWindow(string title, FrameworkElement content, int width, Window? owner,
        TextBlock? subtitle = null, int height = 0, int minWidth = 0, int minHeight = 0, string closeLabel = "닫기",
        string? titleIcon = null, TextBlock? titleLabel = null)
    {
        var resizable = height > 0;
        var window = new Window
        {
            Title = $"DayBox · {title}", Width = width, Height = resizable ? height : double.NaN,
            MinWidth = minWidth, MinHeight = minHeight, SizeToContent = resizable ? SizeToContent.Manual : SizeToContent.Height,
            ResizeMode = resizable ? ResizeMode.CanResize : ResizeMode.NoResize, FontFamily = App.UiFont, FontSize = 13,
            WindowStyle = WindowStyle.None, AllowsTransparency = !resizable, Background = Brushes.Transparent,
            MaxHeight = SystemParameters.WorkArea.Height, MaxWidth = SystemParameters.WorkArea.Width,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            ShowInTaskbar = owner is null
        };
        if (resizable)
        {
            window.SetResourceReference(Control.BackgroundProperty, "PanelBrush");
            System.Windows.Shell.WindowChrome.SetWindowChrome(window, new System.Windows.Shell.WindowChrome
            {
                CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0)
            });
        }
        window.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        if (owner is not null) window.Owner = owner;

        var body = new DockPanel();
        window.Content = new Border { Child = body, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(resizable ? 0 : 14) };
        ((Border)window.Content).SetResourceReference(Border.BackgroundProperty, "PanelBrush");
        ((Border)window.Content).SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
        var header = new DockPanel { Margin = new Thickness(18, 16, 18, 0) };
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);
        var close = new Button { Content = DayBoxIcons.Draw(DayBoxIcons.Close, 12), Width = 33, Height = 33, Padding = new Thickness(0), IsCancel = true };
        AutomationProperties.SetName(close, closeLabel);
        close.ToolTip = closeLabel;
        close.Click += (_, _) => window.Close();
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        if (titleIcon is not null)
        {
            var badge = DayBoxIcons.Badge(titleIcon);
            badge.Width = badge.Height = 34;
            badge.Margin = new Thickness(0, 0, 9, 0);
            header.Children.Add(badge);
        }
        var labels = new StackPanel { Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center };
        titleLabel ??= new TextBlock();
        titleLabel.Text = title;
        titleLabel.FontSize = 22;
        titleLabel.FontWeight = FontWeights.Bold;
        titleLabel.TextWrapping = TextWrapping.Wrap;
        labels.Children.Add(titleLabel);
        if (subtitle is not null)
        {
            subtitle.Margin = new Thickness(0, 4, 0, 0);
            subtitle.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            labels.Children.Add(subtitle);
        }
        labels.MouseLeftButtonDown += (_, e) =>
        {
            if (resizable && e.ClickCount == 2)
                window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            else if (e.LeftButton == MouseButtonState.Pressed && window.WindowState == WindowState.Normal) window.DragMove();
        };
        header.Children.Add(labels);
        var divider = new Border { Height = 1, Margin = new Thickness(18, 11, 18, 0) };
        divider.SetResourceReference(Border.BackgroundProperty, "OutlineBrush");
        DockPanel.SetDock(divider, Dock.Top);
        body.Children.Add(divider);
        body.Children.Add(content);
        return (window, ErrorText());
    }

    internal static void Alert(string title, string message, Window? owner = null)
    {
        var body = new StackPanel { Margin = new Thickness(18) };
        var (window, _) = CreateWindow(title, body, 410, owner);
        body.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        var ok = DialogButton("확인", window.Close);
        ok.IsDefault = true;
        ok.HorizontalAlignment = HorizontalAlignment.Right;
        ok.Margin = new Thickness(0, 14, 0, 0);
        body.Children.Add(ok);
        window.ShowDialog();
    }

    internal static bool Confirm(string title, string message, string action, Window? owner = null)
    {
        var body = new StackPanel { Margin = new Thickness(18) };
        var (window, _) = CreateWindow(title, body, 410, owner);
        body.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var actions = AddActions(body, window, action, () => window.DialogResult = true);
        ((Button)actions.Children[1]).IsDefault = false;
        window.ContentRendered += (_, _) => ((Button)actions.Children[0]).Focus();
        return window.ShowDialog() == true;
    }

    internal static TextBlock ErrorText()
    {
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        error.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        return error;
    }

    internal static TextBox Input(string text, int height = 28, bool multiline = false) => new()
    {
        Text = text, MinHeight = height, VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center,
        AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
        VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled
    };

    private static string FormatDate(DateTime date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static DateTime? ReadDate(TextBox text) =>
        DateTime.TryParseExact(text.Text.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static bool TryReadTime(TextBox text, out TimeOnly time) =>
        TimeOnly.TryParseExact(text.Text.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static (TextBox Text, DockPanel Field) DateInput(DateTime? value, DateTime initialMonth, string label)
    {
        var calendar = new Calendar { Language = XmlLanguage.GetLanguage("ko-KR") };
        calendar.SetResourceReference(Calendar.CalendarDayButtonStyleProperty, "ScheduleDayButton");
        calendar.SetResourceReference(Calendar.CalendarButtonStyleProperty, "ScheduleMonthButton");
        calendar.SetResourceReference(Calendar.CalendarItemStyleProperty, "ScheduleCalendarItem");
        var (text, field, choose, popup) = PickerInput(value is { } date ? FormatDate(date) : "", label,
            DayBoxIcons.Calendar, calendar);
        choose.ToolTip = "달력에서 " + label + " 선택";
        var initializing = false;
        choose.Click += (_, _) =>
        {
            var selected = ReadDate(text);
            initializing = true;
            calendar.DisplayMode = CalendarMode.Month;
            calendar.DisplayDate = selected ?? initialMonth;
            calendar.SelectedDate = selected;
            initializing = false;
            popup.IsOpen = true;
            calendar.Focus();
        };
        calendar.SelectedDatesChanged += (_, _) =>
        {
            if (initializing || calendar.SelectedDate is not { } selected) return;
            text.Text = FormatDate(selected);
            popup.IsOpen = false;
            choose.Focus();
        };
        return (text, field);
    }

    private static (TextBox Text, DockPanel Field) TimeInput(string value, string label)
    {
        var body = new StackPanel();
        var (text, field, choose, popup) = PickerInput(value, label, DayBoxIcons.Clock, body);
        var values = new WrapPanel();
        var hours = TimeList(24);
        hours.Margin = new Thickness(0, 0, 4, 0);
        var minutes = TimeList(60);
        AutomationProperties.SetName(hours, "시");
        AutomationProperties.SetName(minutes, "분");
        values.Children.Add(hours);
        values.Children.Add(minutes);
        body.Children.Add(values);
        var apply = DialogButton("적용", () => { text.Text = $"{hours.SelectedItem}:{minutes.SelectedItem}"; popup.IsOpen = false; choose.Focus(); });
        apply.Margin = new Thickness(0, 6, 0, 0);
        apply.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        body.Children.Add(apply);
        choose.Click += (_, _) =>
        {
            if (!TryReadTime(text, out var initial))
                initial = TimeOnly.ParseExact(value, "HH:mm", CultureInfo.InvariantCulture);
            hours.SelectedIndex = initial.Hour;
            minutes.SelectedIndex = initial.Minute;
            popup.IsOpen = true;
            hours.ScrollIntoView(hours.SelectedItem);
            minutes.ScrollIntoView(minutes.SelectedItem);
            hours.UpdateLayout();
            if (hours.ItemContainerGenerator.ContainerFromIndex(hours.SelectedIndex) is ListBoxItem item) item.Focus();
        };
        return (text, field);

        static ListBox TimeList(int count)
        {
            var list = new ListBox { ItemsSource = Enumerable.Range(0, count).Select(i => i.ToString("00", CultureInfo.InvariantCulture)),
                Width = 64, Height = 132 };
            list.SetResourceReference(FrameworkElement.StyleProperty, "FileList");
            list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "FileListRow");
            return list;
        }
    }

    private static (TextBox Text, DockPanel Field, Button Choose, Popup Popup) PickerInput(
        string value, string label, string icon, FrameworkElement body)
    {
        var field = new DockPanel();
        var text = Input(value, 34);
        text.SetResourceReference(Control.BackgroundProperty, "CardBrush");
        text.SetResourceReference(TextBox.SelectionBrushProperty, "AccentBrush");
        AutomationProperties.SetName(text, label);
        var choose = new Button { Content = DayBoxIcons.Draw(icon, 14), Width = 34, Padding = new Thickness(0),
            Margin = new Thickness(4, 0, 0, 0), ToolTip = label + " 선택" };
        AutomationProperties.SetName(choose, label + " 선택");
        var frame = new Border { Child = body, Padding = new Thickness(6), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
        frame.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        frame.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
        var popup = new Popup { Child = frame, PlacementTarget = choose, Placement = PlacementMode.Bottom,
            AllowsTransparency = true, StaysOpen = false };
        frame.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            popup.IsOpen = false;
            choose.Focus();
        };
        DockPanel.SetDock(choose, Dock.Right);
        field.Children.Add(choose);
        field.Children.Add(text);
        return (text, field, choose, popup);
    }

    internal static Button DialogButton(string title, Action click)
    {
        var button = new Button { Content = title, MinWidth = 64, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(4, 8, 0, 0) };
        button.Click += (_, _) => click();
        return button;
    }

    internal static StackPanel AddActions(Panel form, Window window, string label, Action save)
    {
        var actions = ActionButtons(label, () => window.DialogResult = false, save);
        form.Children.Add(actions);
        ((Button)actions.Children[0]).IsCancel = true;
        ((Button)actions.Children[1]).IsDefault = true;
        return actions;
    }

    internal static StackPanel ActionButtons(string label, Action onCancel, Action save)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = DialogButton("취소", onCancel);
        DayBoxIcons.SetButtonLabel(cancel, "취소", DayBoxIcons.Close);
        actions.Children.Add(cancel);
        var apply = DialogButton(label, save);
        DayBoxIcons.SetButtonLabel(apply, label, DayBoxIcons.Check);
        apply.Style = (Style)Application.Current.FindResource("PrimaryButton");
        actions.Children.Add(apply);
        return actions;
    }

    internal static void AddField(Panel form, string name, FrameworkElement input)
    {
        form.Children.Add(new TextBlock { Text = name, Margin = new Thickness(0, 2, 0, 3) });
        AutomationProperties.SetName(input, name);
        form.Children.Add(input);
    }

    private sealed class UniformGridForm(Panel form)
    {
        public (Grid Container, Action<string, FrameworkElement> Left, Action<string, FrameworkElement> Right) Row()
        {
            var columns = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            columns.ColumnDefinitions.Add(new ColumnDefinition());
            var left = new StackPanel();
            var right = new StackPanel();
            Grid.SetColumn(right, 2);
            columns.Children.Add(left);
            columns.Children.Add(right);
            form.Children.Add(columns);
            return (columns, (name, field) => AddField(left, name, field), (name, field) => AddField(right, name, field));
        }
    }
}
