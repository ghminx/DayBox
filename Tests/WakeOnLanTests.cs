using DayBox;

internal static class WakeOnLanTests
{
    internal static void PacketAndSettings(string folder)
    {
        const string mac = "02:00:00:00:00:AB";
        var normalized = WakeOnLan.NormalizeMac(" 02-00-00-00-00-ab ");
        var bytes = Convert.FromHexString("0200000000AB");
        var expected = Enumerable.Repeat((byte)255, 6).Concat(Enumerable.Range(0, 16).SelectMany(_ => bytes));
        Check(normalized == mac && WakeOnLan.MagicPacket(mac).SequenceEqual(expected) &&
              WakeOnLan.NormalizeMac("FF:FF:FF:FF:FF:FF") is null && WakeOnLan.NormalizeMac("0") is null,
            "WOL 신호는 선택한 유선 MAC을 16회 담고 유효하지 않은 주소 제외");

        var database = Path.Combine(folder, "wol.db");
        var first = new WakeTarget("작업 PC", mac);
        var second = new WakeTarget("거실 PC", "02:00:00:00:00:AC", "192.168.0.25");
        var widget = new HomeWidget(HomeWidgetKind.WakeOnLan);
        using (var store = new CalendarStore(database))
        {
            store.SaveHomeWidgets([widget]);
            store.SaveWakeTargets([first, second]);
            var rejected = false;
            try { store.SaveWakeTargets([first, second with { Mac = first.Mac }]); }
            catch (InvalidOperationException) { rejected = true; }
            Check(rejected && store.ReadWakeTargets().SequenceEqual([first, second]),
                "중복 MAC 저장을 거부하고 기존 WOL 등록 목록 유지");
        }
        using var reopened = new CalendarStore(database);
        Check(reopened.ReadHomeWidgets().SequenceEqual([widget]) && reopened.ReadWakeTargets().SequenceEqual([first, second]),
            "WOL 위젯과 PC 두 대의 개별 이름·주소 복원");
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
        Console.WriteLine($"PASS {message}");
    }
}
