using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DayBox;

internal sealed partial class HomeAssistantWidget
{
    private enum EditKind { Card, Part, Left, Right, Height }
    private readonly record struct EditHandle(EditKind Kind, int Card, int Part = -1);
    private readonly record struct PartViewPosition(int Card, int Part, FrameworkElement Element);
    private readonly record struct EditDrop(int Card, int Part, bool Separate = false);
    private sealed record EditorPress(EditHandle Handle, Point Origin, FrameworkElement View);

    private sealed class CardEditor(HomeAssistantTile[] tiles, HomeAssistantCard[] cards)
    {
        internal HomeAssistantTile[] Tiles = tiles;
        internal HomeAssistantCard[] Cards = cards;
    }

    private sealed class EditorGesture(EditHandle handle, Point origin, HomeAssistantCard[] cards, Rect originalBounds)
    {
        internal EditHandle Handle = handle;
        internal readonly Point Origin = origin;
        internal readonly HomeAssistantCard[] OriginalCards = cards;
        internal readonly Rect OriginalBounds = originalBounds;
        internal Border? Ghost;
        internal Border? Marker;
        internal EditDrop? Drop;
        internal Point Pointer = origin;
    }

    private readonly List<Border> cardViews = [];
    private readonly List<PartViewPosition> partViews = [];
    private readonly WrapPanel editorActions = new() { HorizontalAlignment = HorizontalAlignment.Right, Visibility = Visibility.Collapsed };
    private readonly TextBlock editError = Label("", true);
    private readonly DispatcherTimer editScrollTimer = new() { Interval = TimeSpan.FromMilliseconds(35) };
    private FrameworkElement? splitZone;
    private CardEditor? editor;
    private EditorPress? editorPress;
    private EditorGesture? editorGesture;

    private void InitializeCardEditor()
    {
        var addItem = CalendarDialogs.DialogButton("항목 추가", ShowDevices);
        DayBoxIcons.SetButtonLabel(addItem, "항목 추가", DayBoxIcons.Plus);
        var cancel = CalendarDialogs.DialogButton("취소", () => EndCardEditing(false));
        var apply = CalendarDialogs.DialogButton("적용", () => EndCardEditing(true));
        apply.SetResourceReference(StyleProperty, "PrimaryButton");
        foreach (var button in new[] { addItem, cancel, apply })
        {
            button.MinWidth = 0;
            button.Margin = new Thickness(4, 0, 0, 5);
            editorActions.Children.Add(button);
        }
        var help = Label("카드 제목이나 항목 손잡이를 끌어 옮기세요. 카드 가장자리에서 크기를 조절할 수 있습니다.", true);
        help.FontSize = 11;
        help.Margin = new Thickness(1, 0, 0, 6);
        editToolbar.Children.Add(editorActions);
        editToolbar.Children.Add(help);
        editToolbar.Children.Add(editError);
        editError.Margin = new Thickness(0, 0, 0, 6);
        editError.Visibility = Visibility.Collapsed;
        dashboardLayer.PreviewMouseMove += UpdateEditorPointer;
        dashboardLayer.PreviewMouseLeftButtonUp += (_, e) =>
        {
            editorPress = null;
            if (editorGesture is not { } drag) return;
            drag.Pointer = e.GetPosition(dashboardLayer);
            if (drag.Handle.Kind == EditKind.Part) drag.Drop = FindPartDrop(drag.Pointer);
            FinishEditorGesture(apply: IsResize(drag.Handle.Kind) || InEditorViewport(drag.Pointer));
            e.Handled = true;
        };
        dashboardLayer.LostMouseCapture += (_, e) =>
        {
            if (e.OriginalSource == dashboardLayer) FinishEditorGesture(false);
        };
        PreviewKeyDown += (_, e) =>
        {
            if (editor is null || e.Key != Key.Escape) return;
            if (editorGesture is not null) FinishEditorGesture(false);
            else EndCardEditing(false);
            e.Handled = true;
        };
        editScrollTimer.Tick += (_, _) =>
        {
            if (editorGesture is not { } drag || IsResize(drag.Handle.Kind)) return;
            if (drag.Pointer.X < 0 || drag.Pointer.X >= dashboardLayer.ActualWidth) return;
            var step = drag.Pointer.Y < 24 ? -12 : drag.Pointer.Y > dashboardLayer.ActualHeight - 24 ? 12 : 0;
            if (step == 0) return;
            dashboardScroll.ScrollToVerticalOffset(dashboardScroll.VerticalOffset + step);
            dashboardLayer.UpdateLayout();
            UpdateEditorDrag(drag);
        };
        Unloaded += (_, _) => FinishEditorGesture(false);
    }

