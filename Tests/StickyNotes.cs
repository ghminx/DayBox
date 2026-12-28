using DayBox;
using Microsoft.Data.Sqlite;
using System.Text.Json;

var folder = Directory.CreateTempSubdirectory("daybox-notes-").FullName;
try
{
    BackupFormatTests.UsePatchedSqlite();
    VerifyScheduleReminders(folder);
    VerifyMonthlySchedules(folder);
    BackupFormatTests.ValidateUpdateSettings(folder);
    VerifyScheduleDrag(folder);
    TwoNotesSurviveRestart(folder);
    HomeNotesSurviveRestart(folder);
    NoteFormattingSurvivesRestartAndRestore(folder);
    DuplicateNoteIdsLeaveTheSavedTabIntact(folder);
    BackupRespectsTheSelectedRestoreScope(folder);
    BackupFormatTests.TransferSchedulesWithoutLocalSettings(folder);
    SearchSavedSchedules(folder);
    PcResourceTests.ShortenHardwareDisplayNames();
    PcResourceTests.ShowOnlyDiscreteGraphics();
    PcResourceTests.RestoreMetricChoices(folder);
    PcResourceTests.ReadThermalSensors();
    AgentWidgetTests.ReadCodexQuotaAndSession();
    AgentWidgetTests.ObserveClaudeAndRestoreSizes(folder);
    AgentWidgetTests.KeepEachClaudeLimitUntilReset(folder);
    WakeOnLanTests.PacketAndSettings(folder);
    ProjectLauncherTests.RestoreOrderedTargets(folder);
    ProjectLauncherTests.ContinueAfterMissingTarget();
    ProjectLauncherTests.SaveWindowsSettingsTargets(folder);
    if (OperatingSystem.IsWindows()) ProjectLauncherTests.ClassifyDroppedTargets(folder);
    ProjectLauncherTests.RecoverWhenStoredTargetsAreInvalid(folder);
    WidgetLayoutsSurviveRestartAndRestore(folder);
    AutomaticWidgetLayoutSurvivesRestart(folder);
    WidgetLayoutRegressions.Verify(folder);
    HomeAssistantCardsSurviveRestart(folder);
    BackupFormatTests.RecoverWhenHomeWidgetsAreInvalid(folder);
    DefaultClockRespectsSavedHomeLayout(folder);
    CrowdedLayoutSurvivesRestore(folder);
    DeckLayoutSavesAsOneTransaction(folder);
    BackupFormatTests.UpgradeAndReadLegacyBackup(folder, 2);
    BackupFormatTests.UpgradeAndReadLegacyBackup(folder, 3);
    BackupFormatTests.UpgradeAndReadLegacyBackup(folder, 4);
    BackupFormatTests.UpgradeAndReadLegacyBackup(folder, 5);
    BackupFormatTests.UpgradeAndReadLegacyBackup(folder, 6);
    BackupFormatTests.UpgradeAndReadLegacyBackup(folder, 7);
    BackupFormatTests.ChecklistBackup(folder);
    BackupFormatTests.SnippetsBackup(folder);
    BackupFormatTests.CheckLegacyAutomaticBackup(folder, 2);
    BackupFormatTests.CheckLegacyAutomaticBackup(folder, 4);
    BackupFormatTests.RefreshAutomaticBackupAfterEachSave(folder);
    BackupFormatTests.PreserveNewerAutomaticBackups(folder);
    BackupFormatTests.RecoverInvalidWakeSettings(folder);
    BackupFormatTests.UpgradeV1WithoutLosingSchedules(folder);
    RetiredWidgetsAreIgnoredOnReadAndRestore(folder);
    await WeatherForecastTests.ReadForecastAndRestoreLayout(folder);
    ProcessWidgetTests.RestoreWidget(folder);
    BrightnessTests.RestoreSettingsAndConvertBrightness(folder);
    PeripheralBatteryTests.ValidateBatteryReportsAndLayout(folder);
    MediaProgressTests.Verify();
    await PortableUpdateTests.VerifyAsync();
    if (OperatingSystem.IsWindows())
    {
        ProcessWidgetTests.GroupByVerifiedApp();
        ProcessWidgetTests.ControlOnlyTheSelectedProcess();
    }
}
finally
{
    Directory.Delete(folder, recursive: true);
}

