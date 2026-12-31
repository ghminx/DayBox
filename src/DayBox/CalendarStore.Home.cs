using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace DayBox;

internal enum HomeWidgetKind { Agenda = 0, Favorites = 1, Clock = 2, Note = 3, PcResources = 4, Agents = 5, Weather = 9, Processes = 10, Brightness = 11, Batteries = 12, Media = 13, Audio = 14, HomeAssistant = 15, WakeOnLan = 16, Checklist = 17, Snippets = 18, Network = 19 }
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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] StickyNoteFormat? NoteFormat = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HomeAssistantTile[]? DeviceTiles = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] HomeAssistantCard[]? DeviceCards = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ChecklistItem[]? ChecklistItems = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SavedSnippet[]? Snippets = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NoteTabs? Tabs = null)
{
    // 기존 본문과 서식은 첫 탭에 그대로 유지
    internal NotePage[] Pages() => [new(Tabs?.FirstName ?? "메모 1", NoteText!, NoteFormat), .. Tabs?.More ?? []];

    internal HomeWidget WithPages(NotePage[] pages, int selected) => this with
    {
        NoteText = pages[0].Text, NoteFormat = pages[0].Format,
        Tabs = new(pages[0].Name, pages[1..], selected)
    };
}

internal sealed record NotePage(string Name, string Text, StickyNoteFormat? Format = null);
internal sealed record NoteTabs(string FirstName, NotePage[] More, int Selected)
{
    internal const int MaxNameLength = 32;
    internal static bool ValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= MaxNameLength && !name.Any(char.IsControl);

    internal bool Valid()
    {
        return ValidName(FirstName) && More is not null && Selected >= 0 && Selected <= More.Length &&
            More.All(page => page is not null && ValidName(page.Name) && page.Text is not null &&
                (page.Format is null || page.Format.Fits(page.Text)));
    }
}

internal sealed record SavedSnippet(string Name, string Text)
{
    internal const int Limit = 100;
    internal const int NameLimit = 40;
    internal const int TextLimit = 16000;

    internal bool IsValid() => !string.IsNullOrWhiteSpace(Name) && Name.Length <= NameLimit &&
        !Name.Contains('\n') && !Name.Contains('\r') &&
        !string.IsNullOrWhiteSpace(Text) && Text.Length <= TextLimit;
}

internal sealed record ChecklistItem(string Text, bool Done = false)
{
    internal const int MaxLength = 100;
    internal const int Limit = 200;
}

internal enum HomeAssistantTileContent { Default, Controls, Readings, SeparateChoice }

internal enum HomeAssistantPartKind { Entity, Power, Readings, Mode, Temperature, Fan, Brightness, LightCount }

internal sealed record HomeAssistantPart(string EntityId, HomeAssistantPartKind Kind = HomeAssistantPartKind.Entity)
{
    internal bool IsValid() => HomeAssistantTile.IsEntityId(EntityId) && Kind switch
    {
        HomeAssistantPartKind.Entity or HomeAssistantPartKind.LightCount => true,
        HomeAssistantPartKind.Readings or HomeAssistantPartKind.Mode or HomeAssistantPartKind.Temperature or HomeAssistantPartKind.Fan =>
            EntityId.StartsWith("climate.", StringComparison.Ordinal),
        HomeAssistantPartKind.Brightness => EntityId.StartsWith("light.", StringComparison.Ordinal),
        HomeAssistantPartKind.Power => EntityId[..EntityId.IndexOf('.')] is "climate" or "switch" or "light" or "fan" or "humidifier",
        _ => false
    };
}

internal sealed record HomeAssistantCard(string? Anchor, bool Wide, bool StartRow, int? Height, HomeAssistantPart[] Parts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Compact = false)
{
    internal const int MinimumHeight = 100;
    internal const int MaximumHeight = 560;
}

internal sealed record HomeAssistantTile(string EntityId, bool Wide = false, bool StartRow = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] HomeAssistantTileContent Content = HomeAssistantTileContent.Default)
{
    internal const int Limit = 50;