    private void PlaceEditorActions()
    {
        if (wide && editToolbar.Children.Contains(editorActions))
        {
            editToolbar.Children.Remove(editorActions);
            DockPanel.SetDock(editorActions, Dock.Right);
            widgetHeader.Children.Insert(1, editorActions);
        }
        else if (!wide && widgetHeader.Children.Contains(editorActions))
        {
            widgetHeader.Children.Remove(editorActions);
            editToolbar.Children.Insert(0, editorActions);
        }
    }

    private void StartCardEditing()
    {
        if (editor is not null || saveSelection is null || selection.Length == 0 || acting) return;
        request?.Cancel();
        editor = new(selection, ResolveCards(selection, savedCards));
        editError.Text = "";
        editError.Visibility = Visibility.Collapsed;
        primaryTools.Visibility = Visibility.Collapsed;
        editorActions.Visibility = Visibility.Visible;
        editToolbar.Visibility = Visibility.Visible;
        DrawCards(editor.Cards);
        if (editorActions.Children[0] is Button first) first.Focus();
    }

    private void EndCardEditing(bool apply)
    {
        if (editor is not { } draft) return;
        if (editorGesture is not null) FinishEditorGesture(false);
        if (apply && saveSelection is { } save && !CalendarDialogs.TrySave(editError, () => save(draft.Tiles, draft.Cards)))
        {
            editError.Visibility = Visibility.Visible;
            return;
        }
        editor = null;
        editorPress = null;
        primaryTools.Visibility = Visibility.Visible;
        editorActions.Visibility = Visibility.Collapsed;
        editToolbar.Visibility = Visibility.Collapsed;
        renderedState = null;
        Render();
        if (apply || layout.IsVisible) layout.Focus();
        if (active) _ = RefreshAsync();
    }

    private static bool IsResize(EditKind kind) => kind is EditKind.Height or EditKind.Left or EditKind.Right;

    private Button EditorGrip(string name, EditHandle target, FrameworkElement view, FrameworkElement? title = null)
    {
        const string dots = "M9 4h.1M15 4h.1M9 12h.1M15 12h.1M9 20h.1M15 20h.1";
        var grip = DayBoxIcons.Draw(dots, 13, "MutedBrush");
        var button = new Button { Cursor = Cursors.Hand, MinWidth = 0, Padding = new Thickness(2),
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent };
        if (title is not null)
        {
            var heading = new DockPanel();
            grip.Margin = new Thickness(0, 0, 5, 0);
            heading.Children.Add(grip);
            heading.Children.Add(title);
            button.Content = heading;
        }
        else button.Content = grip;
        BindEditorHandle(button, name, target, view);
        button.Click += (_, _) => OpenMoveMenu(button, target);
        return button;
    }

    private Button ResizeGrip(string name, EditHandle target, FrameworkElement view)
    {
        var height = target.Kind == EditKind.Height;
        var pill = new Border
        {
            Width = height ? 26 : 5, Height = height ? 5 : 24, CornerRadius = new CornerRadius(3),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        pill.SetResourceReference(BackgroundProperty, "FocusBrush");
        var button = new Button { Content = pill, Cursor = height ? Cursors.SizeNS : Cursors.SizeWE, MinWidth = 0, MinHeight = 0,
            Padding = new Thickness(0), Width = height ? 36 : 16, Height = height ? 16 : 34,
            Background = Brushes.Transparent, BorderBrush = Brushes.Transparent };
        BindEditorHandle(button, name, target, view);
        button.Click += (_, _) =>
        {
            if (editor is not { } draft) return;
            var card = draft.Cards[target.Card];
            if (height)
                card = card with { Height = card.Height is null ? Math.Min(HomeAssistantCard.MaximumHeight, (int)view.ActualHeight + 100) : null };
            else
            {
                var width = CardWidth(card);
                card = WithWidth(card, width == 4 ? 2 : width == 2 && CanBeCompact(card) ? 1 : 4);
            }
            draft.Cards[target.Card] = card;
            DrawCards(draft.Cards);
        };
        return button;
    }

    private static HomeAssistantCard WithWidth(HomeAssistantCard card, int width) =>
        card with { Wide = width == 4, Compact = width == 1, StartRow = width != 1 && card.StartRow };

    private void BindEditorHandle(Button button, string name, EditHandle handle, FrameworkElement view)
    {
        button.ToolTip = name;
        button.Tag = handle;
        AutomationProperties.SetName(button, name);
        button.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (editorGesture is null) editorPress = new(handle, e.GetPosition(dashboardLayer), view);
        };
    }

