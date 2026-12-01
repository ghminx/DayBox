using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DayBox;

internal enum HomeWidgetKind { Agenda = 0, Favorites = 1, Clock = 2, Note = 3, PcResources = 4, Agents = 5, NaverMap = 6, SmartThings = 7, Weather = 9, Processes = 10, Brightness = 11, Batteries = 12, Media = 13, Audio = 14 }
internal enum WidgetSize { Small, Medium, Large }

[Flags]
internal enum AgentProvider { Codex = 1, Claude = 2, All = Codex | Claude }

[Flags]
internal enum PcMetric { Cpu = 1, Ram = 2, Gpu = 4, Vram = 8, Disk = 16, All = Cpu | Ram | Gpu | Vram | Disk }

internal sealed record HomeWidget(HomeWidgetKind Kind, bool FullWidth = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? NoteId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NoteText = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PcMetric? ResourceMetrics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WidgetSize? Size = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AgentProvider? AgentProviders = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WidgetCell? WideCell = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] WidgetCell? NarrowCell = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] StickyNoteFormat? NoteFormat = null);

internal readonly record struct StickyNoteMark(int Start, int Length, bool Bold, bool Strike);

internal sealed record StickyNoteFormat(StickyNoteMark[] Marks, int[] Bullets)
{
    public bool Fits(string text)
    {
        if (Marks is null || Bullets is null || text.Contains('\r')) return false;
        var end = 0;
        foreach (var mark in Marks)
        {
            if (mark.Start < end || mark.Length <= 0 || mark.Start > text.Length - mark.Length ||
                (!mark.Bold && !mark.Strike) || text.AsSpan(mark.Start, mark.Length).Contains('\n')) return false;
            end = mark.Start + mark.Length;
        }

        var lastLine = -1;
        var lineCount = 1 + text.Count(character => character == '\n');
        foreach (var line in Bullets)
        {
            if (line <= lastLine || line >= lineCount) return false;
            lastLine = line;
        }
        return true;
    }
}

internal sealed record UserTab(Guid Id, string Name, HomeWidget[] Widgets)
{
    public const int MaxNameLength = 32;

    public static bool IsValidName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength &&
        name == name.Trim() && !name.Any(char.IsControl) && name is not ("홈" or "달력" or "실행 덱");
}

internal sealed partial class CalendarStore
{
    private const HomeWidgetKind RemovedPreviewWidget = (HomeWidgetKind)8;

    internal string AgentObservationDirectory => Path.Combine(Path.GetDirectoryName(connection.DataSource)!, "AgentObservations");
    internal string WeatherLocationPreference => Path.Combine(Path.GetDirectoryName(connection.DataSource)!, "weather-location.enabled");
    internal string WebProfileDirectory(HomeWidgetKind kind) => Path.Combine(Path.GetDirectoryName(connection.DataSource)!, "WebView", kind.ToString());

    public HomeWidget[] ReadHomeWidgets()
    {
        HomeWidget[] defaults =
        [
            new(HomeWidgetKind.Clock, WideCell: new(0, 0, 2, 4, true), NarrowCell: new(0, 0, 3, 3, true)),
            new(HomeWidgetKind.Agenda, WideCell: new(2, 0, 2, 4, true), NarrowCell: new(0, 3, 3, 4, true)),
            new(HomeWidgetKind.Weather, WideCell: new(4, 0, 2, 4, true), NarrowCell: new(0, 7, 3, 4, true)),
            new(HomeWidgetKind.Agents, WideCell: new(0, 4, 3, 5, true), NarrowCell: new(0, 11, 3, 5, true)),
            new(HomeWidgetKind.PcResources, WideCell: new(3, 4, 3, 5, true), NarrowCell: new(0, 16, 3, 5, true)),
            new(HomeWidgetKind.Favorites, WideCell: new(0, 9, 3, 4, true), NarrowCell: new(0, 21, 3, 5, true)),
            new(HomeWidgetKind.Note, NoteId: new("3b5e7abc-bc6e-4f94-9947-1571fe593ee4"), NoteText: "",
                WideCell: new(3, 9, 3, 4, true), NarrowCell: new(0, 26, 3, 4, true))
        ];
        var widgets = ReadSetting("home-widgets", defaults);
        if (!ValidWidgets(widgets))
            throw new InvalidDataException("홈 위젯 구성을 읽을 수 없습니다.");
        return widgets;
    }

