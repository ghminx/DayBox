using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DayBox;

internal partial class ProductPanel
{
    private HomeWidget[] homeWidgets = [];
    private Guid? editingWidgetTabId;
    private UserTab? EditedWidgetTab => userTabs.FirstOrDefault(tab => tab.Id == editingWidgetTabId);
    private HomeWidget[] EditedWidgets => EditedWidgetTab?.Widgets ?? homeWidgets;

    internal void OpenHomeSettings() => OpenWidgetSettings(null);

    private void EditTabWidgets_Click(object sender, RoutedEventArgs e) => OpenWidgetSettings(ActiveUserTab);

    private void OpenWidgetSettings(UserTab? tab)
    {
        editingWidgetTabId = tab?.Id;
        WidgetSettingsHeading.Text = tab is null ? "홈 위젯" : $"{tab.Name} 위젯";
        ShowPage(HomeSettingsPage);
        RenderHomeWidgetSettings();
    }

    private void CompleteWidgetSettings_Click(object sender, RoutedEventArgs e)
    {
        if (EditedWidgetTab is { } tab) SelectUserTab(tab.Id);
        else SelectPanelTab(PanelTab.Home);
    }

    private static bool IsWideHomeLayout(double cardWidth) => cardWidth >= 700;

    private void LayoutHomeWidgets()
    {
        HomeCards.Children.Clear();
        HomeCards.RowDefinitions.Clear();
        var widgets = ActiveUserTab?.Widgets ?? homeWidgets;
        EmptyHomeWidgets.Visibility = widgets.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var wideLayout = IsWideHomeLayout(HomeCards.ActualWidth);

        var row = 0;
        var column = 0;
        foreach (var widget in widgets)
        {
            var wide = widget.FullWidth || !wideLayout;
            if (wide && column != 0)
            {
                row++;
                column = 0;
            }
            if (row == HomeCards.RowDefinitions.Count)
                HomeCards.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var card = widget.Kind switch
            {
                HomeWidgetKind.Agenda => HomeAgendaCard,
                HomeWidgetKind.Favorites => HomeFavoritesCard,
                HomeWidgetKind.Clock => HomeClockCard,
                _ => throw new InvalidOperationException("지원하지 않는 홈 위젯입니다.")
            };
            Grid.SetRow(card, row);
            Grid.SetColumn(card, column);
            Grid.SetColumnSpan(card, wide ? 2 : 1);
            card.Margin = wide ? new Thickness(0, 0, 0, 10) : new Thickness(column == 1 ? 5 : 0, 0, column == 0 ? 5 : 0, 10);
            HomeCards.Children.Add(card);

            if (wide || column == 1)
            {
                row++;
                column = 0;
            }
            else column = 1;
        }
    }

    private void RenderHomeWidgetSettings(HomeWidgetKind? focus = null)
    {
        HomeWidgetNotice.Text = "";
        HomeWidgetNotice.Visibility = Visibility.Collapsed;
        HomeWidgetRows.Children.Clear();
        var widgets = EditedWidgets;
        EmptyHomeSettings.Visibility = widgets.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        AddHomeWidgetButton.IsEnabled = widgets.Length < Enum.GetValues<HomeWidgetKind>().Length;
        Button? focusButton = null;

        for (var index = 0; index < widgets.Length; index++)
        {
            var position = index;
            var widget = widgets[position];
            var name = WidgetName(widget.Kind);
            var width = widget.FullWidth ? "전체 폭" : "한 칸";
            var controls = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var changeWidth = CommandButton(width, $"{name} 폭 변경, 현재 {width}", () =>
            {
                var next = (HomeWidget[])widgets.Clone();
                next[position] = widget with { FullWidth = !widget.FullWidth };
                SaveHomeWidgets(next, widget.Kind);
            });
            var up = CommandButton("↑", $"{name} 위로", () => MoveHomeWidget(position, -1));
            up.IsEnabled = position > 0;
            var down = CommandButton("↓", $"{name} 아래로", () => MoveHomeWidget(position, 1));
            down.IsEnabled = position + 1 < widgets.Length;
            controls.Children.Add(changeWidth);
            controls.Children.Add(up);
            controls.Children.Add(down);
            controls.Children.Add(CommandButton("제거", $"{name} 제거", () => RemoveHomeWidget(position)));
            if (focus == widget.Kind) focusButton = changeWidth;

            var row = new DockPanel();
            DockPanel.SetDock(controls, Dock.Right);
            row.Children.Add(controls);
            row.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            var card = new Border { Child = row, Margin = new Thickness(0, 0, 0, 6) };
            card.SetResourceReference(StyleProperty, "PanelCard");
            card.Padding = new Thickness(9, 7, 8, 7);
            AutomationProperties.SetAutomationId(card, $"HomeSetting{widget.Kind}");
            HomeWidgetRows.Children.Add(card);
        }
        if (focusButton is not null) focusButton.Focus();
    }