    private void UpdateEditorPointer(object sender, MouseEventArgs e)
    {
        if (editor is not { } draft || e.LeftButton != MouseButtonState.Pressed) return;
        var point = e.GetPosition(dashboardLayer);
        if (editorGesture is null && editorPress is { } press)
        {
            var shift = point - press.Origin;
            if (Math.Abs(shift.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(shift.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            if (!Mouse.Capture(dashboardLayer)) return;
            var bounds = Bounds(press.View);
            editorGesture = new(press.Handle, press.Origin, (HomeAssistantCard[])draft.Cards.Clone(), bounds);
            if (IsResize(press.Handle.Kind))
                dashboardLayer.Cursor = press.Handle.Kind == EditKind.Height ? Cursors.SizeNS : Cursors.SizeWE;
            else
            {
                editorGesture.Ghost = DragCopy(press.View, bounds);
                if (press.Handle.Kind == EditKind.Part)
                {
                    editorGesture.Marker = new Border { CornerRadius = new CornerRadius(3) };
                    editorGesture.Marker.SetResourceReference(BackgroundProperty, "FocusBrush");
                    editOverlay.Children.Insert(0, editorGesture.Marker);
                }
                DrawCards(draft.Cards);
                dashboard.UpdateLayout();
                editScrollTimer.Start();
            }
        }
        if (editorGesture is not { } drag) return;
        drag.Pointer = point;
        UpdateEditorDrag(drag);
        e.Handled = true;
    }

    private Border DragCopy(FrameworkElement source, Rect bounds)
    {
        var dpi = VisualTreeHelper.GetDpi(source);
        var pixels = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(bounds.Width * dpi.DpiScaleX)),
            Math.Max(1, (int)Math.Ceiling(bounds.Height * dpi.DpiScaleY)), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        pixels.Render(source);
        pixels.Freeze();
        var copy = new Border
        {
            Width = bounds.Width, Height = bounds.Height, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
            Child = new Image { Source = pixels, Stretch = Stretch.Fill },
            RenderTransform = new ScaleTransform(1.03, 1.03),
            Effect = new DropShadowEffect { Opacity = .34, ShadowDepth = 4, BlurRadius = 14 }
        };
        copy.SetResourceReference(BorderBrushProperty, "FocusBrush");
        copy.SetResourceReference(BackgroundProperty, "RaisedBrush");
        editOverlay.Children.Add(copy);
        return copy;
    }

    private void UpdateEditorDrag(EditorGesture drag)
    {
        if (editor is not { } draft) return;
        var handle = drag.Handle;
        if (IsResize(handle.Kind))
        {
            var shift = drag.Pointer - drag.Origin;
            var card = draft.Cards[handle.Card];
            if (handle.Kind == EditKind.Height)
            {
                var height = (int)Math.Clamp(Math.Round(drag.OriginalBounds.Height + shift.Y), HomeAssistantCard.MinimumHeight, HomeAssistantCard.MaximumHeight);
                if (card.Height == height) return;
                draft.Cards[handle.Card] = card with { Height = height };
            }
            else
            {
                var original = drag.OriginalCards[handle.Card];
                var start = CardWidth(original);
                var horizontal = handle.Kind == EditKind.Left ? -shift.X : shift.X;
                var next = horizontal >= 32 ? (start == 1 ? 2 : 4) : horizontal <= -32
                    ? (start == 4 ? 2 : CanBeCompact(original) ? 1 : 2) : start;
                if (CardWidth(card) == next) return;
                draft.Cards[handle.Card] = WithWidth(original, next);
            }
            DrawCards(draft.Cards);
            return;
        }
        if (drag.Ghost is { } ghost)
        {
            var origin = drag.OriginalBounds.TopLeft + (drag.Pointer - drag.Origin);
            Canvas.SetLeft(ghost, origin.X);
            Canvas.SetTop(ghost, origin.Y);
        }
        if (handle.Kind == EditKind.Card)
        {
            var target = FindCardDrop(drag);
            if (target >= 0 && target != handle.Card) MoveCard(handle.Card, target, drag);
        }
        else
        {
            drag.Drop = FindPartDrop(drag.Pointer);
            DrawPartMarker(drag);
        }
    }

    private int FindCardDrop(EditorGesture drag)
    {
        if (!InEditorViewport(drag.Pointer)) return -1;
        var from = drag.Handle.Card;
        var source = Bounds(cardViews[from]);
        for (var i = 0; i < cardViews.Count; i++)
        {
            if (i == from) continue;
            var target = Bounds(cardViews[i]);
            if (!target.Contains(drag.Pointer)) continue;
            var sameRow = Math.Abs(source.Top - target.Top) < 8;
            var distance = sameRow ? drag.Pointer.X - target.Left - target.Width / 2 : drag.Pointer.Y - target.Top - target.Height / 2;
            if ((i > from ? distance : -distance) >= 7) return i;
        }
        return -1;
    }

    private EditDrop? FindPartDrop(Point point)
    {
        if (!InEditorViewport(point) || editor is not { } draft) return null;
        if (splitZone is not null && Bounds(splitZone).Contains(point)) return new(draft.Cards.Length, 0, true);
        for (var i = 0; i < cardViews.Count; i++)
        {
            var bounds = Bounds(cardViews[i]);
            if (point.Y >= bounds.Top && point.Y <= bounds.Bottom && point.X < bounds.Left && point.X >= bounds.Left - 7)
                return new(i, 0, true);
            if (!bounds.Contains(point)) continue;
            var rows = partViews.Where(value => value.Card == i).ToArray();
            foreach (var item in rows)
            {
                var part = Bounds(item.Element);
                if (!part.Contains(point)) continue;
                var paired = rows.Any(other => other.Part != item.Part && SamePartRow(part, Bounds(other.Element)));
                var after = paired ? point.X >= part.Left + part.Width / 2 : point.Y >= part.Top + part.Height / 2;
                return new(i, item.Part + (after ? 1 : 0));
            }
            foreach (var item in rows)
                if (point.Y <= Bounds(item.Element).Top) return new(i, item.Part);
            return new(i, draft.Cards[i].Parts.Length);
        }
        return null;
    }

    private void DrawPartMarker(EditorGesture drag)
    {
        if (drag.Marker is not { } marker) return;
        marker.Visibility = drag.Drop is null ? Visibility.Collapsed : Visibility.Visible;
        if (drag.Drop is not { } drop) return;
        Rect target;
        var vertical = false;
        if (drop.Separate)
        {
            target = Bounds(drop.Card < cardViews.Count ? cardViews[drop.Card] : splitZone!);
            vertical = drop.Card < cardViews.Count;
            if (vertical) target.X -= 4;
        }
        else
        {
            var next = partViews.FirstOrDefault(value => value.Card == drop.Card && value.Part == drop.Part);
            var previous = partViews.FirstOrDefault(value => value.Card == drop.Card && value.Part == drop.Part - 1);
            if (next.Element is not null)
            {
                target = Bounds(next.Element);
                vertical = previous.Element is not null && SamePartRow(target, Bounds(previous.Element));
            }
            else
            {
                target = Bounds(previous.Element ?? cardViews[drop.Card]);
                target.Y = target.Bottom;
            }
        }
        Canvas.SetLeft(marker, target.Left);
        Canvas.SetTop(marker, target.Top - (vertical ? 0 : 2));
        marker.Width = vertical ? 3 : Math.Max(4, target.Width);
        marker.Height = vertical ? Math.Max(4, target.Height) : 3;
    }

    private static bool SamePartRow(Rect first, Rect second) => Math.Abs(first.Top - second.Top) < 5 &&
        (first.Right <= second.Left + 1 || second.Right <= first.Left + 1);

    private Rect Bounds(FrameworkElement element) => new(element.TranslatePoint(new Point(), dashboardLayer), element.RenderSize);

    private bool InEditorViewport(Point point) => point.X >= 0 && point.Y >= 0 &&
        point.X < dashboardScroll.ViewportWidth && point.Y < dashboardScroll.ViewportHeight;

    private void MoveCard(int from, int to, EditorGesture? drag = null)
    {
        if (editor is not { } draft || from == to || to < 0 || to >= draft.Cards.Length) return;
        var animate = SystemParameters.ClientAreaAnimation;
        var positions = animate ? draft.Cards.Select((card, index) => (card, Bounds(cardViews[index]).TopLeft))
            .ToDictionary(item => item.card, item => item.TopLeft) : null;
        var ordered = draft.Cards.ToList();
        var moving = ordered[from];
        ordered.RemoveAt(from);
        ordered.Insert(to, moving with { StartRow = false });
        draft.Cards = [.. ordered];
        if (drag is not null) drag.Handle = drag.Handle with { Card = to };
        DrawCards(draft.Cards);
        if (positions is null) return;
        dashboard.UpdateLayout();
        for (var i = 0; i < draft.Cards.Length; i++)
        {
            if (i == to || !positions.TryGetValue(draft.Cards[i], out var origin)) continue;
            var frame = cardViews[i];
            var shift = origin - Bounds(frame).TopLeft;
            if (shift.Length < 1) continue;
            var translation = new TranslateTransform();
            frame.RenderTransform = translation;
            var duration = TimeSpan.FromMilliseconds(170);
            translation.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(shift.X, 0, duration) { EasingFunction = new CubicEase() });
            translation.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(shift.Y, 0, duration) { EasingFunction = new CubicEase() });
        }
    }

