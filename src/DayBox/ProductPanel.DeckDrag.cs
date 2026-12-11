using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private DeckTileDrag? deckDrag;
    private readonly DispatcherTimer deckDragTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    private sealed class DeckTileDrag(int from, Button[] tiles, Rect[] slots, Point grip, Rectangle slot, Button ghost)
    {
        internal readonly int From = from;
        internal readonly Button[] Tiles = tiles;
        internal readonly Rect[] Slots = slots;
        internal readonly Vector Offset = (Vector)grip;
        internal readonly Rectangle Slot = slot;
        internal readonly Button Ghost = ghost;
        internal readonly TranslateTransform Position = new();
        internal readonly ScaleTransform Lift = new(1.045, 1.045);
        internal TouchDevice? Touch;
        internal int To = from;
        internal Point Pointer;
        internal bool Settling;
    }

    private void InitializeDeckDrag()
    {
        DeckTiles.PreviewMouseMove += (_, e) =>
        {
            if (deckDrag is not { Settling: false, Touch: null } drag) return;
            UpdateDeckDrag(drag, e.GetPosition(DeckDragOverlay));
            e.Handled = true;
        };
        DeckTiles.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (deckDrag is not { Settling: false, Touch: null } drag) return;
            drag.Pointer = e.GetPosition(DeckDragOverlay);
            FinishDeckDrag(drop: true);
            e.Handled = true;
        };
        DeckTiles.LostMouseCapture += (_, e) =>
        {
            if (e.OriginalSource == DeckTiles) FinishDeckDrag(drop: false);
        };
        DeckTiles.PreviewTouchMove += (_, e) =>
        {
            if (deckDrag is not { Settling: false } drag || drag.Touch != e.TouchDevice) return;
            UpdateDeckDrag(drag, e.GetTouchPoint(DeckDragOverlay).Position);
            e.Handled = true;
        };
        DeckTiles.PreviewTouchUp += (_, e) =>
        {
            if (deckDrag is not { Settling: false } drag || drag.Touch != e.TouchDevice) return;
            drag.Pointer = e.GetTouchPoint(DeckDragOverlay).Position;
            FinishDeckDrag(drop: true);
            e.Handled = true;
        };
        DeckTiles.LostTouchCapture += (_, e) =>
        {
            if (e.OriginalSource == DeckTiles && deckDrag?.Touch == e.TouchDevice) FinishDeckDrag(drop: false);
        };
        DeckTiles.SizeChanged += (_, _) => ResetDeckDragLayout();
        Unloaded += (_, _) => ClearDeckDrag();
        deckDragTimer.Tick += (_, _) => ScrollDeckDrag();
    }

    private static bool PassedDragThreshold(Vector delta) => Math.Abs(delta.X) >= SystemParameters.MinimumHorizontalDragDistance ||
        Math.Abs(delta.Y) >= SystemParameters.MinimumVerticalDragDistance;

    private void BeginDeckDrag(Button grabbed, int index, Point grip, Point current, TouchDevice? touch = null)
    {
        if (deckDraft is not { } draft || !(touch?.Capture(DeckTiles) ?? Mouse.Capture(DeckTiles))) return;
        var tiles = DeckTiles.Children.OfType<Button>().Take(draft.Count).ToArray();
        var slots = tiles.Select(tile => new Rect(tile.TranslatePoint(new Point(), DeckTiles), tile.RenderSize)).ToArray();
        var size = grabbed.RenderSize;
        var ghost = TileButton(draft[index], centered: true, out _);
        ghost.Width = size.Width;
        ghost.Height = size.Height;
        ghost.Margin = new Thickness();
        ghost.Focusable = false;
        ghost.IsTabStop = false;
        ghost.ToolTip = null;
        ghost.Effect = new DropShadowEffect { Opacity = .34, BlurRadius = 20, ShadowDepth = 5 };
        ghost.SetResourceReference(BorderBrushProperty, "FocusBrush");
        var slot = new Rectangle { Width = size.Width, Height = size.Height, RadiusX = 9, RadiusY = 9,
            StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 3 } };
        slot.SetResourceReference(Shape.StrokeProperty, "FocusBrush");
        slot.SetResourceReference(Shape.FillProperty, "SelectionBrush");

        var drag = new DeckTileDrag(index, tiles, slots, grip, slot, ghost) { Touch = touch };
        deckDrag = drag;
        drag.Lift.CenterX = drag.Offset.X;
        drag.Lift.CenterY = drag.Offset.Y;
        var pose = new TransformGroup();
        pose.Children.Add(drag.Lift);
        pose.Children.Add(drag.Position);
        ghost.RenderTransform = pose;
        DeckDragOverlay.Children.Add(ghost);
        DeckSlotOverlay.Children.Add(slot);
        SetDeckSlot(drag, index);
        grabbed.Opacity = 0;
        UpdateDeckDrag(drag, current);
        deckDragTimer.Start();
    }

    private void UpdateDeckDrag(DeckTileDrag drag, Point point)
    {
        drag.Pointer = point;
        var origin = point - drag.Offset;
        drag.Position.X = origin.X;
        drag.Position.Y = origin.Y;
        var target = DeckSlotAt(drag);
        if (target >= 0 && target != drag.To) SetDeckSlot(drag, target);
    }

    private int DeckSlotAt(DeckTileDrag drag)
    {
        var viewport = DeckDragOverlay.TranslatePoint(drag.Pointer, DeckScroll);
        var point = DeckDragOverlay.TranslatePoint(drag.Pointer, DeckTiles);
        if (viewport.X < 0 || viewport.X >= DeckScroll.ViewportWidth || viewport.Y < 0 || viewport.Y >= DeckScroll.ViewportHeight ||
            point.X < 0 || point.X >= DeckTiles.ActualWidth || point.Y < drag.Slots[0].Top || point.Y >= drag.Slots[^1].Bottom) return -1;

        var nearest = drag.To;
        var best = Distance(drag.Slots[nearest]);
        var currentDistance = best;
        for (var i = 0; i < drag.Slots.Length; i++)
        {
            var distance = Distance(drag.Slots[i]);
            if (distance >= best) continue;
            nearest = i;
            best = distance;
        }
        var gap = (Center(drag.Slots[nearest]) - Center(drag.Slots[drag.To])).Length;
        return currentDistance - best > Math.Min(18, gap * .12) ? nearest : drag.To;

        double Distance(Rect rect) => (Center(rect) - point).Length;
        static Point Center(Rect rect) => new(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    private void SetDeckSlot(DeckTileDrag drag, int to)
    {
        drag.To = to;
        Canvas.SetLeft(drag.Slot, drag.Slots[to].X);
        Canvas.SetTop(drag.Slot, drag.Slots[to].Y);
        for (var i = 0; i < drag.Tiles.Length; i++)
        {
            if (i == drag.From) continue;
            var index = i;
            if (drag.From < i && i <= to) index--;
            if (to <= i && i < drag.From) index++;
            var offset = drag.Slots[index].Location - drag.Slots[i].Location;
            if (drag.Tiles[i].RenderTransform is not TranslateTransform shift)
            {
                shift = new TranslateTransform();
                drag.Tiles[i].RenderTransform = shift;
            }
            AnimateDragValue(shift, TranslateTransform.XProperty, offset.X);
            AnimateDragValue(shift, TranslateTransform.YProperty, offset.Y);
        }
    }

    private void ScrollDeckDrag()
    {
        if (deckDrag is not { Settling: false } drag) return;
        var viewport = DeckDragOverlay.TranslatePoint(drag.Pointer, DeckScroll);
        var board = DeckDragOverlay.TranslatePoint(drag.Pointer, DeckTiles);
        if (board.X < 0 || board.X >= DeckTiles.ActualWidth ||
            viewport.Y < 0 || viewport.Y >= DeckScroll.ViewportHeight) return;
        var edge = Math.Min(48, DeckScroll.ViewportHeight / 3);
        var rate = Math.Clamp((viewport.Y - (DeckScroll.ViewportHeight - edge)) / edge, 0, 1) -
            Math.Clamp((edge - viewport.Y) / edge, 0, 1);
        var next = Math.Clamp(DeckScroll.VerticalOffset + 9 * rate, 0, DeckScroll.ScrollableHeight);
        if (next == DeckScroll.VerticalOffset) return;
        DeckScroll.ScrollToVerticalOffset(next);
        DeckScroll.UpdateLayout();
        if (deckDrag == drag) UpdateDeckDrag(drag, drag.Pointer);
    }

    private void FinishDeckDrag(bool drop)
    {
        if (deckDrag is not { Settling: false } drag) return;
        drag.Settling = true;
        deckDragTimer.Stop();
        ReleaseDeckCapture(drag);
        var slot = drop ? DeckSlotAt(drag) : -1;
        var target = slot < 0 ? drag.From : slot;
        SetDeckSlot(drag, target);
        var moved = slot >= 0 && ReorderDeckDraft(drag.From, target);
        var final = DeckTiles.TranslatePoint(drag.Slots[target].Location, DeckDragOverlay);
        AnimateDragValue(drag.Position, TranslateTransform.XProperty, final.X);
        AnimateDragValue(drag.Position, TranslateTransform.YProperty, final.Y);
        AnimateDragValue(drag.Lift, ScaleTransform.ScaleYProperty, 1);
        AnimateDragValue(drag.Lift, ScaleTransform.ScaleXProperty, 1, () =>
        {
            if (deckDrag != drag) return;
            ClearDeckDrag();
            if (moved) RenderDeck();
            if (manageDeck) ((Button)DeckTiles.Children[target]).Focus();
        });
    }

    private static void AnimateDragValue(Animatable transform, DependencyProperty property, double target, Action? completed = null)
    {
        var current = (double)transform.GetValue(property);
        transform.BeginAnimation(property, null);
        transform.SetValue(property, target);
        if (current == target || !SystemParameters.ClientAreaAnimation)
        {
            completed?.Invoke();
            return;
        }
        var animation = new DoubleAnimation(current, target, TimeSpan.FromMilliseconds(175))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop
        };
        if (completed is not null) animation.Completed += (_, _) => completed();
        transform.BeginAnimation(property, animation);
    }

    private void ResetDeckDragLayout()
    {
        if (deckDrag is { Settling: true }) RenderDeck();
        else ClearDeckDrag();
    }

    private void ClearDeckDrag()
    {
        if (deckDrag is not { } drag) return;
        deckDrag = null;
        deckDragTimer.Stop();
        drag.Tiles[drag.From].ClearValue(OpacityProperty);
        foreach (var tile in drag.Tiles) tile.ClearValue(RenderTransformProperty);
        DeckSlotOverlay.Children.Remove(drag.Slot);
        DeckDragOverlay.Children.Remove(drag.Ghost);
        ReleaseDeckCapture(drag);
    }

    private void ReleaseDeckCapture(DeckTileDrag drag)
    {
        if (drag.Touch?.Captured == DeckTiles) drag.Touch.Capture(null);
        if (Mouse.Captured == DeckTiles) DeckTiles.ReleaseMouseCapture();
    }
}