static void HomeAssistantCardsSurviveRestart(string folder)
{
    const string power = "switch.purifier";
    const string mode = "select.purifier_mode";
    const string climate = "climate.room";
    const string roomPower = "switch.room_power";
    var path = Path.Combine(folder, "home-assistant-cards.db");
    HomeAssistantTile[] tiles = [new(power), new(mode), new(climate), new(roomPower)];
    HomeAssistantCard[] cards =
    [
        new(power, true, false, 278, [new(power, HomeAssistantPartKind.Power), new(mode)]),
        new(null, false, false, null, [new(climate, HomeAssistantPartKind.Readings)]),
        new(roomPower, false, false, 125, [new(roomPower, HomeAssistantPartKind.Power)], Compact: true)
    ];
    var original = new HomeWidget(HomeWidgetKind.HomeAssistant, true, DeviceTiles: tiles, DeviceCards: cards);
    using (var store = new CalendarStore(path))
    {
        store.SaveHomeWidgets([original]);
        var duplicate = cards[1] with { Parts = [new(mode)] };
        try
        {
            store.SaveHomeWidgets([original with { DeviceCards = [cards[0], duplicate] }]);
            throw new Exception("같은 Home Assistant 항목을 두 카드에 저장함");
        }
        catch (InvalidOperationException) { }
    }
    using (var reopened = new CalendarStore(path))
    {
        var saved = reopened.ReadHomeWidgets().Single();
        Check(saved.DeviceTiles!.SequenceEqual(tiles) && saved.DeviceCards is
            [{ Wide: true, Height: 278 } first, { Anchor: null } second, { Compact: true, Height: 125 } third] &&
            first.Parts.SequenceEqual(cards[0].Parts) && second.Parts.SequenceEqual(cards[1].Parts) && third.Parts.SequenceEqual(cards[2].Parts),
            "Home Assistant의 카드 너비·높이·순서·분리 배치가 재실행 후 유지되고 중복 저장은 거부됨");
    }
}

static void VerifyScheduleDrag(string folder)
{
    var path = Path.Combine(folder, "drag.db");
    var start = new DateTime(2026, 12, 31, 23, 30, 0);
    var original = new Schedule(1, "회의", false, start, start.AddHours(2), true, ScheduleReminder.TenMinutes);
    using (var store = new CalendarStore(path))
    {
        store.SaveSchedule(original with { Id = 0 });
        var moved = original.ShiftOccurrence(original, 2, false)!;
        store.SaveSchedule(moved);
        store.SaveSchedule(moved.ShiftOccurrence(moved, -3, true)!);
    }
    using var reopened = new CalendarStore(path);
    Check(reopened.FindSchedule(1) == (original with { Start = start.AddDays(2), End = original.End.AddDays(2) }), "연도 경계 일정 이동 및 재실행");
    Check(reopened.FindSchedule(2) == (original with { Id = 2, Start = start.AddDays(-1), End = original.End.AddDays(-1) }), "복사 시 원본과 시간·알림·D-Day 유지");
    var series = new Schedule(3, "종일", true, start.Date, start.Date.AddDays(2), RepeatMonthly: true, RepeatUntil: start.Date.AddMonths(4));
    var winter = series with { Start = new DateTime(2027, 1, 31), End = new DateTime(2027, 2, 1), RepeatUntil = new DateTime(2027, 2, 28) };
    var adjusted = winter.ShiftOccurrence(winter, -1, false)!;
    Check(adjusted.RepeatUntil == winter.RepeatUntil &&
        adjusted.Occurrences(winter.Start.AddDays(-1), new DateTime(2027, 4, 1)).Count() == 2, "2월 말 마지막 회차 유지");
    var shorter = winter with { Start = winter.Start.AddDays(-1), End = winter.End.AddDays(-1), RepeatUntil = new DateTime(2027, 2, 27) };
    Check(shorter.ShiftOccurrence(shorter, 1, false)?.RepeatUntil == winter.Start, "이동 시 종료일을 당겨 추가 회차 방지");
    Check(winter.ShiftOccurrence(winter, -1, true) is { RepeatMonthly: false }, "월말 단건 복사 허용");
    var leap = winter with { Start = new DateTime(2028, 1, 31), End = new DateTime(2028, 2, 1), RepeatUntil = new DateTime(2028, 2, 29) };
    Check(leap.ShiftOccurrence(leap, -1, false)?.RepeatUntil == leap.RepeatUntil, "윤년 마지막 회차 유지");
    var later = series.OccurrenceAt(start.Date.AddMonths(1))!;
    Check(series.ShiftOccurrence(later, -1, false)?.RepeatUntil == series.RepeatUntil, "중간 회차 이동 시 4월 말 유지");
    var single = series.ShiftOccurrence(later, 1, true)!;
    Check(single.Id == 0 && single.Start == later.Start.AddDays(1) && single.End == later.End.AddDays(1) &&
        !single.RepeatMonthly && single.RepeatUntil is null, "반복 일정 한 회차 종일 복사");
    Check(series.ShiftOccurrence(later, 1, false)?.RepeatUntil == series.RepeatUntil?.AddDays(1), "반복 종료일 이동");
    Check(series.ShiftOccurrence(series.OccurrenceAt(start.Date.AddMonths(2))!, -1, false) is null, "월말 반복 불일치 방지");
}

