namespace DayBox;

internal static class BrightnessTests
{
    internal static void RestoreSettingsAndConvertBrightness(string folder)
    {
        var path = Path.Combine(folder, "brightness.db");
        var transferPath = Path.Combine(folder, "brightness-transfer.db");
        var backup = Path.Combine(folder, "brightness.daybox");
        var raise = new BrightnessKey(3, 0x26);
        var lower = new BrightnessKey(3, 0x28);
        var shortcuts = new BrightnessShortcuts("ddc:display-one", raise, lower);
        using (var store = new CalendarStore(path))
        {
            Check(store.ReadBrightnessShortcuts() == new BrightnessShortcuts(), "기본 단축키 미등록");
            store.SaveHomeWidgets([new(HomeWidgetKind.Brightness)]);
            store.SaveBrightnessShortcuts(shortcuts);
            Check(!new BrightnessShortcuts(null, raise, raise).IsValid && !new BrightnessKey(8, 0x26).IsValid &&
                !new BrightnessKey(2, 0x7B).IsValid, "중복, Windows 키, 예약 F12 거부");
            store.ExportBackup(backup);
        }
        using var reopened = new CalendarStore(path);
        Check(reopened.ReadHomeWidgets() is [{ Kind: HomeWidgetKind.Brightness }] && reopened.ReadBrightnessShortcuts() == shortcuts,
            "위젯과 단축키 재실행 복원");
        using var destination = new CalendarStore(transferPath);
        using var snapshot = destination.OpenBackup(backup);
        destination.RestoreBackup(snapshot, full: false);
        Check(destination.ReadBrightnessShortcuts() == new BrightnessShortcuts(), "다른 PC에서 가져오기 중 단축키 보존");
        destination.RestoreBackup(snapshot, full: true);
        Check(destination.ReadBrightnessShortcuts() == shortcuts, "전체 복원 중 단축키 복원");
        Check(WindowsBrightness.Percentage(100, 200) == 50 && WindowsBrightness.NativeValue(35, 200) == 70 &&
            WindowsBrightness.NativeValue(-5, 200) == 0 && WindowsBrightness.NativeValue(105, 200) == 200,
            "비표준 모니터 밝기 범위 환산과 최솟값·최댓값 제한");
        Check(WindowsBrightness.NormalizeDevice(@"\\?\DISPLAY#ACME0001#5&987&0&UID12#{guid}") ==
            WindowsBrightness.NormalizeDevice(@"DISPLAY\ACME0001\5&987&0&UID12_0"), "내장 화면 장치 ID 대조");
        var edid = new byte[128];
        edid[57] = 0xfc;
        System.Text.Encoding.ASCII.GetBytes("SAMPLE 27\n").CopyTo(edid, 59);
        Check(WindowsBrightness.EdidModelName(edid) == "SAMPLE 27", "모니터 모델명 읽기");
        Console.WriteLine("PASS 화면 밝기 위젯과 단축키 저장·복원, 키 유효성, 장치 ID와 밝기 범위 환산");
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException($"화면 밝기 시험 실패 · {label}");
    }
}
