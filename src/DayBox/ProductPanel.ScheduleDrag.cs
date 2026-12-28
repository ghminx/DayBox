using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal partial class ProductPanel
{
    private void EnableScheduleDrag(Button cell, Border entry, Schedule item, DateTime day)
    {
        entry.Cursor = Cursors.Hand;
        entry.PreviewMouseLeftButtonDown += (_, press) =>
        {
            if (editingLayout || !entry.CaptureMouse()) return;
            press.Handled = true;
            cell.Focus();
            var origin = press.GetPosition(CalendarScroll);
            Button? target = null;
            var originalFill = cell.Background;
            var originalBorder = cell.BorderBrush;
            var label = new TextBlock { MaxWidth = 240, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = App.ThemeBrush("TextBrush") };
            var ghost = new Popup
            {
                PlacementTarget = CalendarScroll, Placement = PlacementMode.Relative, AllowsTransparency = true,
                IsHitTestVisible = false, StaysOpen = true,
                Child = new Border { Child = label, Background = App.ThemeBrush("CardBrush"),
                    BorderBrush = App.ThemeBrush("FocusBrush"), BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 5, 9, 5) }
            };
            entry.PreviewMouseMove += Move;
            entry.PreviewMouseLeftButtonUp += Drop;
            entry.LostMouseCapture += Cleanup;
            cell.PreviewKeyDown += KeyChanged;
            cell.PreviewKeyUp += KeyChanged;

            Button? Hit(Point point)
            {
                if (!new Rect(CalendarScroll.RenderSize).Contains(point)) return null;
                return Days.Children.OfType<Button>().FirstOrDefault(b =>
                    new Rect(b.RenderSize).Contains(CalendarScroll.TranslatePoint(point, b)));
            }

            void Move(object sender, MouseEventArgs e)
            {
                var point = e.GetPosition(CalendarScroll);
                var delta = point - origin;
                if (!ghost.IsOpen && Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                entry.Opacity = 0.45;
                ghost.HorizontalOffset = point.X + 12;
                ghost.VerticalOffset = point.Y + 14;
                UpdateLabel();
                ghost.IsOpen = true;
                var next = Hit(point);
                if (next == target) return;
                ClearTarget();
                if (next is null || next == cell) return;
                target = next;
                originalFill = next.Background;
                originalBorder = next.BorderBrush;
                target.BorderBrush = App.ThemeBrush("FocusBrush");
                target.Background = ActiveBrush;
            }

            void UpdateLabel() => label.Text = (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) ? "복사  ·  " : "이동  ·  ") +
                Describe(item, day).Split('\n')[0].TrimEnd();

            void KeyChanged(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    e.Handled = true;
                    entry.ReleaseMouseCapture();
                }
                else if (e.Key is Key.LeftCtrl or Key.RightCtrl) UpdateLabel();
            }

            void Drop(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                var destination = Hit(e.GetPosition(CalendarScroll));
                var dragging = ghost.IsOpen;
                var copy = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
                entry.ReleaseMouseCapture();
                if (!dragging && destination == cell) cell.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (dragging && destination != cell && destination?.Tag is DateTime date)
                    DropSchedule(item, day, date, copy);
            }

            void ClearTarget()
            {
                if (target is null) return;
                target.BorderBrush = originalBorder;
                target.Background = originalFill;
                target = null;
            }

            void Cleanup(object sender, MouseEventArgs e)
            {
                ghost.IsOpen = false;
                entry.Opacity = 1;
                ClearTarget();
                entry.PreviewMouseMove -= Move;
                entry.PreviewMouseLeftButtonUp -= Drop;
                entry.LostMouseCapture -= Cleanup;
                cell.PreviewKeyDown -= KeyChanged;
                cell.PreviewKeyUp -= KeyChanged;
            }
        };
    }

    private void DropSchedule(Schedule item, DateTime day, DateTime date, bool copy)
    {
        var owner = Window.GetWindow(this);
        try
        {
            var next = store.FindSchedule(item.Id)?.ShiftOccurrence(item, (date - day).Days, copy);
            if (next is null)
            {
                CalendarDialogs.Alert("일정 이동 불가", "원본이 변경됐거나 이동 후 반복 횟수 또는 선택한 날짜를 유지할 수 없습니다.", owner);
                return;
            }
            if (next.RepeatMonthly && !CalendarDialogs.Confirm("반복 일정 이동",
                $"반복 일정 전체를 이동할까요? 첫 일정은 {next.Start:yyyy-MM-dd}입니다.", "전체 이동", owner)) return;
            store.SaveSchedule(next);
        }
        catch (Exception ex) when (ex is SqliteException or InvalidOperationException)
        {
            CalendarDialogs.Alert("일정 저장 실패", ex.Message, owner);
            return;
        }
        selected = date;
        calendarSearchMatch = null;
        RenderCalendar();
        dayList?.Select(date, null);
    }
}