static void VerifyScheduleReminders(string folder)
{
    var path = Path.Combine(folder, "calendar-reminders.db");
    var today = new DateTime(2026, 12, 1);
    var start = today.AddDays(3);
    var deadline = new Schedule(0, "회의", false, start.AddMinutes(5), start.AddHours(1), true, ScheduleReminder.TenMinutes);
    var allDay = new Schedule(0, "종일", true, start, start.AddDays(1), true, ScheduleReminder.PreviousDayAtNine);
    if (deadline.DDay(today) != "D-3" || deadline.DDay(start) is not null || deadline.DDay(start.AddDays(1)) is not null ||
        (deadline with { ShowDDay = false }).DDay(today) is not null ||
        deadline.ReminderAt() != start.AddMinutes(-5) || allDay.ReminderAt() != start.AddDays(-1).AddHours(9) ||
        (allDay with { Reminder = ScheduleReminder.SameDayAtNine }).ReminderAt() != start.AddHours(9))
        throw new InvalidOperationException("D-Day 또는 알림 시각 계산 오류");

    using (var store = new CalendarStore(path))
    {
        store.SaveSchedule(deadline);
        store.SaveSchedule(allDay);
        store.SaveSchedule(new(0, "일반 일정", false, start.AddHours(12), start.AddHours(13)));
        try
        {
            store.SaveSchedule(allDay with { Reminder = ScheduleReminder.TenMinutes });
            throw new InvalidOperationException("종일 일정에서 시간 일정 전용 알림이 저장됨");
        }
        catch (ArgumentException) { }
    }

    using var reopened = new CalendarStore(path);
    var trigger = deadline.ReminderAt()!.Value;
    var previousMorning = allDay.ReminderAt()!.Value;
    if (reopened.ReadReminders(trigger.AddSeconds(-5), trigger) is not [var scheduled] ||
        reopened.FindSchedule(scheduled.Id) is not { Text: "회의", ShowDDay: true, Reminder: ScheduleReminder.TenMinutes } ||
        reopened.ReadReminders(trigger, trigger.AddSeconds(5)).Count != 0 ||
        reopened.ReadReminders(previousMorning.AddSeconds(-5), previousMorning) is not [{ Text: "종일" }] ||
        reopened.ReadReminders(previousMorning, deadline.End.AddSeconds(1)).Count != 0)
        throw new InvalidOperationException("자정 경계, 알림 조회 구간 또는 저장 후 복원 오류");

    reopened.SaveSchedule(scheduled with { Reminder = ScheduleReminder.None });
    if (reopened.ReadReminders(trigger.AddSeconds(-5), trigger).Count != 0)
        throw new InvalidOperationException("해제한 일정 알림이 조회됨");
    Console.WriteLine("PASS 미래 일정 D-Day, 알림 경계·종일·해제, 재실행 복원");
}

static void VerifyMonthlySchedules(string folder)
{
    var path = Path.Combine(folder, "monthly.db");
    var start = new DateTime(2027, 1, 31, 14, 30, 0);
    var final = new DateTime(2027, 5, 31);
    var february = new DateTime(2027, 2, 28, 14, 30, 0);
    var march = new DateTime(2027, 3, 31, 14, 30, 0);
    var april = new DateTime(2027, 4, 30, 14, 30, 0);
    using (var store = new CalendarStore(path))
        store.SaveSchedule(new(0, "월말 회의", false, start, start.AddDays(1).AddHours(1), true,
            ScheduleReminder.TenMinutes, true, final));

    using var reopened = new CalendarStore(path);
    var series = reopened.FindSchedule(1)!;
    var occurrences = reopened.ReadSchedules(start.Date, final.AddDays(32));
    Check(occurrences.Select(item => item.Start).SequenceEqual([start, february, march, april, final.Add(start.TimeOfDay)]),
        "월 31일 반복은 짧은 달에 말일로 보정하고 다음 달에 원래 날짜 복귀");
    Check(reopened.ReadNextSchedule(start)?.Start == february, "다음 일정은 말일로 보정한 반복 회차를 포함함");
    var spanning = reopened.ReadSchedules(march.Date.AddDays(1), march.Date.AddDays(2));
    Check(spanning is [var overlap] && overlap.End == march.AddDays(1).AddHours(1) && overlap.DDay(march.Date.AddDays(-3)) == "D-3",
        "월간 반복은 날짜를 넘는 일정의 길이와 회차별 D-Day 유지");
    var trigger = february.AddMinutes(-10);
    var due = reopened.ReadReminders(trigger.AddSeconds(-5), trigger);
    Check(due is [var alarm] && alarm == series.OccurrenceAt(february) &&
        reopened.ReadReminders(trigger, trigger.AddSeconds(5)).Count == 0, "월간 반복 알림은 말일 회차에 한 번 조회됨");
    Check(reopened.ReadReminders(final.AddDays(1), final.AddDays(32)).Count == 0, "종료된 시리즈 알림 없음");
    var day30 = new Schedule(0, "월 30일", true, start.Date.AddDays(-1), start.Date, RepeatMonthly: true);
    Check(day30.OccurrenceAt(february.Date)?.Start.Day == 28 && day30.OccurrenceAt(march.Date.AddDays(-1))?.Start.Day == 30 &&
        day30.OccurrenceAt(march.Date) is null && series.OccurrenceAt(new DateTime(2027, 2, 27, 14, 30, 0)) is null,
        "월 30일도 짧은 달에 말일로 보정하며 다른 날짜는 회차가 아님");
    var leap = day30 with { Start = start.Date, End = start.Date.AddDays(1) };
    Check(leap.Occurrences(new DateTime(2028, 2, 1), new DateTime(2028, 3, 1)).Single().Start.Day == 29, "월 31일을 윤년 2월 29일로 보정");
    reopened.SaveSchedule(series with { Text = "수정된 시리즈" });
    Check(reopened.ReadSchedules(march.Date, march.Date.AddDays(1)) is [{ Text: "수정된 시리즈" }], "월간 규칙 수정 시 후속 회차 반영");
    reopened.DeleteSchedule(series.Id);
    Check(reopened.ReadSchedules(start.Date, final.AddDays(1)).Count == 0, "반복 일정 전체 삭제");
}

