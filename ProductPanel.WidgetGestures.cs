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
        if (widget.Kind == HomeWidgetKind.PcResources) AddTool("표시 지표", DayBoxIcons.Tune, () => EditResourceMetrics(index));
        if (widget.Kind == HomeWidgetKind.Agents) AddTool("에이전트 제공자", DayBoxIcons.Tune, () => EditAgentProviders(index));
        var reset = AddTool("자동 높이로 되돌리기", DayBoxIcons.Refresh, () =>
        {
            slots[index] = slots[index] with { AutoHeight = true };
            SaveDraftCells();
            RenderHome();
        });
        reset.Visibility = slots[index].AutoHeight ? Visibility.Collapsed : Visibility.Visible;
        AddTool("위젯 제거", DayBoxIcons.Close, () =>
        {
            if (widget.Kind == HomeWidgetKind.Note && !ConfirmStickyNoteRemoval(WidgetName(widget.Kind))) return;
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
            handle.DragStarted += (_, _) => { movingWidget = true; saved = slots[index]; origin = Mouse.GetPosition(HomeCards); };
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
                if (e.Canceled) slots[index] = saved;
                else if (slots[index] != saved) { RaiseCards(saved, slots[index]); SaveDraftCells(); }
                RenderHome();
            };
            handle.PreviewKeyDown += (_, e) =>
            {
                var dx = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0;
                var dy = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0;
                if (dx == 0 && dy == 0) return;
                var before = slots[index];
                if (TryMove(before, dx, dy))
                {
                    RaiseCards(before, slots[index]);
                    SaveDraftCells();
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
                var blocked = slots.Where((_, position) => position != index).Any(next.Overlaps);
                frame.SetResourceReference(Border.BorderBrushProperty, blocked ? "ErrorBrush" : "FocusBrush");
                if (blocked || next == slots[index]) return false;
                slots[index] = next;
                EnsureWidgetRows(Math.Min(WidgetGrid.MaxRows, next.Y + next.Height + 2));
                PositionWidget(card, next);
                PositionWidget(controls, next);
                card.Height = controls.Height = measurement?.Height ?? double.NaN;
                card.VerticalAlignment = controls.VerticalAlignment = next.AutoHeight ? VerticalAlignment.Top : VerticalAlignment.Stretch;
                reset.Visibility = next.AutoHeight ? Visibility.Collapsed : Visibility.Visible;
                ApplyWidgetDensity(widget.Kind, WidgetDensity(widget.Kind, slotWidth - 8,
                    WidgetRowHeight * next.Height - 8, next.AutoHeight, widget.AgentProviders), render: true);
                return true;
            }
        }

        void RaiseCards(WidgetCell before, WidgetCell after)
        {
            if (after.Y + after.Height >= before.Y + before.Height && after.Width >= before.Width) return;
            foreach (var position in Enumerable.Range(0, slots.Length).OrderBy(i => slots[i].Y))
            {
                var cell = slots[position];
                if (position == index || cell.Y < before.Y + before.Height ||
                    cell.X >= before.X + before.Width || cell.X + cell.Width <= before.X) continue;
                var y = slots.Where(other => other.Y + other.Height <= cell.Y &&
                    other.X < cell.X + cell.Width && cell.X < other.X + other.Width)
                    .Select(other => other.Y + other.Height).Append(before.Y).Max();
                slots[position] = cell with { Y = y };
            }
        }

        void SaveDraftCells()
        {
            widgetDraft = EditedWidgets.Select((item, position) =>
            {
                var cell = slots[position];
                if (!WidgetGrid.Fits(cell, item.Kind, wide)) return item;
                return wide ? item with { WideCell = cell } : item with { NarrowCell = cell };
            }).ToArray();
            HomeWidgetNotice.Text = "";
        }
    }
}
