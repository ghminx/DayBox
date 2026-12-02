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
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("탭 이름 변경", form, 360, Window.GetWindow(this));
        var name = CalendarDialogs.Input(tab.Name);
        name.MaxLength = UserTab.MaxNameLength;
        CalendarDialogs.AddField(form, "탭 이름", name);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            var next = tab with { Name = name.Text.Trim() };
            if (SaveTabChanges(userTabs.Select(item => item.Id == tab.Id ? next : item).ToArray(), state, error))
                window.DialogResult = true;
        });
        window.Loaded += (_, _) => { name.Focus(); name.SelectAll(); };
        if (window.ShowDialog() != true) return;
        if (ActiveUserTab?.Id == tab.Id)
        {
            HomeHeading.Text = ActiveUserTab.Name;
            HomeHeading.ToolTip = ActiveUserTab.Name;
        }
        RenderTabStrip();
    }

    private void AddUserTab_Click(object sender, RoutedEventArgs e)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("탭 추가", form, 360, null);
        var name = CalendarDialogs.Input("");
        name.MaxLength = UserTab.MaxNameLength;
        CalendarDialogs.AddField(form, "탭 이름", name);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "추가", () =>
        {
            var tab = new UserTab(Guid.NewGuid(), name.Text.Trim(), []);
            if (SaveTabChanges([.. userTabs, tab], state with { CustomTabId = tab.Id }, error)) window.DialogResult = true;
        });
        window.Loaded += (_, _) => name.Focus();
        if (window.ShowDialog() == true) ShowSavedTab();
    }

    private void ManageUserTabs_Click(object sender, RoutedEventArgs e)
    {
        var draft = userTabs.ToList();
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("탭 관리", form, 410, null);
        var list = new ListBox { Height = 150, Margin = new Thickness(0, 0, 0, 10) };
        AutomationProperties.SetName(list, "사용자 탭 목록");
        form.Children.Add(list);
        var name = CalendarDialogs.Input("");
        name.MaxLength = UserTab.MaxNameLength;
        CalendarDialogs.AddField(form, "탭 이름", name);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        var up = new Button { Content = "위로" };
        var down = new Button { Content = "아래로" };
        var remove = new Button { Content = "삭제" };
        up.Click += (_, _) => Move(-1);
        down.Click += (_, _) => Move(1);
        remove.Click += (_, _) =>
        {
            var index = list.SelectedIndex;
            draft.RemoveAt(index);
            Refresh(Math.Min(index, draft.Count - 1));
        };
        controls.Children.Add(up);
        controls.Children.Add(down);
        controls.Children.Add(remove);
        form.Children.Add(controls);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "적용", () =>
        {
            var nextState = draft.Any(tab => tab.Id == state.CustomTabId) ? state : state with { CustomTabId = null };
            if (SaveTabChanges([.. draft], nextState, error)) window.DialogResult = true;
        });

        list.SelectionChanged += (_, _) => SyncSelection();
        name.TextChanged += (_, _) =>
        {
            if (list.SelectedItem is not ListBoxItem item) return;
            var index = list.SelectedIndex;
            var title = name.Text.Trim();
            draft[index] = draft[index] with { Name = title };
            item.Content = title.Length > 0 ? title : "이름 없음";
            error.Text = "";
        };
        var activeIndex = draft.FindIndex(tab => tab.Id == state.CustomTabId);
        Refresh(draft.Count == 0 ? -1 : Math.Max(0, activeIndex));
        if (window.ShowDialog() == true) ShowSavedTab();

        void Refresh(int index)
        {
            list.Items.Clear();
            foreach (var tab in draft) list.Items.Add(new ListBoxItem { Content = tab.Name });
            list.SelectedIndex = index;
            SyncSelection();
        }

        void SyncSelection()
        {
            var index = list.SelectedIndex;
            name.Text = index >= 0 ? draft[index].Name : "";
            name.IsEnabled = remove.IsEnabled = index >= 0;
            up.IsEnabled = index > 0;
            down.IsEnabled = index >= 0 && index < draft.Count - 1;
        }

        void Move(int step)
        {
            var index = list.SelectedIndex;
            var neighbor = index + step;
            (draft[index], draft[neighbor]) = (draft[neighbor], draft[index]);
            Refresh(neighbor);
        }
    }

    private bool SaveTabChanges(UserTab[] tabs, PanelState nextState, TextBlock error)
    {
        if (tabs.Any(tab => !UserTab.IsValidName(tab.Name) ||
            (BuiltinTabNames.Contains(tab.Name, StringComparer.OrdinalIgnoreCase) &&
             !userTabs.Any(existing => existing.Id == tab.Id && existing.Name == tab.Name))))
        {
            error.Text = $"탭 이름은 기본 탭 이름과 달라야 하며 1~{UserTab.MaxNameLength}자로 입력해야 합니다.";
            return false;
        }
        if (tabs.Select(tab => tab.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != tabs.Length)
        {
            error.Text = "같은 이름의 탭이 이미 있습니다.";
            return false;
        }
        if (!CalendarDialogs.TrySave(error, () => store.SaveUserTabsAndPanelState(tabs, nextState))) return false;
        userTabs = tabs;
        state = nextState;
        return true;
    }
}