static void SearchSavedSchedules(string folder)
{
    using var store = new CalendarStore(Path.Combine(folder, "calendar-search.db"));
    var day = new DateTime(2026, 12, 1);
    store.SaveSchedule(new(0, "회의\nRoom A", false, day.AddHours(10), day.AddHours(11)));
    store.SaveSchedule(new(0, "출장 100%_완료", true, day.AddDays(-3), day.AddDays(-1)));
    store.SaveSchedule(new(0, "다음 회의", true, day.AddDays(3), day.AddDays(4)));
    Check(store.SearchSchedules("회의").Select(item => item.Text).SequenceEqual(new[] { "다음 회의", "회의\nRoom A" }),
        "화면 밖 날짜를 포함한 일정 본문 검색");
    Check(store.SearchSchedules(" room a ") is [{ AllDay: false }] &&
        store.SearchSchedules("%_") is [{ AllDay: true } trip] && trip.End - trip.Start == TimeSpan.FromDays(2),
        "영문·메모 및 특수문자 검색과 여러 날 일정");
    Check(store.SearchSchedules("없는 일정").Count == 0 && store.SearchSchedules("  ").Count == 0, "일정 검색 결과 없음");
}

static void AutomaticWidgetLayoutSurvivesRestart(string folder)
{
    var path = Path.Combine(folder, "widget-auto.db");
    HomeWidget[] widgets =
    [
        new(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "메모", WideCell: new(0, 3, 3, 6, AutoHeight: true),
            NarrowCell: new(0, 8, 3, 4)),
        new(HomeWidgetKind.Weather, WideCell: new(3, 2, 2, 5, true)),
        new(HomeWidgetKind.Audio),
        new(HomeWidgetKind.Media)
    ];
    var before = WidgetGrid.Arrange(widgets, wide: true);
    var recommended = WidgetGrid.Recommend(widgets, true, before,
        (index, width) => new(3, index == 1 && width >= 3 ? 8 : 0, 112), 716)!;
    Check(recommended.All(cell => cell.AutoHeight) && recommended[1].Width >= 3 &&
        recommended.SelectMany((cell, i) => recommended.Skip(i + 1).Select(cell.Overlaps)).All(overlaps => !overlaps),
        "추천 배치의 정보량·겹침·자동 높이");
    var saved = widgets.Select((widget, i) => widget with { WideCell = recommended[i] }).ToArray();
    using (var store = new CalendarStore(path)) store.SaveHomeWidgets(saved);
    using var reopened = new CalendarStore(path);
    var restored = reopened.ReadHomeWidgets();
    Check(restored.SequenceEqual(saved) && restored[0].NarrowCell == widgets[0].NarrowCell, "폭별 자동·수동 높이 저장");
    var measured = WidgetGrid.Arrange(restored, wide: true, (_, _) => 5, availableWidth: 716);
    Check(measured.All(cell => cell.Height == 5) && reopened.ReadHomeWidgets().SequenceEqual(saved), "자동 측정 중 저장값 보존");
    var resized = WidgetGrid.Transform(recommended[0], true, widgets[0].Kind, 0, 1, 0, 1, 716);
    Check(!resized.AutoHeight && resized.Height == recommended[0].Height + 1, "높이 직접 조절 시 수동 높이");
    Check(DeckTarget.Validate(DeckAction.App, @"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App") == null &&
        DeckTarget.Validate(DeckAction.App, @"shell:AppsFolder\example!App\..") is not null, "설치 앱 식별자 경계");
}