    private void AddHomeWidget_Click(object sender, RoutedEventArgs e)
    {
        var widgets = EditedWidgets;
        var available = Enum.GetValues<HomeWidgetKind>().Where(kind => widgets.All(widget => widget.Kind != kind)).ToArray();
        var form = new StackPanel { Margin = new Thickness(20) };
        var title = EditedWidgetTab is { } tab ? $"{tab.Name} 위젯 추가" : "홈 위젯 추가";
        var (window, _) = CalendarDialogs.CreateWindow(title, form, 380, null);
        HomeWidgetKind? selected = null;
        foreach (var kind in available)
        {
            var choice = CalendarDialogs.DialogButton(WidgetName(kind), () =>
            {
                selected = kind;
                window.DialogResult = true;
            });
            choice.HorizontalContentAlignment = HorizontalAlignment.Left;
            form.Children.Add(choice);
        }
        var cancel = CalendarDialogs.DialogButton("취소", () => window.DialogResult = false);
        cancel.IsCancel = true;
        cancel.HorizontalAlignment = HorizontalAlignment.Right;
        form.Children.Add(cancel);
        if (window.ShowDialog() == true && selected is { } widgetKind)
            SaveHomeWidgets([.. widgets, new HomeWidget(widgetKind)], widgetKind);
    }

    private void MoveHomeWidget(int index, int step)
    {
        var next = (HomeWidget[])EditedWidgets.Clone();
        var neighbor = index + step;
        (next[index], next[neighbor]) = (next[neighbor], next[index]);
        SaveHomeWidgets(next, next[neighbor].Kind);
    }

    private void RemoveHomeWidget(int index)
    {
        var next = EditedWidgets.Where((_, position) => position != index).ToArray();
        if (SaveHomeWidgets(next, next.Length > 0 ? next[Math.Min(index, next.Length - 1)].Kind : null) && next.Length == 0)
            AddHomeWidgetButton.Focus();
    }

    private bool SaveHomeWidgets(HomeWidget[] next, HomeWidgetKind? focus)
    {
        if (!CalendarDialogs.TrySave(HomeWidgetNotice, () =>
        {
            if (EditedWidgetTab is { } tab)
            {
                var nextTabs = userTabs.Select(item => item.Id == tab.Id ? item with { Widgets = next } : item).ToArray();
                store.SaveUserTabs(nextTabs);
                userTabs = nextTabs;
            }
            else
            {
                store.SaveHomeWidgets(next);
                homeWidgets = next;
            }
        }))
        {
            HomeWidgetNotice.Visibility = Visibility.Visible;
            return false;
        }
        RenderHomeWidgetSettings(focus);
        return true;
    }

    private static string WidgetName(HomeWidgetKind kind) => kind switch
    {
        HomeWidgetKind.Agenda => "오늘 일정",
        HomeWidgetKind.Favorites => "즐겨찾기",
        HomeWidgetKind.Clock => "시계",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
