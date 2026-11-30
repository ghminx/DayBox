using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DayBox;

internal partial class ProductPanel
{
    private HomeWidget[] homeWidgets = [];
    private readonly Dictionary<HomeWidgetKind, WebPanelWidget> webWidgets = [];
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
        resourcePanel = null;
        agentPanel = null;
        var tab = ActiveUserTab;
        var widgets = tab?.Widgets ?? homeWidgets;
        PruneWebWidgets();
        EmptyHomeWidgets.Visibility = widgets.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var wideLayout = IsWideHomeLayout(HomeCards.ActualWidth);

        var row = 0;
        var column = 0;
        var noteNumber = 0;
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
                HomeWidgetKind.Note => StickyNoteCard(tab!.Id, widget, NoteName(++noteNumber)),
                HomeWidgetKind.PcResources => CreateResourceCard(widget.ResourceMetrics ?? PcMetric.All, widget.Size),
                HomeWidgetKind.Agents => CreateAgentCard(widget.Size ?? WidgetSize.Medium, widget.AgentProviders ?? AgentProvider.All),
                HomeWidgetKind.NaverMap or HomeWidgetKind.SmartThings => GetWebWidget(widget.Kind, tab!.Id),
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
        UpdateResourceSampling();
        UpdateAgentSampling();
        UpdateWebWidgets();
    }

    private WebPanelWidget GetWebWidget(HomeWidgetKind kind, Guid tabId)
    {
        if (webWidgets.TryGetValue(kind, out var widget)) return widget;
        widget = new WebPanelWidget(tabId, WebWidgetSite.For(kind), store.WebProfileDirectory(kind));
        webWidgets.Add(kind, widget);
        return widget;
    }

    private void PruneWebWidgets()
    {
        var tab = ActiveUserTab;
        foreach (var (kind, browser) in webWidgets.ToArray())
        {
            var keep = WebWidgetSite.For(kind).KeepsSession
                ? userTabs.Any(saved => saved.Widgets.Any(widget => widget.Kind == kind))
                : userTabs.Any(saved => saved.Id == browser.TabId && saved.Widgets.Any(widget => widget.Kind == kind)) &&
                  (HomePage.Visibility != Visibility.Visible || tab?.Id == browser.TabId);
            if (keep) continue;
            browser.Dispose();
            webWidgets.Remove(kind);
        }
    }

    private void UpdateWebWidgets(bool enabled = true)
    {
        PruneWebWidgets();
        var active = enabled && IsLoaded && panelVisible && HomePage.Visibility == Visibility.Visible;
        foreach (var widget in webWidgets.Values)
        {
            widget.SetViewport(ActualHeight);
            widget.SetActive(active && widget.Parent == HomeCards);
        }
    }

    private void RenderHomeWidgetSettings(HomeWidget? focus = null)
    {
        HomeWidgetNotice.Text = "";
        HomeWidgetNotice.Visibility = Visibility.Collapsed;
        HomeWidgetRows.Children.Clear();
        var widgets = EditedWidgets;
        EmptyHomeSettings.Visibility = widgets.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        AddHomeWidgetButton.IsEnabled = AvailableWidgetKinds(widgets).Length > 0;
        Button? focusButton = null;
        var noteNumber = 0;

        for (var index = 0; index < widgets.Length; index++)
        {
            var position = index;
            var widget = widgets[position];
            var name = widget.Kind == HomeWidgetKind.Note ? NoteName(++noteNumber) : WidgetName(widget.Kind);
            var width = widget.FullWidth ? "전체 폭" : "한 칸";
            var controls = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            var changeWidth = CommandButton(width, $"{name} 폭 변경, 현재 {width}", () =>
            {
                var next = (HomeWidget[])widgets.Clone();
                next[position] = widget with { FullWidth = !widget.FullWidth };
                SaveHomeWidgets(next, next[position]);
            });
            var up = CommandButton("↑", $"{name} 위로", () => MoveHomeWidget(position, -1));
            up.IsEnabled = position > 0;
            var down = CommandButton("↓", $"{name} 아래로", () => MoveHomeWidget(position, 1));
            down.IsEnabled = position + 1 < widgets.Length;
            var web = WebWidgetSite.Supports(widget.Kind);
            if (!web) controls.Children.Add(changeWidth);
            controls.Children.Add(up);
            controls.Children.Add(down);
            if (!web)
                controls.Children.Add(CommandButton("크기", $"{name} 크기, 현재 {SizeName(widget.Size ?? WidgetSize.Medium)}", () => EditWidgetSize(position)));
            if (widget.Kind == HomeWidgetKind.PcResources)
                controls.Children.Add(CommandButton("지표", "PC 자원 표시 지표", () => EditResourceMetrics(position)));
            if (widget.Kind == HomeWidgetKind.Agents)
                controls.Children.Add(CommandButton("제공자", "AI 에이전트 제공자", () => EditAgentProviders(position)));
            controls.Children.Add(CommandButton("제거", $"{name} 제거", () =>
            {
                if (widget.Kind != HomeWidgetKind.Note || ConfirmStickyNoteRemoval(name)) RemoveHomeWidget(position);
            }));
            if (focus == widget) focusButton = web ? controls.Children.OfType<Button>().Last() : changeWidth;

            var row = new DockPanel();
            DockPanel.SetDock(controls, Dock.Right);
            row.Children.Add(controls);
            row.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            var card = new Border { Child = row, Margin = new Thickness(0, 0, 0, 6) };
            card.SetResourceReference(StyleProperty, "PanelCard");
            card.Padding = new Thickness(9, 7, 8, 7);
            AutomationProperties.SetAutomationId(card, $"HomeSetting{widget.Kind}{widget.NoteId:N}");
            HomeWidgetRows.Children.Add(card);
        }
        if (focusButton is not null) focusButton.Focus();
    }

    private HomeWidgetKind[] AvailableWidgetKinds(HomeWidget[] widgets) => Enum.GetValues<HomeWidgetKind>()
        .Where(kind => kind == HomeWidgetKind.Note ? EditedWidgetTab is not null : widgets.All(widget => widget.Kind != kind))
        .Where(kind => !WebWidgetSite.Supports(kind) || EditedWidgetTab is not null)
        .ToArray();

    private void AddHomeWidget_Click(object sender, RoutedEventArgs e)
    {
        var widgets = EditedWidgets;
        var available = AvailableWidgetKinds(widgets);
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
        {
            var widget = widgetKind == HomeWidgetKind.Note
                ? new HomeWidget(widgetKind, NoteId: Guid.NewGuid(), NoteText: "")
                : new HomeWidget(widgetKind, FullWidth: widgetKind == HomeWidgetKind.Agents || WebWidgetSite.Supports(widgetKind));
            SaveHomeWidgets([.. widgets, widget], widget);
        }
    }

    private void EditWidgetSize(int position)
    {
        var widgets = EditedWidgets;
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("위젯 크기", form, 340, null);
        foreach (var size in Enum.GetValues<WidgetSize>())
        {
            form.Children.Add(CalendarDialogs.DialogButton(SizeName(size), () =>
            {
                var next = (HomeWidget[])widgets.Clone();
                next[position] = next[position] with { Size = size, FullWidth = size != WidgetSize.Small };
                if (SaveHomeWidgets(next, next[position])) window.DialogResult = true;
                else error.Text = HomeWidgetNotice.Text;
            }));
        }
        form.Children.Add(error);
        form.Children.Add(new Button { Content = "취소", IsCancel = true });
        window.ShowDialog();
    }

    private static string SizeName(WidgetSize size) => size switch
    {
        WidgetSize.Small => "작게",
        WidgetSize.Medium => "중간",
        WidgetSize.Large => "크게",
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    private void MoveHomeWidget(int index, int step)
    {
        var next = (HomeWidget[])EditedWidgets.Clone();
        var neighbor = index + step;
        (next[index], next[neighbor]) = (next[neighbor], next[index]);
        SaveHomeWidgets(next, next[neighbor]);
    }

    private void RemoveHomeWidget(int index)
    {
        var next = EditedWidgets.Where((_, position) => position != index).ToArray();
        if (SaveHomeWidgets(next, next.Length > 0 ? next[Math.Min(index, next.Length - 1)] : null) && next.Length == 0)
            AddHomeWidgetButton.Focus();
    }

    private bool SaveHomeWidgets(HomeWidget[] next, HomeWidget? focus)
    {
        if (!CalendarDialogs.TrySave(HomeWidgetNotice, () =>
        {
            if (EditedWidgetTab is { } tab)
                SaveUserTabWidgets(tab, next);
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

    private void SaveUserTabWidgets(UserTab tab, HomeWidget[] widgets)
    {
        var nextTabs = userTabs.Select(item => item.Id == tab.Id ? item with { Widgets = widgets } : item).ToArray();
        store.SaveUserTabs(nextTabs);
        userTabs = nextTabs;
        PruneWebWidgets();
    }

    private static string WidgetName(HomeWidgetKind kind) => kind switch
    {
        HomeWidgetKind.Agenda => "오늘 일정",
        HomeWidgetKind.Favorites => "즐겨찾기",
        HomeWidgetKind.Clock => "시계",
        HomeWidgetKind.Note => "스티커 메모",
        HomeWidgetKind.PcResources => "PC 자원",
        HomeWidgetKind.Agents => "AI 에이전트",
        HomeWidgetKind.NaverMap or HomeWidgetKind.SmartThings => WebWidgetSite.For(kind).Title,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