static void TwoNotesSurviveRestart(string folder)
{
    var path = Path.Combine(folder, "restart.db");
    var firstId = Guid.NewGuid();
    var secondId = Guid.NewGuid();
    var tabId = Guid.NewGuid();
    using (var store = new CalendarStore(path))
        store.SaveUserTabsAndPanelState([
            new UserTab(tabId, "업무", [
                new(HomeWidgetKind.Note, true, firstId, "회의 준비\n안건 확인"),
                new(HomeWidgetKind.Note, false, secondId, "보낼 첨부 파일")])
        ], new(PanelTab.Home, CustomTabId: tabId));

    using var reopened = new CalendarStore(path);
    var (state, tabs) = reopened.ReadPanelConfiguration();
    var notes = tabs.Single().Widgets;
    Check(state.CustomTabId == tabId && notes.Length == 2 &&
          notes[0] == new HomeWidget(HomeWidgetKind.Note, true, firstId, "회의 준비\n안건 확인") &&
          notes[1] == new HomeWidget(HomeWidgetKind.Note, false, secondId, "보낼 첨부 파일"),
          "한 탭에 저장한 두 메모의 텍스트·순서·폭이 재실행 후 유지됨");
}

static void NoteFormattingSurvivesRestartAndRestore(string folder)
{
    var path = Path.Combine(folder, "formatted-notes.db");
    var backup = Path.Combine(folder, "formatted-notes.daybox");
    var note = new HomeWidget(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "안건\n완료\n다음",
        NoteFormat: new([new(0, 2, true, false), new(3, 2, true, true)], [1, 2]));
    var legacy = new HomeWidget(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "**원문**\r\n- 메모");
    using (var source = new CalendarStore(path))
    {
        var grouped = note.WithPages([.. note.Pages(), new("연구", "두 번째", new([new(0, 1, true, false)], []))], 1);
        source.SaveHomeWidgets([grouped, legacy, new(HomeWidgetKind.Network)]);
        try
        {
            source.SaveHomeWidgets([grouped with { Tabs = grouped.Tabs! with { Selected = 2 } }]);
            throw new Exception("잘못된 메모 탭 번호를 허용함");
        }
        catch (InvalidOperationException) { }
        source.SaveUserTabs([new(Guid.NewGuid(), "서식", [note])]);
        var malformed = note with { NoteFormat = new([new(0, 3, true, false)], [1]) };
        try
        {
            source.SaveHomeWidgets([malformed]);
            throw new Exception("줄 경계를 넘는 메모 서식 저장 오류가 발생해야 함");
        }
        catch (InvalidOperationException) { }
        source.ExportBackup(backup);
    }

    bool HasFormatting(HomeWidget saved) => saved.NoteText == note.NoteText &&
        saved.NoteFormat is { } format && format.Marks.SequenceEqual(note.NoteFormat!.Marks) &&
        format.Bullets.SequenceEqual(note.NoteFormat.Bullets);

    static bool HasTabs(CalendarStore database) => database.ReadHomeWidgets() is
        [{ Tabs: { Selected: 1, More: [{ Name: "연구", Text: "두 번째", Format.Marks: [{ Bold: true }] }] } },
         _, { Kind: HomeWidgetKind.Network }];
    using var reopened = new CalendarStore(path);
    Check(HasTabs(reopened), "메모 탭과 네트워크 재실행 복원");
    Check(HasFormatting(reopened.ReadHomeWidgets()[0]) && reopened.ReadHomeWidgets()[1] == legacy &&
        HasFormatting(reopened.ReadPanelConfiguration().Tabs[0].Widgets.Single()),
        "Home·사용자 탭 메모 서식이 유지되고 기존 메모 원문을 그대로 읽음");

    using var target = new CalendarStore(Path.Combine(folder, "formatted-restore.db"));
    using (var input = target.OpenBackup(backup)) target.RestoreBackup(input, full: true);
    Check(HasTabs(target), "메모 탭과 네트워크 전체 백업 복원");
    Check(HasFormatting(target.ReadHomeWidgets()[0]) && target.ReadHomeWidgets()[1] == legacy &&
        HasFormatting(target.ReadPanelConfiguration().Tabs[0].Widgets.Single()),
        "전체 백업에서 메모 서식과 원문을 복원함");
}

static void DuplicateNoteIdsLeaveTheSavedTabIntact(string folder)
{
    var tabId = Guid.NewGuid();
    var note = new HomeWidget(HomeWidgetKind.Note, false, Guid.NewGuid(), "원본");
    var tab = new UserTab(tabId, "업무", [note]);
    using var store = new CalendarStore(Path.Combine(folder, "invalid-note.db"));
    store.SaveUserTabsAndPanelState([tab], new(PanelTab.Home, CustomTabId: tabId));

    var rejected = false;
    try
    {
        store.SaveUserTabs([tab with { Widgets = [note, note with { NoteText = "잘못된 복제본" }] }]);
    }
    catch (InvalidDataException)
    {
        rejected = true;
    }
    Check(rejected && store.ReadPanelConfiguration().Tabs.Single().Widgets.Single() == note,
        "같은 메모 ID의 저장을 거부하고 이전 데이터 유지");
}

