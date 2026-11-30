using System;
using System.IO;

namespace DayBox;

internal enum PanelTab { Calendar, Home, Deck }

internal sealed record PanelBounds(string Monitor, double X, double Y, double Width, double Height);

internal sealed record PanelAppearance(PanelBounds? Bounds = null, int BackgroundOpacity = 100);

internal sealed record PanelState(PanelTab Tab = PanelTab.Calendar, bool Visible = true, Guid? CustomTabId = null);

internal sealed partial class CalendarStore
{
    public PanelAppearance ReadAppearance()
    {
        var value = ReadSetting("panel-appearance", new PanelAppearance());
        if (value.BackgroundOpacity is < 20 or > 100 || value.Bounds is { } bounds &&
            (string.IsNullOrWhiteSpace(bounds.Monitor) || !double.IsFinite(bounds.X) || !double.IsFinite(bounds.Y) ||
             !double.IsFinite(bounds.Width) || bounds.Width <= 0 || !double.IsFinite(bounds.Height) || bounds.Height <= 0))
            throw new InvalidDataException("패널 배치 설정을 읽을 수 없습니다.");
        return value;
    }

    public void SaveAppearance(PanelAppearance value) => SaveSetting("panel-appearance", value);

    public PanelState ReadPanelState()
    {
        var value = ReadSetting("panel-state", new PanelState());
        if (!Enum.IsDefined(value.Tab)) throw new InvalidDataException("마지막 탭 설정을 읽을 수 없습니다.");
        return value;
    }

    public void SavePanelState(PanelState value) => SaveSetting("panel-state", value);
}