    private void MovePart(EditHandle from, EditDrop drop)
    {
        if (editor is not { } draft) return;
        var cards = draft.Cards.ToList();
        var source = cards[from.Card];
        var part = source.Parts[from.Part];
        if (drop.Separate && source.Parts.Length == 1 && source.Anchor is null && drop.Card == from.Card) return;
        var remaining = source.Parts.ToList();
        remaining.RemoveAt(from.Part);
        cards[from.Card] = source with { Parts = [.. remaining] };
        if (drop.Separate) cards.Insert(drop.Card, new(null, false, false, null, [part]));
        else
        {
            var target = cards[drop.Card];
            var insert = drop.Part - (drop.Card == from.Card && from.Part < drop.Part ? 1 : 0);
            var parts = target.Parts.ToList();
            parts.Insert(insert, part);
            cards[drop.Card] = target with { Parts = [.. parts] };
        }
        draft.Cards = [.. cards.Where(card => card.Parts.Length != 0)];
    }

    private void FinishEditorGesture(bool apply)
    {
        if (editorGesture is not { } drag) return;
        editorGesture = null;
        editorPress = null;
        editScrollTimer.Stop();
        dashboardLayer.Cursor = null;
        editOverlay.Children.Clear();
        if (Mouse.Captured == dashboardLayer) dashboardLayer.ReleaseMouseCapture();
        if (editor is not { } draft) return;
        if (!apply) draft.Cards = drag.OriginalCards;
        else if (drag.Handle.Kind == EditKind.Part && drag.Drop is { } drop) MovePart(drag.Handle, drop);
        else if (drag.Handle.Kind == EditKind.Card)
        {
            cardViews[drag.Handle.Card].Opacity = 1;
            return;
        }
        DrawCards(draft.Cards);
    }