static void HomeNotesSurviveRestart(string folder)
{
    var path = Path.Combine(folder, "home-note.db");
    var note = new HomeWidget(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "홈 메모\n두 번째 줄");
    using (var store = new CalendarStore(path))
        store.SaveHomeWidgets([new(HomeWidgetKind.Agenda), note]);
    using var reopened = new CalendarStore(path);
    Check(reopened.ReadHomeWidgets().Single(widget => widget.Kind == HomeWidgetKind.Note) == note,
        "Home의 스티커 메모를 다른 카드와 함께 저장하고 재실행 후 복원함");
}

static void BackupRespectsTheSelectedRestoreScope(string folder)
{
    using var source = new CalendarStore(Path.Combine(folder, "source.db"));
    using var target = new CalendarStore(Path.Combine(folder, "target.db"));
    var sourceTab = new UserTab(Guid.NewGuid(), "업무", [
        new(HomeWidgetKind.Note, false, Guid.NewGuid(), "백업 시점 메모\n둘째 줄"),
        new(HomeWidgetKind.Note, true, Guid.NewGuid(), "함께 복원할 메모")]);
    var targetTab = new UserTab(Guid.NewGuid(), "집", [
        new(HomeWidgetKind.Note, true, Guid.NewGuid(), "대상 PC 메모")]);
    source.SaveUserTabsAndPanelState([sourceTab], new(PanelTab.Home, CustomTabId: sourceTab.Id));
    target.SaveUserTabsAndPanelState([targetTab], new(PanelTab.Home, CustomTabId: targetTab.Id));
    var start = DateTime.Today;
    source.SaveSchedule(new(0, "옮긴 일정", true, start, start.AddDays(1)));

    var backupFile = Path.Combine(folder, "notes.daybox");
    source.ExportBackup(backupFile);
    using var backup = target.OpenBackup(backupFile);
    target.RestoreBackup(backup, full: false);
    var afterImport = target.ReadPanelConfiguration();
    Check(afterImport.State.CustomTabId == targetTab.Id &&
          afterImport.Tabs.Single().Widgets.SequenceEqual(targetTab.Widgets) &&
          target.ReadSchedules(start, start.AddDays(1)).Single().Text == "옮긴 일정",
        "일정만 가져올 때 대상 PC의 메모와 선택 탭을 유지함");

    target.RestoreBackup(backup, full: true);
    var afterRestore = target.ReadPanelConfiguration();
    Check(afterRestore.State.CustomTabId == sourceTab.Id && afterRestore.Tabs.Single().Widgets.SequenceEqual(sourceTab.Widgets),
        "전체 복원에서 선택 탭과 메모의 내용·순서·폭이 복원됨");
}

static void RetiredWidgetsAreIgnoredOnReadAndRestore(string folder)
{
    var sourceDirectory = Directory.CreateDirectory(Path.Combine(folder, "map-source")).FullName;
    var destination = Directory.CreateDirectory(Path.Combine(folder, "map-target")).FullName;
    using var source = new CalendarStore(Path.Combine(sourceDirectory, "daybox.db"));
    var mapTab = new UserTab(Guid.NewGuid(), "이동", [new(HomeWidgetKind.Clock)]);
    source.SaveUserTabsAndPanelState([mapTab], new(PanelTab.Home, CustomTabId: mapTab.Id));
    source.SaveHomeWidgets(mapTab.Widgets);
    var profiles = new[] { Path.Combine(sourceDirectory, "WebView", "NaverMap"), Path.Combine(sourceDirectory, "WebView", "SmartThings") };
    foreach (var profile in profiles)
    {
        Directory.CreateDirectory(profile);
        File.WriteAllText(Path.Combine(profile, "test-profile"), "browser data");
    }
    var legacyConnection = new SqliteConnectionStringBuilder { DataSource = Path.Combine(sourceDirectory, "daybox.db"), Pooling = false };
    using (var legacy = new SqliteConnection(legacyConnection.ToString()))
    {
        legacy.Open();
        using var write = legacy.CreateCommand();
        write.CommandText = """
            UPDATE settings SET value=$tabs WHERE key='user-tabs';
            UPDATE settings SET value=$home WHERE key='home-widgets';
            """;
        var previousTab = mapTab with { Widgets = [.. mapTab.Widgets, new((HomeWidgetKind)6, FullWidth: true),
            new((HomeWidgetKind)7, FullWidth: true), new((HomeWidgetKind)8, FullWidth: true)] };
        write.Parameters.AddWithValue("$tabs", JsonSerializer.Serialize(new[] { previousTab }));
        write.Parameters.AddWithValue("$home", JsonSerializer.Serialize(previousTab.Widgets));
        write.ExecuteNonQuery();
    }
    Check(source.ReadHomeWidgets().SequenceEqual(mapTab.Widgets) &&
          source.ReadPanelConfiguration().Tabs.Single().Widgets.SequenceEqual(mapTab.Widgets) &&
          !Enum.IsDefined((HomeWidgetKind)6) &&
          profiles.All(profile => File.Exists(Path.Combine(profile, "test-profile"))),
          "기존 Home과 사용자 탭에서 종료된 웹 위젯을 제외하고 로컬 프로필 파일 보존");
    var path = Path.Combine(folder, "map.daybox");
    source.ExportBackup(path);
    using var target = new CalendarStore(Path.Combine(destination, "daybox.db"));
    using var backup = target.OpenBackup(path);
    target.RestoreBackup(backup, full: true);
    var (state, tabs) = target.ReadPanelConfiguration();
    Check(state.CustomTabId == mapTab.Id &&
          tabs.Single().Widgets.SequenceEqual(mapTab.Widgets) &&
          target.ReadHomeWidgets().SequenceEqual(mapTab.Widgets) &&
          !Directory.Exists(Path.Combine(destination, "WebView")),
          "이전 백업에서 사용자 탭과 다른 위젯을 복원하고 종료된 위젯과 로컬 프로필 제외");
}

