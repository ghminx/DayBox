using System;
using System.IO;

namespace DayBox;

internal sealed record BrightnessKey(uint Modifiers, uint Key)
{
    internal bool IsValid => (Modifiers & ~7u) == 0 && (Modifiers & 3u) != 0 &&
        (Key is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A or >= 0x70 and <= 0x7A or >= 0x21 and <= 0x28);
}

internal sealed record BrightnessShortcuts(string? TargetId = null, BrightnessKey? Raise = null, BrightnessKey? Lower = null)
{
    internal bool IsValid => TargetId is null or { Length: > 0 and <= 512 } &&
        (Raise is null || Raise.IsValid) && (Lower is null || Lower.IsValid) && (Raise is null || Raise != Lower);
}

internal sealed partial class CalendarStore
{
    public BrightnessShortcuts ReadBrightnessShortcuts()
    {
        var value = ReadSetting("brightness-shortcuts", new BrightnessShortcuts());
        if (!value.IsValid) throw new InvalidDataException("밝기 단축키 설정을 읽을 수 없습니다.");
        return value;
    }

    public void SaveBrightnessShortcuts(BrightnessShortcuts value)
    {
        if (!value.IsValid) throw new InvalidOperationException("밝기 단축키 조합이 올바르지 않습니다.");
        SaveSetting("brightness-shortcuts", value);
    }
}
