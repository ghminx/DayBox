using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private static readonly string[] BuiltinTabNames = ["Home", "Calendar", "Deck"];
    private UserTab[] userTabs = [];
    private UserTab? ActiveUserTab => userTabs.FirstOrDefault(tab => tab.Id == state.CustomTabId);
    private UserTab[]? tabStripSource;
    private Button[] tabStripButtons = [];
    private int inlineTabCount;
    private PanelState? tabStripState;
    private bool showAllTabs;
    private Button? firstTabResult;

    private void SelectUserTab(Guid id)
    {
        if (SavePanelState(state with { CustomTabId = id })) ShowSavedTab();
    }

    private void RenderTabStrip()
    {
        var available = Math.Max(0, PanelNavigation.ActualWidth - BuiltinTabs.ActualWidth - PanelTools.ActualWidth);
        var tabsChanged = tabStripSource != userTabs;
        var stateChanged = tabStripState != state;
        tabStripState = state;
        if (tabsChanged)
        {
            tabStripSource = userTabs;
            tabStripButtons = userTabs.Select(tab =>
            {
                var button = TabButton(tab.Name, () => SelectUserTab(tab.Id));
                AddTabRenameMenu(button, tab.Id);
                return button;
            }).ToArray();
        }
        var totalWidth = 0.0;
        for (var index = 0; index < tabStripButtons.Length; index++)
        {
            var button = tabStripButtons[index];
            MarkCurrentTab(button, userTabs[index].Id == state.CustomTabId);
            button.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            totalWidth += button.DesiredSize.Width;
        }

        var overflow = totalWidth > available;
        var compactMenu = PanelNavigation.ActualWidth < 400;
        OtherTabsButton.Content = compactMenu ? "☰" : "다른 탭 ▾";
        OtherTabsButton.Width = compactMenu ? 34 : 68;
        OtherTabsButton.Visibility = overflow ? Visibility.Visible : Visibility.Collapsed;
        if (overflow) available -= OtherTabsButton.Width + OtherTabsButton.Margin.Left + OtherTabsButton.Margin.Right;

        var previousCount = inlineTabCount;
        inlineTabCount = 0;
        foreach (var button in tabStripButtons)
        {
            if (button.DesiredSize.Width > available) break;
            available -= button.DesiredSize.Width;
            inlineTabCount++;
        }

        if (tabsChanged) UserTabStrip.Children.Clear();
        var renderedCount = tabsChanged ? 0 : previousCount;
        if (inlineTabCount < renderedCount)
            UserTabStrip.Children.RemoveRange(inlineTabCount, renderedCount - inlineTabCount);
        for (var index = renderedCount; index < inlineTabCount; index++)
            UserTabStrip.Children.Add(tabStripButtons[index]);

        MarkCurrentTab(OtherTabsButton, userTabs.Skip(inlineTabCount).Any(tab => tab.Id == state.CustomTabId));
        if (!TabPicker.IsOpen) return;
        if (!showAllTabs && !overflow)
        {
            TabPicker.IsOpen = false;
            PanelMenuButton.Focus();
        }
        else if (tabsChanged || stateChanged || !showAllTabs && inlineTabCount != previousCount)
            RenderTabPicker();
    }

    private static Button TabButton(string name, Action select, int textWidth = 120, bool mark = false)
    {
        var label = new TextBlock { Text = mark ? $"✓ {name}" : name, MaxWidth = textWidth, TextTrimming = TextTrimming.CharacterEllipsis };
        var button = new Button { Content = label, ToolTip = name, Padding = new Thickness(8, 5, 8, 5) };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => select();
        return button;
    }

    private static void MarkCurrentTab(Button button, bool current)
    {
        button.Background = current ? ActiveBrush : InactiveBrush;
        AutomationProperties.SetItemStatus(button, current ? "현재 탭" : "");
    }

    private void OtherTabs_Click(object sender, RoutedEventArgs e) => OpenTabPicker(OtherTabsButton, false);

    private void AllTabs_Click(object sender, RoutedEventArgs e) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => OpenTabPicker(PanelMenuButton, true)));

    private void OpenTabPicker(Button anchor, bool all)
    {
        if (!IsLoaded || !panelVisible || editingLayout) return;
        showAllTabs = all;
        TabPicker.PlacementTarget = anchor;
        TabSearch.Clear();
        RenderTabPicker();
        TabPicker.IsOpen = true;
    }

    private void TabPicker_Opened(object? sender, EventArgs e) => TabSearch.Focus();

    private void TabPicker_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            TabPicker.IsOpen = false;
            TabPicker.PlacementTarget.Focus();
        }
        else if (e.Key == Key.Enter && TabSearch.IsKeyboardFocused && firstTabResult is { } first)
            first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        else return;
        e.Handled = true;
    }

    private void TabSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (TabPicker.IsOpen) RenderTabPicker();
    }

    private void RenderTabPicker()
    {
        var resultHadFocus = TabPickerRows.IsKeyboardFocusWithin;
        TabPickerRows.Children.Clear();
        firstTabResult = null;
        var search = TabSearch.Text.Trim();

        void AddGroup(string heading, IEnumerable<(string Name, bool Current, Action Select, Guid? TabId)> rows)
        {
            var results = rows.Where(row => row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (results.Length == 0) return;
            TabPickerRows.Children.Add(Detail(heading));
            foreach (var row in results)
            {
                var button = TabButton(row.Name, () =>
                {
                    TabPicker.IsOpen = false;
                    row.Select();
                }, 180, row.Current);
                if (row.TabId is { } id) AddTabRenameMenu(button, id);
                MarkCurrentTab(button, row.Current);
                button.HorizontalContentAlignment = HorizontalAlignment.Left;
                firstTabResult ??= button;
                TabPickerRows.Children.Add(button);
            }
        }

        if (showAllTabs)
        {
            var isBuiltin = state.CustomTabId is null;
            AddGroup("기본 탭", [
                ("Home", isBuiltin && state.Tab == PanelTab.Home, () => SelectPanelTab(PanelTab.Home), null),
                ("Calendar", isBuiltin && state.Tab == PanelTab.Calendar, () => SelectPanelTab(PanelTab.Calendar), null),
                ("Deck", isBuiltin && state.Tab == PanelTab.Deck, () => SelectPanelTab(PanelTab.Deck), null)]);
        }
        var tabs = userTabs.Skip(showAllTabs ? 0 : inlineTabCount);
        AddGroup("사용자 탭", tabs.Select(tab => (tab.Name, tab.Id == state.CustomTabId, (Action)(() => SelectUserTab(tab.Id)), (Guid?)tab.Id)));
        if (firstTabResult is null) TabPickerRows.Children.Add(Detail("일치하는 탭이 없습니다."));
        if (resultHadFocus) TabSearch.Focus();
    }

    private void AddTabRenameMenu(Button button, Guid id)
    {
        var menu = new ContextMenu();
        var rename = new MenuItem { Header = "이름 바꾸기" };
        rename.Click += (_, _) =>
        {
            TabPicker.IsOpen = false;
            if (userTabs.FirstOrDefault(tab => tab.Id == id) is { } tab) EditUserTabName(tab);
        };
        menu.Items.Add(rename);
        button.ContextMenu = menu;
    }

    private void EditUserTabName(UserTab tab)
    {
        if (!EditTabDetails(tab, Window.GetWindow(this), (next, error) =>
            SaveTabChanges(userTabs.Select(item => item.Id == tab.Id ? next : item).ToArray(), state, error))) return;
        if (ActiveUserTab?.Id == tab.Id)
        {
            HomeHeading.Text = ActiveUserTab.Name;
            HomeHeading.ToolTip = ActiveUserTab.Name;
        }
        RenderTabStrip();
    }

    private static bool EditTabDetails(UserTab? tab, Window? owner, Func<UserTab, TextBlock, bool> accept)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow(tab is null ? "탭 추가" : "탭 이름 변경", form, 360, owner);
        var name = CalendarDialogs.Input(tab?.Name ?? "");
        name.MaxLength = UserTab.MaxNameLength;
        CalendarDialogs.AddField(form, "탭 이름", name);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, tab is null ? "추가" : "저장", () =>
        {
            var next = (tab ?? new UserTab(Guid.NewGuid(), "", [])) with { Name = name.Text.Trim() };
            if (accept(next, error)) window.DialogResult = true;
        });
        window.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
        return window.ShowDialog() == true;
    }

    private void ManageUserTabs_Click(object sender, RoutedEventArgs e)
    {
        const string dragFormat = "DayBox.UserTab";
        var draft = userTabs.ToList();
        var form = new StackPanel { Margin = new Thickness(18) };
        var hint = Detail("끌어서 순서를 바꾸고, 우클릭으로 이름을 바꾸거나 삭제하세요.");
        hint.TextWrapping = TextWrapping.Wrap;
        var (window, error) = CalendarDialogs.CreateWindow("탭 관리", form, 465, Window.GetWindow(this), hint);
        var rows = new StackPanel();
        UserTab? dragging = null;
        var scroll = new ScrollViewer { Content = rows, MaxHeight = 302, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        form.Children.Add(scroll);
        form.Children.Add(error);
        var actions = CalendarDialogs.AddActions(form, window, "적용", () =>
        {
            var nextState = draft.Any(tab => tab.Id == state.CustomTabId) ? state : state with { CustomTabId = null };
            if (SaveTabChanges([.. draft], nextState, error)) window.DialogResult = true;
        });
        var footer = new DockPanel { LastChildFill = false };
        form.Children.Remove(actions);
        var add = CalendarDialogs.DialogButton("탭 추가", () => EditDraft(null));
        add.Margin = new Thickness(0, 8, 0, 0);
        DayBoxIcons.SetButtonLabel(add, "탭 추가", DayBoxIcons.Plus);
        DockPanel.SetDock(add, Dock.Left);
        DockPanel.SetDock(actions, Dock.Right);
        footer.Children.Add(add);
        footer.Children.Add(actions);
        form.Children.Add(footer);

        Refresh();
        window.Loaded += (_, _) => add.Focus();
        if (window.ShowDialog() == true) ShowSavedTab();
        ManageTabsButton.Focus();

        void EditDraft(UserTab? original)
        {
            if (!EditTabDetails(original, window, (next, validation) =>
            {
                var proposed = original is null ? [.. draft, next] :
                    draft.Select(tab => tab.Id == next.Id ? next : tab).ToArray();
                validation.Text = TabNameError(proposed) ?? "";
                if (validation.Text.Length > 0) return false;
                draft = [.. proposed];
                return true;
            })) return;
            Refresh();
        }

        void Refresh(Guid? focus = null)
        {
            rows.Children.Clear();
            hint.Visibility = draft.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (draft.Count == 0)
            {
                rows.Children.Add(Detail("추가한 사용자 탭이 없습니다."));
                return;
            }

            foreach (var tab in draft)
            {
                var line = new DockPanel { LastChildFill = true };
                var row = new Border
                {
                    Child = line, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 5, 7, 5), Margin = new Thickness(1, 0, 1, 5),
                    AllowDrop = true, Cursor = Cursors.Hand, ToolTip = tab.Name
                };
                row.SetResourceReference(Border.BackgroundProperty, "CardBrush");
                row.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
                var menu = new ContextMenu();
                var rename = new MenuItem { Header = "이름 바꾸기" };
                rename.Click += (_, _) => EditDraft(tab);
                var delete = new MenuItem { Header = "삭제" };
                delete.SetResourceReference(Control.ForegroundProperty, "ErrorBrush");
                delete.Click += (_, _) =>
                {
                    if (!CalendarDialogs.Confirm("탭을 삭제할까요?", $"‘{tab.Name}’ 탭과 그 안의 위젯을 삭제합니다.", "삭제", window)) return;
                    draft.Remove(tab);
                    Refresh();
                };
                menu.Items.Add(rename);
                menu.Items.Add(delete);
                row.ContextMenu = menu;
                var options = new Button { Content = "⋯", Width = 30, Height = 30, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(0), ToolTip = "탭 옵션" };
                AutomationProperties.SetName(options, $"{tab.Name} 탭 옵션");
                options.Click += (_, _) =>
                {
                    menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                    menu.PlacementTarget = options;
                    menu.IsOpen = true;
                };
                row.ContextMenuOpening += (_, _) =>
                {
                    menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
                    menu.PlacementTarget = row;
                };
                options.PreviewKeyDown += (_, args) =>
                {
                    if (Keyboard.Modifiers != ModifierKeys.Alt || args.SystemKey is not (Key.Up or Key.Down)) return;
                    var index = draft.IndexOf(tab);
                    var next = index + (args.SystemKey == Key.Up ? -1 : 1);
                    if (next >= 0 && next < draft.Count)
                    {
                        (draft[index], draft[next]) = (draft[next], draft[index]);
                        Refresh(tab.Id);
                    }
                    args.Handled = true;
                };
                DockPanel.SetDock(options, Dock.Right);
                line.Children.Add(options);
                if (tab.Id == state.CustomTabId)
                {
                    var current = Detail("현재 탭");
                    current.VerticalAlignment = VerticalAlignment.Center;
                    current.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                    DockPanel.SetDock(current, Dock.Right);
                    line.Children.Add(current);
                }
                var grip = Detail("⠿");
                grip.FontSize = 17;
                grip.Margin = new Thickness(0, 0, 8, 0);
                grip.VerticalAlignment = VerticalAlignment.Center;
                line.Children.Add(grip);
                line.Children.Add(new TextBlock { Text = tab.Name, FontWeight = FontWeights.Bold,
                    TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                rows.Children.Add(row);
                if (tab.Id == focus) options.Focus();

                Point? dragOrigin = null;
                row.PreviewMouseLeftButtonDown += (_, args) =>
                    dragOrigin = options.IsMouseOver ? null : args.GetPosition(rows);
                row.PreviewMouseLeftButtonUp += (_, _) => dragOrigin = null;
                row.PreviewMouseMove += (_, args) =>
                {
                    if (args.LeftButton != MouseButtonState.Pressed) dragOrigin = null;
                    if (dragOrigin is not { } origin || options.IsMouseOver || dragging is not null) return;
                    var delta = args.GetPosition(rows) - origin;
                    if (Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance &&
                        Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance) return;
                    dragOrigin = null;
                    dragging = tab;
                    try { DragDrop.DoDragDrop(row, new DataObject(dragFormat, tab.Id.ToString("D")), DragDropEffects.Move); }
                    finally { dragging = null; }
                };
                row.DragOver += (_, args) =>
                {
                    if (dragging is null || dragging == tab || !args.Data.GetDataPresent(dragFormat))
                    {
                        args.Effects = DragDropEffects.None;
                        args.Handled = true;
                        return;
                    }
                    var after = args.GetPosition(row).Y >= row.ActualHeight / 2;
                    row.BorderThickness = new Thickness(1, after ? 1 : 2, 1, after ? 2 : 1);
                    row.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                    args.Effects = DragDropEffects.Move;
                    args.Handled = true;
                };
                row.DragLeave += (_, _) =>
                {
                    row.BorderThickness = new Thickness(1);
                    row.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
                };
                row.Drop += (_, args) =>
                {
                    if (dragging is not { } source || source == tab || !args.Data.GetDataPresent(dragFormat)) return;
                    var after = args.GetPosition(row).Y >= row.ActualHeight / 2;
                    draft.Remove(source);
                    draft.Insert(draft.IndexOf(tab) + (after ? 1 : 0), source);
                    args.Effects = DragDropEffects.Move;
                    args.Handled = true;
                    Refresh(source.Id);
                };
            }
        }
    }

    private string? TabNameError(UserTab[] tabs)
    {
        if (tabs.Any(tab => !UserTab.IsValidName(tab.Name) ||
            (BuiltinTabNames.Contains(tab.Name, StringComparer.OrdinalIgnoreCase) &&
             !userTabs.Any(existing => existing.Id == tab.Id && existing.Name == tab.Name))))
            return $"탭 이름은 기본 탭 이름과 달라야 하며 1~{UserTab.MaxNameLength}자로 입력해야 합니다.";
        return tabs.Select(tab => tab.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != tabs.Length
            ? "같은 이름의 탭이 이미 있습니다." : null;
    }

    private bool SaveTabChanges(UserTab[] tabs, PanelState nextState, TextBlock error)
    {
        if (TabNameError(tabs) is { } message)
        {
            error.Text = message;
            return false;
        }
        if (!CalendarDialogs.TrySave(error, () => store.SaveUserTabsAndPanelState(tabs, nextState))) return false;
        userTabs = tabs;
        state = nextState;
        return true;
    }
}