static void WidgetLayoutsSurviveRestartAndRestore(string folder)
{
    var sourcePath = Path.Combine(folder, "widget-layout.db");
    var backupPath = Path.Combine(folder, "widget-layout.daybox");
    var cell = new WidgetCell(2, 1, 3, 5);
    var agent = new HomeWidget(HomeWidgetKind.Agents, WideCell: cell);
    var clock = new HomeWidget(HomeWidgetKind.Clock, WideCell: new(0, 0, 2, 3));
    var tab = new UserTab(Guid.NewGuid(), "배치 시험", [agent, clock]);
    var narrow = WidgetGrid.Arrange([agent, clock], wide: false);
    Check(agent.NarrowCell is null && !narrow[0].Overlaps(narrow[1]) && narrow[0].Width <= 3 && agent.WideCell == cell,
        "좁은 자동 배치가 겹치지 않고 넓은 배치를 그대로 유지함");
    Check(WidgetGrid.Transform(cell, true, agent.Kind, 1, 0, -1, 4) == new WidgetCell(2, 1, 2, 5) &&
          WidgetGrid.Transform(cell, true, agent.Kind, 0, 1, 2, 1) == new WidgetCell(2, 1, 3, 6) &&
          WidgetGrid.Transform(cell, true, agent.Kind, -1, -1, -1, -1) == new WidgetCell(1, 0, 4, 6) &&
          WidgetGrid.Transform(cell, true, agent.Kind, -1, 0, 20, 0).Width == 2 &&
          WidgetGrid.Density(200, 270) == WidgetSize.Small && WidgetGrid.Density(250, 170) == WidgetSize.Medium &&
          WidgetGrid.Density(350, 250) == WidgetSize.Large, "가로·세로·모서리 조절, 최소 너비 및 표시 정보량");
    agent = agent with { NarrowCell = new(1, 4, 2, 3) };
    using (var source = new CalendarStore(sourcePath))
    {
        source.SaveHomeWidgets([agent, clock]);
        source.SaveUserTabs([tab with { Widgets = [agent, clock] }]);
        source.SaveTheme(new(DayBoxTheme.Light));
        source.ExportBackup(backupPath);
    }
    using (var reopened = new CalendarStore(sourcePath))
    {
        Check(reopened.ReadTheme().Mode == DayBoxTheme.Light && reopened.ReadHomeWidgets()[0] == agent &&
              reopened.ReadPanelConfiguration().Tabs[0].Widgets[0] == agent &&
              WidgetGrid.Arrange(reopened.ReadHomeWidgets(), true)[0] == cell &&
              WidgetGrid.Arrange(reopened.ReadHomeWidgets(), false)[0] == agent.NarrowCell,
            "Home·사용자 탭과 넓은·좁은 배치 및 테마가 재실행 후 유지됨");
    }
    using var other = new CalendarStore(Path.Combine(folder, "widget-target.db"));
    other.SaveTheme(new(DayBoxTheme.Dark));
    var localWidgets = other.ReadHomeWidgets();
    using (var input = other.OpenBackup(backupPath)) other.RestoreBackup(input, full: false);
    Check(other.ReadTheme().Mode == DayBoxTheme.Dark && other.ReadHomeWidgets().SequenceEqual(localWidgets),
        "다른 PC에서 가져오기는 이 PC의 테마와 위젯 배치를 유지함");
    using (var input = other.OpenBackup(backupPath)) other.RestoreBackup(input, full: true);
    Check(other.ReadTheme().Mode == DayBoxTheme.Light && other.ReadHomeWidgets()[0] == agent,
        "전체 복원은 테마와 위젯 배치를 복원함");
}

