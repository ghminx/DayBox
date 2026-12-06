using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace DayBox;

internal partial class ProductPanel
{
    private static void PositionWidget(UIElement element, WidgetCell cell)
    {
        Grid.SetColumn(element, cell.X);
        Grid.SetRow(element, cell.Y);
        Grid.SetColumnSpan(element, cell.Width);
        Grid.SetRowSpan(element, cell.Height);
    }

    private void EnsureWidgetRows(int rows)
    {
        while (HomeCards.RowDefinitions.Count < rows)
            HomeCards.RowDefinitions.Add(new RowDefinition { Height = new GridLength(WidgetRowHeight) });
    }

    private Grid WidgetHandles(int index, HomeWidget widget, WidgetCell[] slots, bool wide, Border card)
    {
        var controls = new Grid { Margin = new Thickness(4) };
        Panel.SetZIndex(controls, 2);
        var frame = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), IsHitTestVisible = false };
        frame.SetResourceReference(Border.BorderBrushProperty, "FocusBrush");
        controls.Children.Add(frame);
        var tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 8, 8) };
        var agent = widget.Kind == HomeWidgetKind.Agents;
        if (agent)
        {
            tools.VerticalAlignment = VerticalAlignment.Top;
            tools.Margin = new Thickness(0, 10, 16, 0);
        }
        if (widget.Kind == HomeWidgetKind.PcResources) AddTool("표시 지표", DayBoxIcons.Tune, () => EditResourceMetrics(index));
        if (agent) AddTool("에이전트 제공자", DayBoxIcons.Tune, () => EditAgentProviders(index));
        if (widget.Kind == HomeWidgetKind.WakeOnLan) AddTool("WOL 위젯 설정", DayBoxIcons.Tune, OpenWakeSettings);
        var reset = AddTool("추천에서 크기 조절 허용", DayBoxIcons.Refresh, () =>
        {
            var before = slots[index];
            SaveEdit(before, before with { AutoHeight = true, ManualWidth = false });
            RenderHome();
        });
        reset.Visibility = slots[index].AutoHeight && !slots[index].ManualWidth ? Visibility.Collapsed : Visibility.Visible;
        AddTool("위젯 제거", DayBoxIcons.Close, () =>
        {
            if (widget.Kind == HomeWidgetKind.Note && !ConfirmStickyNoteRemoval(WidgetName(widget.Kind))) return;
            if (widget.Kind == HomeWidgetKind.Checklist && widget.ChecklistItems is { Length: > 0 } &&
                !CalendarDialogs.Confirm("체크리스트 삭제", "체크리스트와 안에 있는 항목을 삭제할까요?", "삭제")) return;
            StageHomeWidgets(EditedWidgets.Where((_, position) => position != index).ToArray());
        });
        if (WidgetGrid.Fits(slots[index], widget.Kind, wide))
        {
            AddHandle(0, 0, "이동");
            for (var y = -1; y <= 1; y++)
            for (var x = -1; x <= 1; x++)
            {
                if (x == 0 && y == 0) continue;
                var vertical = y < 0 ? "위 " : y > 0 ? "아래 " : "";
                var horizontal = x < 0 ? "왼쪽 " : x > 0 ? "오른쪽 " : "";
                AddHandle(x, y, $"{vertical}{horizontal}크기 조절");
            }
        }
        controls.Children.Add(tools);
        return controls;

        Button AddTool(string label, string glyph, Action action)
        {
            var button = CommandButton("", label, action);
            button.Content = DayBoxIcons.Draw(glyph, 14);
            button.MinHeight = 24;
            button.Padding = new Thickness(5, 2, 5, 2);
            if (agent) button.Margin = new Thickness(2, 0, 2, 0);
            tools.Children.Add(button);
            return button;
        }

        void AddHandle(int x, int y, string label)
        {
            var corner = x != 0 && y != 0;
            var move = x == 0 && y == 0;
            var handle = new Thumb
            {
                Cursor = move ? Cursors.SizeAll : x == 0 ? Cursors.SizeNS : y == 0 ? Cursors.SizeWE :
                    x == y ? Cursors.SizeNWSE : Cursors.SizeNESW,
                HorizontalAlignment = x < 0 ? HorizontalAlignment.Left : x > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
                VerticalAlignment = y < 0 ? VerticalAlignment.Top : y > 0 ? VerticalAlignment.Bottom : VerticalAlignment.Stretch,
                Margin = move ? new Thickness(5) : corner ? new Thickness(0) :
                    new Thickness(x == 0 ? 14 : 0, y == 0 ? 14 : 0, x == 0 ? 14 : 0, y == 0 ? 14 : 0),
                Template = (ControlTemplate)FindResource(corner ? "ResizeCorner" : "ResizeEdge"),
                Focusable = true
            };
            if (x != 0) handle.Width = corner ? 14 : 8;
            if (y != 0) handle.Height = corner ? 14 : 8;
            AutomationProperties.SetName(handle, $"{WidgetName(widget.Kind)} {label}");
            controls.Children.Add(handle);

            var origin = new Point();
            var saved = slots[index];
            var preview = slots;
            var blocked = false;
            Border? guide = null;
            var guideLabel = new TextBlock { Margin = new Thickness(7), VerticalAlignment = VerticalAlignment.Top };
            handle.DragStarted += (_, _) =>
            {
                movingWidget = true;
                blocked = false;
                saved = slots[index];
                preview = slots;
                origin = Mouse.GetPosition(HomeCards);
                handle.Focus();
                guide = new Border { Child = guideLabel, IsHitTestVisible = false, Margin = new Thickness(4),
                    CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(2, 2, 1, 1) };
                Panel.SetZIndex(guide, 5);
                PositionWidget(guide, saved);
                HomeCards.Children.Add(guide);
            };
            handle.DragDelta += (_, _) =>
            {
                var cursor = Mouse.GetPosition(HomeCards);
                var step = Math.Max(1, HomeCards.ActualWidth / WidgetGrid.Columns(wide));
                var dx = (int)Math.Round((cursor.X - origin.X) / step);
                var dy = (int)Math.Round((cursor.Y - origin.Y) / WidgetRowHeight);
                TryMove(saved, dx, dy);
            };
            handle.DragCompleted += (_, e) =>
            {
                movingWidget = false;
                if (guide is not null) HomeCards.Children.Remove(guide);
                guide = null;
                if (!e.Canceled && !blocked && preview[index] != saved)
                    SaveEdit(saved, preview[index], resize: !move);
                RenderHome();
            };
            handle.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape && handle.IsDragging)
                {
                    e.Handled = true;
                    handle.CancelDrag();
                    return;
                }
                var dx = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0;
                var dy = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0;
                if (dx == 0 && dy == 0) return;
                var before = slots[index];
                if (TryMove(before, dx, dy))
                {
                    SaveEdit(before, preview[index], resize: !move);
                    RenderHome();
                    var overlay = HomeCards.Children.OfType<Grid>().ElementAtOrDefault(index);
                    overlay?.Children.OfType<Thumb>().FirstOrDefault(thumb =>
                        AutomationProperties.GetName(thumb) == AutomationProperties.GetName(handle))?.Focus();
                }
                e.Handled = true;
            };

            bool TryMove(WidgetCell start, int dx, int dy)
            {
                var next = WidgetGrid.Transform(start, wide, widget.Kind, x, y, dx, dy, WidgetAreaWidth);
                var slotWidth = WidgetAreaWidth / WidgetGrid.Columns(wide) * next.Width;
                var measurement = next.AutoHeight ? MeasureWidget(widget, card, slotWidth) : (WidgetGrid.Measurement?)null;
                if (measurement is { } fit) next = next with { Height = fit.Rows };
                var tooShort = widget.Kind == HomeWidgetKind.Audio && !next.AutoHeight && next.Width != start.Width &&
                    next.Height < WidgetGrid.ManualRows(widget.Kind, slotWidth - 8);
                var positions = tooShort || !WidgetGrid.Fits(next, widget.Kind, wide) ? null :
                    WidgetGrid.PreviewEdit(slots, index, next, pushDown: y > 0 && next.Height > start.Height);
                blocked = positions is null;
                frame.SetResourceReference(Border.BorderBrushProperty, blocked ? "ErrorBrush" : "FocusBrush");
                if (guide is not null)
                {
                    EnsureWidgetRows(Math.Min(WidgetGrid.MaxRows, next.Y + next.Height));
                    PositionWidget(guide, next);
                    guide.SetResourceReference(Border.BorderBrushProperty, blocked ? "ErrorBrush" : "FocusBrush");
                    guideLabel.SetResourceReference(TextBlock.ForegroundProperty, blocked ? "ErrorBrush" : "TextBrush");
                    guideLabel.Text = tooShort ? "최소 높이 필요" : blocked ? "놓을 수 없는 위치" :
                        !move && (dx != 0 && next.Width == WidgetGrid.MinimumSpan(widget.Kind, WidgetGrid.Columns(wide), WidgetAreaWidth) ||
                        dy != 0 && next.Height == WidgetGrid.ManualRows(widget.Kind, slotWidth - 8)) ? "최소 크기" : "";
                }
                if (positions is null || next == preview[index]) return false;
                EnsureWidgetRows(Math.Min(WidgetGrid.MaxRows, positions.Max(cell => cell.Y + cell.Height) + 2));
                var overlays = HomeCards.Children.OfType<Grid>().ToArray();
                for (var position = 0; position < positions.Length; position++)
                {
                    if (positions[position] == preview[position]) continue;
                    PositionWidget(renderedWidgetCards[position], positions[position]);
                    PositionWidget(overlays[position], positions[position]);
                }
                preview = positions;
                card.Height = controls.Height = measurement?.Height ?? double.NaN;
                card.VerticalAlignment = controls.VerticalAlignment = next.AutoHeight ? VerticalAlignment.Top : VerticalAlignment.Stretch;
                reset.Visibility = next.AutoHeight && !next.ManualWidth ? Visibility.Collapsed : Visibility.Visible;
                var height = WidgetRowHeight * next.Height - 8;
                ApplyWidgetDensity(widget.Kind, WidgetDensity(widget.Kind, slotWidth - 8,
                    height, next.AutoHeight), render: true);
                if (widget.Kind == HomeWidgetKind.Agents) FitAgents(slotWidth - 8, measurement?.Height ?? height, next.AutoHeight);
                return true;
            }
        }

        void SaveEdit(WidgetCell before, WidgetCell after, bool resize = false)
        {
            widgetDraft = WidgetGrid.ApplyEdit(EditedWidgets, slots, index, before, after, wide, resize);
            HomeWidgetNotice.Text = "";
        }
    }
}