    private void OpenMoveMenu(Button button, EditHandle handle)
    {
        if (editor is not { } draft) return;
        editorPress = null;
        var menu = new ContextMenu { PlacementTarget = button };
        if (handle.Kind == EditKind.Card)
        {
            if (handle.Card > 0) Add("앞으로", () => MoveCard(handle.Card, handle.Card - 1));
            if (handle.Card < draft.Cards.Length - 1) Add("뒤로", () => MoveCard(handle.Card, handle.Card + 1));
        }
        else
        {
            if (handle.Part > 0) Add("앞으로", () => MovePart(handle, new(handle.Card, handle.Part - 1)));
            if (handle.Part + 1 < draft.Cards[handle.Card].Parts.Length)
                Add("뒤로", () => MovePart(handle, new(handle.Card, handle.Part + 2)));
            Add("별도 타일로 놓기", () => MovePart(handle, new(handle.Card + 1, 0, true)));
            for (var i = 0; i < draft.Cards.Length; i++)
            {
                if (i == handle.Card) continue;
                var index = i;
                Add($"{CardTitle(draft.Cards[index])}에 넣기", () => MovePart(handle, new(index, draft.Cards[index].Parts.Length)));
            }
        }
        if (menu.Items.Count > 0) menu.IsOpen = true;

        void Add(string label, Action move)
        {
            var item = new MenuItem { Header = label };
            item.Click += (_, _) =>
            {
                move();
                DrawCards(draft.Cards);
            };
            menu.Items.Add(item);
        }
    }
}
