using System;
using System.IO;

namespace DayBox;

internal enum PanelTab { Calendar, Home, Deck }
internal enum DayBoxTheme { System, Light, Dark }
internal sealed record ThemePreference(DayBoxTheme Mode = DayBoxTheme.System);
internal sealed record UpdatePreference(bool CheckAtStartup = true);

internal sealed record PanelBounds(string Monitor, double X, double Y, double Width, double Height);

internal sealed record PanelAppearance(PanelBounds? Bounds = null, int BackgroundOpacity = 100, string? BackgroundColor = null);

internal sealed record PanelState(PanelTab Tab = PanelTab.Calendar, bool Visible = true, Guid? CustomTabId = null);

internal sealed partial class CalendarStore
{
    public ThemePreference ReadTheme()
    {
        var value = ReadSetting("theme", new ThemePreference());
        if (!Enum.IsDefined(value.Mode)) throw new InvalidDataException("화면 테마를 읽을 수 없습니다.");
        return value;
    }

    public void SaveTheme(ThemePreference value) => SaveSetting("theme", value);

    public UpdatePreference ReadUpdatePreference() => ReadSetting("updates", new UpdatePreference());
    public void SaveUpdatePreference(UpdatePreference value) => SaveSetting("updates", value);

    public PanelAppearance ReadAppearance()
    {
        var value = ReadSetting("panel-appearance", new PanelAppearance());
        if (value.BackgroundOpacity is < 20 or > 100 ||
            value.BackgroundColor is not null && !CalendarOptions.IsColor(value.BackgroundColor) || value.Bounds is { } bounds &&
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
