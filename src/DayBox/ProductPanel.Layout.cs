using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using ScreenPoint = System.Drawing.Point;
using ScreenRectangle = System.Drawing.Rectangle;

namespace DayBox;

internal partial class ProductPanel
{
    private DesktopTile desktop = null!;
    private PanelAppearance appearance = new();
    private bool editingLayout;
    private string? editingDisplayKey;
    private SolidColorBrush? calendarDayFill;
    private SolidColorBrush? calendarWeekendFill;
    internal PanelAppearance SavedAppearance => appearance;

    internal void ConnectDesktop(DesktopTile host, PanelAppearance saved)
    {
        desktop = host;
        appearance = saved;
        SetBackgroundOpacity(saved.BackgroundOpacity);
        BindDrag(MovePanel, 0, 0);
        for (var y = -1; y <= 1; y++)
        for (var x = -1; x <= 1; x++)
            if (x != 0 || y != 0) AddResizeHandle(x, y);
    }

    internal void OpenLayoutEditor()
    {
        if (editingLayout) return;
        try { editingDisplayKey = DesktopTile.ReadDisplayLayout().Key; }
        catch (Win32Exception ex)
        {
            CalendarDialogs.Alert("위치 및 크기 편집", ex.Message);
            return;
        }
        LayoutNotice.Text = "";
        PanelOpacity.Value = appearance.BackgroundOpacity;
        SetLayoutEditor(true);
        ApplyLayoutButton.Focus();
    }

    internal void ResetPlacement()
    {
        try
        {
            var layout = DesktopTile.ReadDisplayLayout();
            var next = appearance.WithDisplayPlacement(layout.Key, null);
            var before = desktop.Bounds;
            desktop.Move(layout.Fit(null));
            if (CalendarDialogs.TrySave(LayoutNotice, () => store.SaveAppearance(next))) appearance = next;
            else
            {
                desktop.Move(before);
                CalendarDialogs.Alert("위치·크기 초기화", LayoutNotice.Text);
            }
        }
        catch (Win32Exception ex) { CalendarDialogs.Alert("위치·크기 초기화", ex.Message); }
    }

    internal void RestorePlacement(bool refreshDisplay = false)
    {
        if (editingLayout || !desktop.IsConnected) return;
        var placement = DesktopTile.ReadDisplayLayout().Restore(appearance);
        if (refreshDisplay || desktop.Bounds != placement) desktop.Move(placement);
    }

    private void SetLayoutEditor(bool enabled)
    {
        editingLayout = enabled;
        if (!enabled) editingDisplayKey = null;
        if (enabled) TabPicker.IsOpen = false;
        LayoutEditor.Visibility = ResizeHandles.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        PanelNavigation.IsEnabled = !enabled;
        PanelNavigation.Opacity = enabled ? 0 : 1;
        PanelPages.IsHitTestVisible = !enabled;
        KeyboardNavigation.SetTabNavigation(PanelPages, enabled ? KeyboardNavigationMode.None : KeyboardNavigationMode.Continue);
        PanelFrame.BorderBrush = (Brush)FindResource(enabled ? "AccentBrush" : "OutlineBrush");
    }

    private void EditLayout_Click(object sender, RoutedEventArgs e) => OpenLayoutEditor();
    private void ResetLayout_Click(object sender, RoutedEventArgs e) => ResetPlacement();
    private void CancelLayout_Click(object sender, RoutedEventArgs e) => CancelLayout();

    internal void CancelLayout()
    {
        if (!editingLayout) return;
        SetLayoutEditor(false);
        RestorePlacement();
        SetBackgroundOpacity(appearance.BackgroundOpacity);
    }

