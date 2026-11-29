using System;
using System.IO;
using System.Linq;

namespace DayBox;

internal enum HomeWidgetKind { Agenda = 0, Favorites = 1, Clock = 2 }

internal sealed record HomeWidget(HomeWidgetKind Kind, bool FullWidth = false);

internal sealed partial class CalendarStore
{
    public HomeWidget[] ReadHomeWidgets()
    {
        HomeWidget[] defaults = [new(HomeWidgetKind.Agenda), new(HomeWidgetKind.Favorites)];
        var widgets = ReadSetting("home-widgets", defaults);
        if (widgets.Any(widget => widget is null || !Enum.IsDefined(widget.Kind)) ||
            widgets.Select(widget => widget.Kind).Distinct().Count() != widgets.Length)
            throw new InvalidDataException("홈 위젯 구성을 읽을 수 없습니다.");
        return widgets;
    }

    public void SaveHomeWidgets(HomeWidget[] widgets) => SaveSetting("home-widgets", widgets);
}
