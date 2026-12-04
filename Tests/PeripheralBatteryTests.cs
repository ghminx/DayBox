using DayBox;

internal static class PeripheralBatteryTests
{
    internal static void ValidateBatteryReportsAndLayout(string folder)
    {
        var keyboard = new byte[33];
        keyboard[1] = 0x20;
        keyboard[2] = 1;
        keyboard[4] = 80;
        Check(WindowsPeripheralBattery.ParseSonix(keyboard) == (80, false));
        keyboard[4] = 0;
        Check(WindowsPeripheralBattery.ParseSonix(keyboard) is null);
        Check(WindowsPeripheralBattery.ParseSonix([0, 0x20, 1, 0, 80]) is null);
        keyboard[1] = 0x55;
        keyboard[2] = 0x10;
        keyboard[25] = 2;
        keyboard[26] = 43;
        Check(WindowsPeripheralBattery.ParseSonixInfo(keyboard) == (43, false));

        var mouse = new byte[17];
        mouse[0] = 8;
        mouse[1] = 4;
        mouse[6] = 100;
        mouse[7] = 1;
        Check(WindowsPeripheralBattery.ParseCompX(mouse) == (100, true));
        mouse[6] = 101;
        Check(WindowsPeripheralBattery.ParseCompX(mouse) is null);

        var headset = new byte[65];
        headset[1] = 0xb0;
        headset[2] = 3;
        headset[4] = 67;
        headset[5] = 3;
        Check(WindowsPeripheralBattery.ParseNova5(headset) == (67, false));
        headset[2] = 2;
        Check(WindowsPeripheralBattery.ParseNova5(headset) is null);

        var bluetooth = WindowsPeripheralBattery.ProbeBluetooth([
            ("offline", false, 71, "Offline Keyboard"),
            ("offline", null, 71, "Offline Keyboard"),
            ("online", true, null, "Online Headset"),
            ("online", false, 64, "Online Headset"),
            ("pending", true, null, "Pending Keyboard")
        ]);
        Check(bluetooth is [
            { Key: "online", Reading: { Name: "Online Headset", Percent: 64, Kind: PeripheralKind.Headphones, Connection: PeripheralConnection.Bluetooth } },
            { Key: "pending", Reading: null }
        ]);

        var cache = new PeripheralBatteryList();
        var charging = new PeripheralBattery("무선 마우스", PeripheralKind.Mouse, 85, PeripheralConnection.UsbDongle, Charging: true);
        CheckMouseConnections(charging).GetAwaiter().GetResult();
        Check(cache.Update([new("mouse", charging)]) is [{ Charging: true, Stale: false }]);
        Check(cache.Update([new("mouse", null)]) is [{ Percent: 85, Charging: false, Stale: true }]);
        Check(cache.Update([new("mouse", charging with { Percent = 86 })]) is [{ Percent: 86, Charging: true, Stale: false }]);
        Check(cache.Update([new("mouse", null)]).Length == 1);
        Check(cache.Update([new("mouse", null)]).Length == 1);
        Check(cache.Update([new("mouse", null)]).Length == 0);
        Check(cache.Update([new("mouse", charging)]).Length == 1);
        Check(cache.Update([]).Length == 0);

        var aula = new PeripheralBattery("AULA F108Pro V2", PeripheralKind.Keyboard, 84, PeripheralConnection.UsbDongle);
        Check(cache.Update([new("keyboard", aula)]) is [{ Percent: 84, Stale: false }]);
        for (var miss = 0; miss < 5; miss++)
            Check(cache.Update([new("keyboard", null)]) is [{ Percent: 84, Stale: true }]);
        Check(cache.Update([new("keyboard", aula with { Percent = 83 })]) is [{ Percent: 83, Stale: false }]);
        Check(cache.Update([]).Length == 0);
        Check(cache.Update([new("keyboard", null)]).Length == 0);

        var path = Path.Combine(folder, "peripheral-layout.db");
        var widget = new HomeWidget(HomeWidgetKind.Batteries);
        var tab = new UserTab(Guid.NewGuid(), "배터리", [widget]);
        using (var store = new CalendarStore(path))
        {
            store.SaveHomeWidgets([widget]);
            store.SaveUserTabsAndPanelState([tab], new(PanelTab.Home, CustomTabId: tab.Id));
        }
        using var reopened = new CalendarStore(path);
        Check(reopened.ReadHomeWidgets() is [{ Kind: HomeWidgetKind.Batteries }]);
        Check(reopened.ReadPanelConfiguration().Item2 is [{ Widgets: [{ Kind: HomeWidgetKind.Batteries }] }]);
        Check(WidgetGrid.Arrange([widget], true) is [{ Width: 3, Height: 7 }]);
        Console.WriteLine("PASS 배터리 보고서 검증, 오프라인 응답 제외, 위젯 배치 재실행 복원");
    }

    private static async Task CheckMouseConnections(PeripheralBattery reading)
    {
        const string receiver = "vid_373b&pid_1085";
        const string cable = "vid_3554&pid_f58f";
        var requests = new List<string>();
        var wired = await WindowsPeripheralBattery.ProbeMouseAsync([receiver, cable], (_, id) =>
        {
            requests.Add(id);
            return Task.FromResult<PeripheralBattery?>(reading);
        });
        Check(requests.SequenceEqual([cable]));
        Check(wired is { Reading: { Connection: PeripheralConnection.UsbCable, Percent: 85, Charging: true } });

        requests.Clear();
        var wireless = await WindowsPeripheralBattery.ProbeMouseAsync([receiver, cable], (_, id) =>
        {
            requests.Add(id);
            return Task.FromResult(id == receiver ? reading : null);
        });
        Check(requests.SequenceEqual([cable, receiver]));
        Check(wireless is { Reading: { Connection: PeripheralConnection.UsbDongle } } && wireless.Key == wired?.Key);
        Check(await WindowsPeripheralBattery.ProbeMouseAsync([cable], (_, _) => Task.FromResult<PeripheralBattery?>(null)) is { Reading: null });
        Check(await WindowsPeripheralBattery.ProbeMouseAsync([], (_, _) => throw new InvalidOperationException()) is null);
    }

    private static void Check(bool passed)
    {
        if (!passed) throw new InvalidOperationException("배터리 응답 또는 위젯 저장 규칙 위반");
    }
}