    internal static bool IsEntityId(string? id)
    {
        if (id is null || id.Length > 180) return false;
        var dot = id.IndexOf('.');
        return dot > 0 && dot < id.Length - 1 && id.LastIndexOf('.') == dot &&
            id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '.');
    }
}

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
    private const HomeWidgetKind RemovedNaverMapWidget = (HomeWidgetKind)6;
    private const HomeWidgetKind RemovedPreviewWidget = (HomeWidgetKind)8;
    private const HomeWidgetKind RemovedSmartThingsWidget = (HomeWidgetKind)7;

    private static bool RemovedWidget(HomeWidget? widget) =>
        widget?.Kind is RemovedNaverMapWidget or RemovedSmartThingsWidget or RemovedPreviewWidget;

    internal string AgentObservationDirectory => Path.Combine(Path.GetDirectoryName(connection.DataSource)!, "AgentObservations");
    internal string WeatherLocationPreference => Path.Combine(Path.GetDirectoryName(connection.DataSource)!, "weather-location.enabled");
    internal string HomeAssistantProfilePath => Path.Combine(Path.GetDirectoryName(connection.DataSource)!, "home-assistant.connection");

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
        var widgets = ReadSetting("home-widgets", defaults).Where(widget => !RemovedWidget(widget)).ToArray();
        if (!ValidWidgets(widgets))
            throw new InvalidDataException("홈 위젯 구성을 읽을 수 없습니다.");
        return widgets;
    }

    public void SaveHomeWidgets(HomeWidget[] widgets)
    {
        if (!ValidWidgets(widgets)) throw new InvalidOperationException("홈 위젯 구성을 저장할 수 없습니다.");
        SaveSetting("home-widgets", widgets);
    }

    internal WakeTarget[] ReadWakeTargets()
    {
        WakeTarget[] targets;
        try { targets = ReadSetting("wol-targets", Array.Empty<WakeTarget>()); }
        catch (System.Text.Json.JsonException ex) { throw new InvalidDataException("WOL PC 목록을 읽을 수 없습니다.", ex); }
        if (!ValidWakeTargets(targets)) throw new InvalidDataException("WOL PC 목록을 읽을 수 없습니다.");
        return targets;
    }

    internal void SaveWakeTargets(WakeTarget[] targets)
    {
        if (!ValidWakeTargets(targets)) throw new InvalidOperationException("WOL PC 목록을 저장할 수 없습니다.");
        SaveSetting("wol-targets", targets);
    }

    private static bool ValidWakeTargets(WakeTarget[] targets) => targets.Length <= WakeTarget.Limit &&
        targets.All(target => target is not null && target.IsValid()) &&
        targets.Select(target => target.Mac).Distinct(StringComparer.Ordinal).Count() == targets.Length;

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
            if (tab?.Widgets is { } widgets && widgets.Any(RemovedWidget))
                tabs[index] = tab with { Widgets = widgets.Where(widget => !RemovedWidget(widget)).ToArray() };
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
                !names.Add(tab.Name) || !ValidWidgets(tab.Widgets))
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
        DataSaved?.Invoke(false);
    }

    private static bool ValidWidgets(HomeWidget[]? widgets)
    {
        if (widgets is null) return false;
        var kinds = new HashSet<HomeWidgetKind>();
        var notes = new HashSet<Guid>();
        foreach (var widget in widgets)
        {
            if (widget is null || !Enum.IsDefined(widget.Kind)) return false;
            if (widget.WideCell is { } wide && !WidgetGrid.Fits(wide, widget.Kind, true) ||
                widget.NarrowCell is { } narrow && !WidgetGrid.Fits(narrow, widget.Kind, false)) return false;
            if (widget.Size is { } size && !Enum.IsDefined(size)) return false;
            if (widget.Tabs is { } tabs && (widget.Kind != HomeWidgetKind.Note || !tabs.Valid())) return false;
            if (widget.Snippets is { } snippets && (widget.Kind != HomeWidgetKind.Snippets ||
                snippets.Length > SavedSnippet.Limit || snippets.Any(item => item is null || !item.IsValid()))) return false;
            if (widget.ChecklistItems is { } items && (widget.Kind != HomeWidgetKind.Checklist ||
                items.Length > ChecklistItem.Limit || items.Any(item => item is null ||
                    string.IsNullOrWhiteSpace(item.Text) || item.Text.Length > ChecklistItem.MaxLength ||
                    item.Text.Contains('\n') || item.Text.Contains('\r')))) return false;
            if (widget.AgentProviders is { } agents &&
                (widget.Kind != HomeWidgetKind.Agents || agents == 0 || (agents & ~AgentProvider.All) != 0)) return false;
            if (widget.ResourceMetrics is { } metrics &&
                (widget.Kind != HomeWidgetKind.PcResources || metrics == 0 || (metrics & ~PcMetric.All) != 0)) return false;
            if (widget.DeviceTiles is { } tiles && (widget.Kind != HomeWidgetKind.HomeAssistant || tiles.Length > HomeAssistantTile.Limit * 2 ||
                tiles.Any(tile => tile is null || !HomeAssistantTile.IsEntityId(tile.EntityId) || !Enum.IsDefined(tile.Content) ||
                    (tile.Content switch
                    {
                        HomeAssistantTileContent.Default => false,
                        HomeAssistantTileContent.SeparateChoice => !tile.EntityId.StartsWith("select.", StringComparison.Ordinal),
                        _ => !tile.EntityId.StartsWith("climate.", StringComparison.Ordinal)
                    })) ||
                tiles.Count(tile => tile.Content != HomeAssistantTileContent.Readings) > HomeAssistantTile.Limit ||
                tiles.GroupBy(tile => tile.EntityId, StringComparer.Ordinal).Any(group =>
                    group.Count() == 1 ? group.First().Content == HomeAssistantTileContent.Readings :
                    group.Count() != 2 || !group.Any(tile => tile.Content == HomeAssistantTileContent.Controls) ||
                    !group.Any(tile => tile.Content == HomeAssistantTileContent.Readings)))) return false;
            if (widget.DeviceCards is { } cards)
            {
                if (widget.Kind != HomeWidgetKind.HomeAssistant || widget.DeviceTiles is not { } selected ||
                    cards.Length > HomeAssistantTile.Limit * 7) return false;
                var selectedIds = selected.Select(tile => tile.EntityId).ToHashSet(StringComparer.Ordinal);
                var seenParts = new HashSet<HomeAssistantPart>();
                var seenAnchors = new HashSet<string>(StringComparer.Ordinal);
                if (cards.Any(card => card is null || card.Height is < HomeAssistantCard.MinimumHeight or > HomeAssistantCard.MaximumHeight ||
                    card.Anchor is { } anchor && (!selectedIds.Contains(anchor) || !seenAnchors.Add(anchor)) ||
                    card.Parts is not { Length: > 0 and <= HomeAssistantTile.Limit * 7 } ||
                    card.Parts.Any(part => part is null || !part.IsValid() || !selectedIds.Contains(part.EntityId) || !seenParts.Add(part)))) return false;
            }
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
