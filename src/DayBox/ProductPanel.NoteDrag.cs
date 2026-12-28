using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private static void AttachNoteDrag(StackPanel strip, ScrollViewer viewport, Canvas overlay, Action<int, int> commit)
    {
        var buttons = strip.Children.Cast<Button>().ToArray();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        Button? pressed = null;
        Border? ghost = null;
        Point origin = default, grip = default;
        int from = -1, to = -1;
        double initialOffset = 0;
        Rect[] slots = [];

        foreach (var button in buttons)
        {
            button.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount != 1) return;
                pressed = button;
                origin = e.GetPosition(viewport);
                grip = e.GetPosition(button);
            };
        }
        strip.PreviewMouseMove += (_, e) =>
        {
            if (pressed is null || e.LeftButton != MouseButtonState.Pressed) return;
            var point = e.GetPosition(viewport);
            if (ghost is null)
            {
                if (!pressed.IsMouseCaptured || !PassedDragThreshold(point - origin)) return;
                initialOffset = viewport.HorizontalOffset;
                from = to = Array.IndexOf(buttons, pressed);
                slots = buttons.Select(b => new Rect(b.TranslatePoint(new Point(), strip), b.RenderSize)).ToArray();
                ghost = new Border
                {
                    Width = pressed.ActualWidth, Height = pressed.ActualHeight, CornerRadius = new CornerRadius(7),
                    BorderThickness = new Thickness(1), Padding = new Thickness(5, 0, 5, 0),
                    Child = new TextBlock { Text = ((TextBlock)pressed.Content).Text, TextTrimming = TextTrimming.CharacterEllipsis,
                        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }
                };
                ghost.SetResourceReference(Border.BackgroundProperty, "SelectionBrush");
                ghost.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                overlay.Children.Add(ghost);
                pressed.Opacity = .35;
                ToolTipService.SetIsEnabled(pressed, false);
                foreach (var tab in buttons) tab.RenderTransform = new TranslateTransform();
                timer.Start();
            }
            Preview(point);
            e.Handled = true;
        };
        strip.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (ghost is null) { pressed = null; return; }
            var point = e.GetPosition(viewport);
            Preview(point);
            e.Handled = true;
            Finish(Inside(point));
        };
        strip.PreviewKeyDown += (_, e) =>
        {
            if (ghost is null || e.Key != Key.Escape) return;
            e.Handled = true;
            Finish(false);
        };
        strip.LostMouseCapture += (_, _) => Finish(false);
        strip.Unloaded += (_, _) => Finish(false);
        viewport.SizeChanged += (_, _) => Finish(false);
        timer.Tick += (_, _) =>
        {
            if (ghost is null) return;
            var point = Mouse.GetPosition(viewport);
            if (!Inside(point)) return;
            int delta = point.X < 16 ? -5 : point.X > viewport.ActualWidth - 16 ? 5 : 0;
            if (delta == 0) return;
            viewport.ScrollToHorizontalOffset(viewport.HorizontalOffset + delta);
            Preview(point);
        };

        bool Inside(Point p) => p.X >= 0 && p.X <= viewport.ActualWidth &&
            p.Y >= -12 && p.Y <= viewport.ActualHeight + 12;

        void Preview(Point point)
        {
            var position = viewport.TranslatePoint(point, overlay);
            Canvas.SetLeft(ghost!, position.X - grip.X);
            Canvas.SetTop(ghost!, position.Y - grip.Y);
            // 애니메이션 중인 탭 대신 드래그 시작 시점의 중심점을 기준으로 삽입 위치 결정
            var x = viewport.TranslatePoint(point, strip).X;
            int target = from;
            while (target > 0 && x < slots[target - 1].Left + slots[target - 1].Width / 2) target--;
            while (target + 1 < slots.Length && x > slots[target + 1].Left + slots[target + 1].Width / 2) target++;
            if (target == to) return;
            to = target;
            var width = slots[from].Width + buttons[from].Margin.Left + buttons[from].Margin.Right;
            for (int i = 0; i < buttons.Length; i++)
            {
                double offset = i == from ? (to < from ? slots[to].Left - slots[from].Left : slots[to].Right - slots[from].Right) :
                    i >= to && i < from ? width :
                    i > from && i <= to ? -width : 0;
                AnimateDragValue((TranslateTransform)buttons[i].RenderTransform, TranslateTransform.XProperty, offset);
            }
        }

        void Finish(bool drop)
        {
            var source = pressed;
            pressed = null;
            if (ghost is null || source is null) return;
            timer.Stop();
            overlay.Children.Clear();
            ghost = null;
            source.Opacity = 1;
            ToolTipService.SetIsEnabled(source, true);
            foreach (var button in buttons) button.ClearValue(RenderTransformProperty);
            source.ReleaseMouseCapture();
            viewport.ScrollToHorizontalOffset(initialOffset);
            if (drop && to != from) commit(from, to);
        }
    }
}
