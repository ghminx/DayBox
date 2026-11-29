using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal static class CalendarDialogs
{
    private static readonly CultureInfo Korean = CultureInfo.GetCultureInfo("ko-KR");
    private const string DatePattern = "yyyy-MM-dd";

    internal static bool Edit(CalendarStore store, DateTime day, Schedule? item, Window? owner = null)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CreateWindow(item is null ? "일정 추가" : "일정 수정", form, 460, owner);
        var allDay = new CheckBox { Content = "종일", IsChecked = item?.AllDay ?? true, Margin = new Thickness(0, 6, 0, 8) };
        var start = item?.Start ?? day;
        var end = item?.End ?? day.AddDays(1);
        var finish = allDay.IsChecked == true ? end.AddDays(-1) : end;
        var text = Input(item?.Text ?? "", 84, multiline: true);
        var dates = new UniformGridForm(form);
        AddField(form, "일정 내용", text);
        form.Children.Add(allDay);
        var row = dates.Row();
        var startDate = Input(start.ToString(DatePattern, CultureInfo.InvariantCulture));
        var endDate = Input(finish.ToString(DatePattern, CultureInfo.InvariantCulture));
        row.Left("시작 날짜 (YYYY-MM-DD)", startDate);
        row.Right("마지막 날짜 (YYYY-MM-DD)", endDate);
        var times = dates.Row();
        var startTime = Input(item is { AllDay: false } ? start.ToString("HH:mm") : "09:00");
        var endTime = Input(item is { AllDay: false } ? end.ToString("HH:mm") : "10:00");
        times.Left("시작 시각 (HH:mm)", startTime);
        times.Right("종료 시각 (HH:mm)", endTime);
        times.Container.Visibility = allDay.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
        allDay.Checked += (_, _) => times.Container.Visibility = Visibility.Collapsed;
        allDay.Unchecked += (_, _) => times.Container.Visibility = Visibility.Visible;
        form.Children.Add(error);
        AddActions(form, window, "저장", () =>
        {
            var title = text.Text.Trim();
            if (title.Length == 0) { error.Text = "일정 내용을 입력하세요."; Keyboard.Focus(text); return; }
            if (!DateTime.TryParseExact(startDate.Text.Trim(), DatePattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out var startsAt) ||
                !DateTime.TryParseExact(endDate.Text.Trim(), DatePattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out var endsAt))
            {
                error.Text = "날짜는 YYYY-MM-DD 형식으로 입력하세요.";
                return;
            }

            if (allDay.IsChecked == true)
            {
                if (endsAt == DateTime.MaxValue.Date) { error.Text = "마지막 날짜를 확인하세요."; return; }
                endsAt = endsAt.AddDays(1);
            }
            else
            {
                if (!TimeOnly.TryParseExact(startTime.Text.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var from) ||
                    !TimeOnly.TryParseExact(endTime.Text.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
                {
                    error.Text = "시각은 HH:mm 형식으로 입력하세요.";
                    return;
                }
                startsAt += from.ToTimeSpan();
                endsAt += to.ToTimeSpan();
            }
            if (endsAt <= startsAt) { error.Text = "종료는 시작보다 늦어야 합니다."; return; }
            if (TrySave(error, () => store.SaveSchedule(new Schedule(item?.Id ?? 0, title, allDay.IsChecked == true, startsAt, endsAt))))
                window.DialogResult = true;
        });
        FocusManager.SetFocusedElement(window, text);
        window.ContentRendered += (_, _) => { window.Activate(); Keyboard.Focus(text); };
        return window.ShowDialog() == true;
    }

    internal static void ViewDay(CalendarStore store, DateTime day)
    {
        var form = new DockPanel { Margin = new Thickness(18), LastChildFill = true };
        var (window, error) = CreateWindow(day.ToString("M월 d일 dddd 일정", Korean), form, 530, null);
        window.Height = 435;
        window.SizeToContent = SizeToContent.Manual;
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(footer, Dock.Bottom);
        form.Children.Add(footer);
        DockPanel.SetDock(error, Dock.Bottom);
        form.Children.Add(error);
        var empty = new TextBlock { Text = "등록된 일정이 없습니다.", Margin = new Thickness(6) };
        DockPanel.SetDock(empty, Dock.Top);
        form.Children.Add(empty);
        var list = new ListBox { HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "DayAgendaItem");
        AutomationProperties.SetName(list, "등록된 일정");
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        form.Children.Add(list);
        var modify = DialogButton("수정", () =>
        {
            if (list.SelectedItem is ListBoxItem { Tag: Schedule item } && Edit(store, day, item, window)) Refresh();
        });
        var delete = DialogButton("삭제", () =>
        {
            if (list.SelectedItem is not ListBoxItem { Tag: Schedule item }) return;
            var confirmed = MessageBox.Show(window, "이 일정을 삭제할까요?", "DayBox", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (confirmed == MessageBoxResult.Yes && TrySave(error, () => store.DeleteSchedule(item.Id))) Refresh();
        });
        modify.IsEnabled = delete.IsEnabled = false;
        footer.Children.Add(DialogButton("일정 추가", () => { if (Edit(store, day, null, window)) Refresh(); }));
        footer.Children.Add(modify);
        footer.Children.Add(delete);
        var close = DialogButton("닫기", () => window.DialogResult = false);
        close.IsCancel = true;
        footer.Children.Add(close);
        list.SelectionChanged += (_, _) => modify.IsEnabled = delete.IsEnabled = list.SelectedItem is not null;
        list.MouseDoubleClick += (_, _) => { if (modify.IsEnabled && list.IsMouseOver && list.SelectedItem is ListBoxItem { IsMouseOver: true, Tag: Schedule item } && Edit(store, day, item, window)) Refresh(); };
        Refresh();
        window.ShowDialog();

        void Refresh()
        {
            error.Text = "";
            list.Items.Clear();
            foreach (var item in store.ReadSchedules(day, day.AddDays(1)))
            {
                var label = item.AllDay
                    ? (item.End - item.Start).TotalDays == 1 ? "종일" : $"종일 · {item.Start:M/d}–{item.End.AddDays(-1):M/d}"
                    : $"{item.Start:M/d HH:mm} – {item.End:M/d HH:mm}";
                var description = $"{label}\n{item.Text}";
                var rowContent = new DockPanel();
                var time = new TextBlock { Text = item.AllDay ? "종일" : item.Start.ToString("HH:mm"), Width = 58, FontWeight = FontWeights.SemiBold };
                time.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                rowContent.Children.Add(time);
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap });
                if (!item.AllDay || item.End > item.Start.AddDays(1))
                {
                    var period = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 3, 0, 0) };
                    period.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                    text.Children.Add(period);
                }
                rowContent.Children.Add(text);
                var row = new ListBoxItem { Content = rowContent, Tag = item };
                AutomationProperties.SetName(row, description);
                list.Items.Add(row);
            }
            empty.Visibility = list.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }
    }

    internal static void Settings(CalendarStore store, CalendarOptions current, Action<CalendarOptions> preview)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CreateWindow("달력 표시 설정", form, 480, null);
        var row = new UniformGridForm(form);
        var view = new ComboBox { ItemsSource = new[] { "이어 보기", "월간 보기" }, SelectedIndex = current.MonthView ? 1 : 0 };
        var start = new ComboBox { ItemsSource = Korean.DateTimeFormat.DayNames, SelectedIndex = (int)current.WeekStart };
        var layout = row.Row();
        layout.Left("기본 보기", view);
        layout.Right("주 시작 요일", start);
        var period = row.Row();
        var weeks = Input(current.Weeks.ToString());
        var pastWeeks = Input(current.PastWeeks.ToString());
        period.Left("표시 주 수 (2–8)", weeks);
        period.Right("지나간 주 수", pastWeeks);
        var fonts = new ComboBox { ItemsSource = new[] { CalendarOptions.DefaultFont, "Malgun Gothic", "Batang", "Gulim" }, SelectedItem = current.Font };
        var gap = Input(current.Gap.ToString());
        var style = row.Row();
        style.Left("달력 글꼴", fonts);
        style.Right("셀 간격 (0–10)", gap);
        var sizes = row.Row();
        var dateSize = Input(current.DateSize.ToString());
        var eventSize = Input(current.EventSize.ToString());
        sizes.Left("날짜 글자 (10–20)", dateSize);
        sizes.Right("일정 글자 (9–18)", eventSize);
        var colors = row.Row();
        var dateColor = Input(current.DateColor);
        var eventColor = Input(current.EventColor);
        colors.Left("날짜 색 (#RRGGBB)", dateColor);
        colors.Right("일정 색 (#RRGGBB)", eventColor);
        var highlight = row.Row();
        var cellColor = Input(current.CellColor);
        highlight.Left("셀 배경색 (#RRGGBB)", cellColor);
        var today = new CheckBox { Content = "오늘 강조", IsChecked = current.HighlightToday };
        var weekend = new CheckBox { Content = "주말 강조", IsChecked = current.HighlightWeekend };
        var flags = new StackPanel();
        flags.Children.Add(today);
        flags.Children.Add(weekend);
        highlight.Right("날짜 강조", flags);
        form.Children.Add(error);
        var saved = false;
        var buttons = AddActions(form, window, "적용", () =>
        {
            if (!TryBuildOptions(out var next) || !TrySave(error, () => store.SaveOptions(next))) return;
            saved = true;
            preview(next);
            window.DialogResult = true;
        });
        buttons.Children.Insert(0, DialogButton("미리 보기", () => { if (TryBuildOptions(out var next)) preview(next); }));
        window.Closed += (_, _) => { if (!saved) preview(current); };
        window.ShowDialog();

        bool TryBuildOptions(out CalendarOptions result)
        {
            result = current;
            if (!Within(weeks, 2, 8, out var weekCount) || !Within(pastWeeks, 0, weekCount - 1, out var pastCount) ||
                !Within(gap, 0, 10, out var space) || !Within(dateSize, 10, 20, out var daySize) || !Within(eventSize, 9, 18, out var textSize))
            {
                error.Text = "숫자 범위를 확인하세요. 지나간 주 수는 표시 주 수보다 작아야 합니다.";
                return false;
            }
            if (!CalendarOptions.IsColor(dateColor.Text) || !CalendarOptions.IsColor(eventColor.Text) || !CalendarOptions.IsColor(cellColor.Text))
            {
                error.Text = "색상은 #RRGGBB 형식으로 입력하세요.";
                return false;
            }
            error.Text = "";
            result = new CalendarOptions
            {
                MonthView = view.SelectedIndex == 1, WeekStart = (DayOfWeek)start.SelectedIndex,
                Weeks = weekCount, PastWeeks = pastCount, Gap = space, Font = (string?)fonts.SelectedItem ?? current.Font,
                DateSize = daySize, EventSize = textSize, DateColor = dateColor.Text.Trim(), EventColor = eventColor.Text.Trim(),
                CellColor = cellColor.Text.Trim(), HighlightToday = today.IsChecked == true, HighlightWeekend = weekend.IsChecked == true
            };
            return true;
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

    internal static (Window Window, TextBlock Error) CreateWindow(string title, FrameworkElement content, int width, Window? owner)
    {
        var error = new TextBlock { Foreground = (Brush)Application.Current.FindResource("ErrorBrush"), TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetLiveSetting(error, AutomationLiveSetting.Polite);
        var window = new Window
        {
            Title = $"DayBox · {title}", Content = content, Width = width, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, FontFamily = App.UiFont, FontSize = 13,
            Background = (Brush)Application.Current.FindResource("PanelBrush"), Foreground = (Brush)Application.Current.FindResource("TextBrush"),
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            ShowInTaskbar = owner is null
        };
        if (owner is not null) window.Owner = owner;
        return (window, error);
    }

    internal static TextBox Input(string text, int height = 28, bool multiline = false) => new()
    {
        Text = text, MinHeight = height, VerticalContentAlignment = multiline ? VerticalAlignment.Top : VerticalAlignment.Center,
        AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
        VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled
    };

    internal static Button DialogButton(string title, Action click)
    {
        var button = new Button { Content = title, MinWidth = 64, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(4, 8, 0, 0) };
        button.Click += (_, _) => click();
        return button;
    }

    internal static StackPanel AddActions(Panel form, Window window, string label, Action save)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = DialogButton("취소", () => window.DialogResult = false);
        cancel.IsCancel = true;
        actions.Children.Add(cancel);
        var apply = DialogButton(label, save);
        apply.Style = (Style)Application.Current.FindResource("PrimaryButton");
        apply.IsDefault = true;
        actions.Children.Add(apply);
        form.Children.Add(actions);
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
