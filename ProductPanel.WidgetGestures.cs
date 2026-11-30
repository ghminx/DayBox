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

    private Grid WidgetHandles(int index, HomeWidget widget, WidgetCell[] slots, bool wide, FrameworkElement card)
    {
        var controls = new Grid { Margin = new Thickness(4) };
        Panel.SetZIndex(controls, 2);
        var frame = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), IsHitTestVisible = false };
        frame.SetResourceReference(Border.BorderBrushProperty, "FocusBrush");
        controls.Children.Add(frame);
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

        var menu = new ContextMenu();
        if (widget.Kind == HomeWidgetKind.PcResources) AddMenu("표시 지표", () => EditResourceMetrics(index));
        if (widget.Kind == HomeWidgetKind.Agents) AddMenu("에이전트 제공자", () => EditAgentProviders(index));
        AddMenu("위젯 제거", () =>
        {
            if (widget.Kind == HomeWidgetKind.Note && !ConfirmStickyNoteRemoval(WidgetName(widget.Kind))) return;
            StageHomeWidgets(EditedWidgets.Where((_, position) => position != index).ToArray());
        });
        controls.ContextMenu = menu;
        var open = CommandButton("⋯", $"{WidgetName(widget.Kind)} 옵션", () => menu.IsOpen = true);
        open.HorizontalAlignment = HorizontalAlignment.Right;
        open.VerticalAlignment = VerticalAlignment.Top;
        open.MinHeight = 24;
        open.Margin = new Thickness(0, 8, 8, 0);
        open.Padding = new Thickness(5, 2, 5, 2);
        menu.PlacementTarget = open;
        controls.Children.Add(open);
        return controls;

        void AddMenu(string label, Action action)
        {
            var item = new MenuItem { Header = label };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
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
                else if (slots[index] != saved) SaveDraftCells();
                RenderHome();
            };
            handle.PreviewKeyDown += (_, e) =>
            {
                var dx = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0;
                var dy = e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0;
                if (dx == 0 && dy == 0) return;
                if (TryMove(slots[index], dx, dy)) SaveDraftCells();
                e.Handled = true;
            };

            bool TryMove(WidgetCell start, int dx, int dy)
            {
                var next = WidgetGrid.Transform(start, wide, widget.Kind, x, y, dx, dy);
                var blocked = slots.Where((_, position) => position != index).Any(next.Overlaps);
                frame.SetResourceReference(Border.BorderBrushProperty, blocked ? "ErrorBrush" : "FocusBrush");
                if (blocked || next == slots[index]) return false;
                slots[index] = next;
                EnsureWidgetRows(Math.Min(WidgetGrid.MaxRows, next.Y + next.Height + 2));
                PositionWidget(card, next);
                PositionWidget(controls, next);
                ApplyWidgetDensity(widget.Kind, WidgetGrid.Density(HomeCards.ActualWidth / WidgetGrid.Columns(wide) * next.Width - 8,
                    WidgetRowHeight * next.Height - 8), render: true);
                return true;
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