    private void ApplyLayout_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var layout = DesktopTile.ReadDisplayLayout();
            if (layout.Key != editingDisplayKey)
            {
                LayoutNotice.Text = "화면 구성이 변경되었습니다. 취소한 뒤 배치 편집을 다시 열어 주세요.";
                return;
            }
            var fit = layout.Fit(layout.Capture(desktop.Bounds));
            desktop.Move(fit);
            var next = appearance.WithDisplayPlacement(layout.Key, layout.Capture(fit)) with
                { BackgroundOpacity = (int)PanelOpacity.Value };
            if (!CalendarDialogs.TrySave(LayoutNotice, () => store.SaveAppearance(next))) return;
            appearance = next;
            SetLayoutEditor(false);
        }
        catch (Win32Exception ex) { LayoutNotice.Text = ex.Message; }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (deckDrag is not null && e.Key == Key.Escape)
        {
            FinishDeckDrag(drop: false);
            e.Handled = true;
        }
        else if (editingLayout && e.Key == Key.Escape)
        {
            CancelLayout();
            e.Handled = true;
        }
        else if (widgetDraft is not null && !movingWidget && e.Key == Key.Escape)
        {
            CancelWidgetSettings_Click(this, e);
            e.Handled = true;
        }
        else if (deckDraft is not null && e.Key == Key.Escape)
        {
            Deck_Click(this, e);
            e.Handled = true;
        }
        else if (settingsSection is not null && e.Key == Key.Escape)
        {
            ShowSavedTab();
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    private void PanelOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (editingLayout) SetBackgroundOpacity((int)e.NewValue);
    }

    private void SetBackgroundOpacity(int percent) => SetBackgroundOpacity(percent, appearance.BackgroundColor);

    private void SetBackgroundOpacity(int percent, string? color)
    {
        var alpha = percent / 100.0;
        var background = (SolidColorBrush)(color is null ? FindResource("PanelBrush") : BrushFrom(color));
        PanelFrame.Background = new SolidColorBrush(background.Color) { Opacity = alpha };
        if (calendarDayFill is not null) calendarDayFill.Opacity = alpha;
        if (calendarWeekendFill is not null) calendarWeekendFill.Opacity = alpha;
    }

    private void AddResizeHandle(int x, int y)
    {
        var handle = new Thumb
        {
            Cursor = x == 0 ? Cursors.SizeNS : y == 0 ? Cursors.SizeWE : x == y ? Cursors.SizeNWSE : Cursors.SizeNESW,
            HorizontalAlignment = x < 0 ? HorizontalAlignment.Left : x > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            VerticalAlignment = y < 0 ? VerticalAlignment.Top : y > 0 ? VerticalAlignment.Bottom : VerticalAlignment.Stretch,
            Margin = new Thickness(x == 0 ? 17 : 0, y == 0 ? 17 : 0, x == 0 ? 17 : 0, y == 0 ? 17 : 0)
        };
        if (x != 0) handle.Width = y == 0 ? 8 : 17;
        if (y != 0) handle.Height = x == 0 ? 8 : 17;
        handle.Template = (ControlTemplate)FindResource(x != 0 && y != 0 ? "ResizeCorner" : "ResizeEdge");
        System.Windows.Automation.AutomationProperties.SetAutomationId(handle, $"Resize{x},{y}");
        ResizeHandles.Children.Add(handle);
        BindDrag(handle, x, y);
    }

    private void BindDrag(Thumb handle, int xEdge, int yEdge)
    {
        ScreenRectangle initial = default;
        ScreenPoint start = default;
        handle.DragStarted += (_, _) =>
        {
            initial = desktop.Bounds;
            start = Forms.Cursor.Position;
        };
        handle.DragDelta += (_, _) =>
        {
            if (!editingLayout) return;
            var cursor = Forms.Cursor.Position;
            var x = cursor.X - start.X;
            var y = cursor.Y - start.Y;
            var next = initial;
            if (xEdge == 0 && yEdge == 0) next.Offset(x, y);
            else
            {
                var minimum = DesktopTile.MinimumSize(Forms.Screen.FromRectangle(initial));
                var left = xEdge < 0 ? Math.Min(initial.Left + x, initial.Right - minimum.Width) : initial.Left;
                var right = xEdge > 0 ? Math.Max(initial.Right + x, initial.Left + minimum.Width) : initial.Right;
                var top = yEdge < 0 ? Math.Min(initial.Top + y, initial.Bottom - minimum.Height) : initial.Top;
                var bottom = yEdge > 0 ? Math.Max(initial.Bottom + y, initial.Top + minimum.Height) : initial.Bottom;
                next = ScreenRectangle.FromLTRB(left, top, right, bottom);
            }
            try { desktop.Move(next, resizingOrMoving: true); }
            catch (Win32Exception ex) { LayoutNotice.Text = ex.Message; }
        };
        handle.DragCompleted += (_, _) =>
        {
            if (!editingLayout || !desktop.IsConnected) return;
            try { desktop.Move(desktop.Bounds); }
            catch (Win32Exception ex) { LayoutNotice.Text = ex.Message; }
        };
    }
}