static void DefaultClockRespectsSavedHomeLayout(string folder)
{
    var path = Path.Combine(folder, "clock-layout.db");
    using (var store = new CalendarStore(path))
    {
        var widgets = store.ReadHomeWidgets();
        HomeWidgetKind[] order = [HomeWidgetKind.Clock, HomeWidgetKind.Agenda, HomeWidgetKind.Weather,
            HomeWidgetKind.Agents, HomeWidgetKind.PcResources, HomeWidgetKind.Favorites, HomeWidgetKind.Note];
        var wide = WidgetGrid.Arrange(widgets, wide: true);
        var narrow = WidgetGrid.Arrange(widgets, wide: false);
        Check(widgets.Select(widget => widget.Kind).SequenceEqual(order) &&
              wide.Take(3).SequenceEqual([new(0, 0, 2, 4, true), new(2, 0, 2, 4, true), new(4, 0, 2, 4, true)]) &&
              narrow.All(cell => cell.X == 0 && cell.Width == 3) && WidgetGrid.CanApply(widgets),
            "기본 홈의 시계·일정·날씨가 넓은 첫 줄과 좁은 한 열에 배치됨");

        store.SaveHomeWidgets(widgets.Where(widget => widget.Kind != HomeWidgetKind.Clock).ToArray());
    }

    using var reopened = new CalendarStore(path);
    Check(reopened.ReadHomeWidgets().All(widget => widget.Kind != HomeWidgetKind.Clock),
        "홈에서 제거한 시계가 재실행 시 자동으로 추가되지 않음");
}

static void CrowdedLayoutSurvivesRestore(string folder)
{
    using var source = new CalendarStore(Path.Combine(folder, "crowded-source.db"));
    using var target = new CalendarStore(Path.Combine(folder, "crowded-target.db"));
    var packed = new HomeWidget(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "기존 메모",
        NarrowCell: new(0, 0, 3, WidgetGrid.MaxRows));
    var extra = new HomeWidget(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: "추가 메모");
    HomeWidget[] widgets = [packed, extra];
    Check(WidgetGrid.CanApply([packed]) && !WidgetGrid.CanApply(widgets), "추가와 적용 전에 두 폭의 배치 가능 여부를 확인함");

    var backupPath = Path.Combine(folder, "crowded.daybox");
    source.SaveHomeWidgets(widgets);
    source.ExportBackup(backupPath);
    using var backup = target.OpenBackup(backupPath);
    target.RestoreBackup(backup, full: true);
    var restored = target.ReadHomeWidgets();
    var narrow = WidgetGrid.Arrange(restored, wide: false);
    var wide = WidgetGrid.Arrange(restored, wide: true);
    Check(restored.SequenceEqual(widgets) && narrow[0] == packed.NarrowCell && narrow[1].Y == WidgetGrid.MaxRows &&
          !narrow[0].Overlaps(narrow[1]) && !wide[0].Overlaps(wide[1]) && target.ReadHomeWidgets()[1].NarrowCell is null,
          "공간이 부족한 기존 백업을 복원한 뒤 카드를 누락하거나 임시 위치를 저장하지 않음");
}

static void DeckLayoutSavesAsOneTransaction(string folder)
{
    var path = Path.Combine(folder, "deck-layout.db");
    using var store = new CalendarStore(path);
    Check(store.ReadDeckPreferences().Columns == 0, "열 수가 저장되지 않은 덱은 자동 배치");
    var tile = new DeckEntry(0, "A", DeckAction.Url, "https://example.com/", "calendar", "#C8B8FF", true);
    store.SaveDeckLayout([tile, tile with { Name = "B", Icon = "mail" }, tile with { Name = "C" }], new(3));
    var original = store.ReadDeck();
    try
    {
        store.SaveDeckLayout([original[1] with { Name = "임시 변경" }, original[0] with { Id = long.MaxValue }], new(6));
        throw new Exception("실행 버튼 저장 오류가 발생해야 함");
    }
    catch (InvalidOperationException) { }
    Check(store.ReadDeck().SequenceEqual(original) && store.ReadDeckPreferences().Columns == 3,
        "덱 일괄 저장 실패 시 편집·삭제·열 수를 모두 유지함");
    var backupPath = Path.Combine(folder, "deck-layout.daybox");
    store.ExportBackup(backupPath);
    store.SaveDeckLayout([original[1], original[0] with { Icon = "mic" }, tile with { Icon = "monitor", Name = "D" }], new(0));
    using var reopened = new CalendarStore(path);
    var saved = reopened.ReadDeck();
    Check(saved.Select(item => item.Name).SequenceEqual(["B", "A", "D"]) &&
          saved.Select(item => item.Icon).SequenceEqual(["mail", "mic", "monitor"]) &&
          saved[0].Id == original[1].Id && saved[1].Id == original[0].Id && reopened.ReadDeckPreferences().Columns == 0,
        "덱 버튼 추가·편집·삭제·재정렬·아이콘·자동 열 수가 한 번에 저장됨");
    using var backup = reopened.OpenBackup(backupPath);
    reopened.RestoreBackup(backup, full: false);
    Check(reopened.ReadDeckPreferences().Columns == 0, "일정만 가져올 때 현재 덱 열 수 유지");
    reopened.RestoreBackup(backup, full: true);
    Check(reopened.ReadDeckPreferences().Columns == 3, "전체 백업에서 덱 열 수 복원");
}

static void Check(bool passed, string name)
{
    if (!passed) throw new InvalidOperationException(name);
    Console.WriteLine($"PASS {name}");
}
