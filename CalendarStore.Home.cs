using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace DayBox;

internal enum HomeWidgetKind { Agenda = 0, Favorites = 1, Clock = 2 }

internal sealed record HomeWidget(HomeWidgetKind Kind, bool FullWidth = false);

internal sealed record UserTab(Guid Id, string Name, HomeWidget[] Widgets)
{
    public const int MaxNameLength = 32;

    public static bool IsValidName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength &&
        name == name.Trim() && !name.Any(char.IsControl) && name is not ("홈" or "달력" or "실행 덱");
}

internal sealed partial class CalendarStore
{
    public HomeWidget[] ReadHomeWidgets()
    {
        HomeWidget[] defaults = [new(HomeWidgetKind.Agenda), new(HomeWidgetKind.Favorites)];
        var widgets = ReadSetting("home-widgets", defaults);
        if (!ValidWidgets(widgets))
            throw new InvalidDataException("홈 위젯 구성을 읽을 수 없습니다.");
        return widgets;
    }

    public void SaveHomeWidgets(HomeWidget[] widgets) => SaveSetting("home-widgets", widgets);

    public (PanelState State, UserTab[] Tabs) ReadPanelConfiguration()
    {
        var state = ReadPanelState();
        return (state, ReadUserTabs(state));
    }

    public UserTab[] ReadUserTabs(PanelState panelState)
    {
        var tabs = ReadSetting("user-tabs", Array.Empty<UserTab>());
        var ids = new HashSet<Guid>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tab in tabs)
        {
            if (tab is null || tab.Id == Guid.Empty || !ids.Add(tab.Id) || !UserTab.IsValidName(tab.Name) ||
                !names.Add(tab.Name) || !ValidWidgets(tab.Widgets))
                throw new InvalidDataException("사용자 탭 구성을 읽을 수 없습니다.");
        }
        if (panelState.CustomTabId is { } customTabId && !ids.Contains(customTabId))
            throw new InvalidDataException("마지막 사용자 탭을 찾을 수 없습니다.");
        return tabs;
    }

    public void SaveUserTabs(UserTab[] tabs) => SaveSetting("user-tabs", tabs);

    public void SaveUserTabsAndPanelState(UserTab[] tabs, PanelState panelState)
    {
        using var transaction = connection.BeginTransaction();
        SaveSetting("user-tabs", tabs, transaction);
        SaveSetting("panel-state", panelState, transaction);
        transaction.Commit();
    }

    private static bool ValidWidgets(HomeWidget[]? widgets) => widgets is not null &&
        widgets.All(widget => widget is not null && Enum.IsDefined(widget.Kind)) &&
        widgets.Select(widget => widget.Kind).Distinct().Count() == widgets.Length;
}