    public void SaveHomeWidgets(HomeWidget[] widgets)
    {
        if (!ValidWidgets(widgets)) throw new InvalidOperationException("홈 위젯 구성을 저장할 수 없습니다.");
        SaveSetting("home-widgets", widgets);
    }

    public (PanelState State, UserTab[] Tabs) ReadPanelConfiguration()
    {
        var state = ReadPanelState();
        return (state, ReadUserTabs(state));
    }

    public UserTab[] ReadUserTabs(PanelState panelState)
    {
        var tabs = ReadSetting("user-tabs", Array.Empty<UserTab>());
        for (var index = 0; index < tabs.Length; index++)
        {
            var tab = tabs[index];
            if (tab?.Widgets is { } widgets && widgets.Any(widget => widget?.Kind == RemovedPreviewWidget))
                tabs[index] = tab with { Widgets = widgets.Where(widget => widget?.Kind != RemovedPreviewWidget).ToArray() };
        }
        ValidateUserTabs(tabs, panelState.CustomTabId);
        return tabs;
    }

    private static void ValidateUserTabs(UserTab[] tabs, Guid? activeTabId)
    {
        var ids = new HashSet<Guid>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tab in tabs)
        {
            if (tab is null || tab.Id == Guid.Empty || !ids.Add(tab.Id) || !UserTab.IsValidName(tab.Name) ||
                !names.Add(tab.Name) || !ValidWidgets(tab.Widgets, userTab: true))
                throw new InvalidDataException("사용자 탭 구성을 읽을 수 없습니다.");
        }
        if (activeTabId is { } customTabId && !ids.Contains(customTabId))
            throw new InvalidDataException("마지막 사용자 탭을 찾을 수 없습니다.");
    }

    public void SaveUserTabs(UserTab[] tabs)
    {
        ValidateUserTabs(tabs, ReadPanelState().CustomTabId);
        SaveSetting("user-tabs", tabs);
    }

    public void SaveUserTabsAndPanelState(UserTab[] tabs, PanelState panelState)
    {
        ValidateUserTabs(tabs, panelState.CustomTabId);
        using var transaction = connection.BeginTransaction();
        SaveSetting("user-tabs", tabs, transaction);
        SaveSetting("panel-state", panelState, transaction);
        transaction.Commit();
    }

    private static bool ValidWidgets(HomeWidget[]? widgets, bool userTab = false)
    {
        if (widgets is null) return false;
        var kinds = new HashSet<HomeWidgetKind>();
        var notes = new HashSet<Guid>();
        foreach (var widget in widgets)
        {
            if (widget is null || !Enum.IsDefined(widget.Kind)) return false;
            if (widget.WideCell is { } wide && !WidgetGrid.Fits(wide, widget.Kind, true) ||
                widget.NarrowCell is { } narrow && !WidgetGrid.Fits(narrow, widget.Kind, false)) return false;
            if (WebWidgetSite.Supports(widget.Kind) && (widget.Kind == HomeWidgetKind.SmartThings && !userTab || !widget.FullWidth || widget.Size is not null)) return false;
            if (widget.Size is { } size && !Enum.IsDefined(size)) return false;
            if (widget.AgentProviders is { } agents &&
                (widget.Kind != HomeWidgetKind.Agents || agents == 0 || (agents & ~AgentProvider.All) != 0)) return false;
            if (widget.ResourceMetrics is { } metrics &&
                (widget.Kind != HomeWidgetKind.PcResources || metrics == 0 || (metrics & ~PcMetric.All) != 0)) return false;
            if (widget.Kind == HomeWidgetKind.Note)
            {
                if (widget.NoteId is not { } id || id == Guid.Empty ||
                    widget.NoteText is null || !notes.Add(id) ||
                    widget.NoteFormat is { } format && !format.Fits(widget.NoteText)) return false;
            }
            else if (widget.NoteId is not null || widget.NoteText is not null || widget.NoteFormat is not null ||
                !kinds.Add(widget.Kind))
                return false;
        }
        return true;
    }
}
