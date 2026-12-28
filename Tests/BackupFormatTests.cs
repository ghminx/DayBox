using DayBox;
using Microsoft.Data.Sqlite;

internal static class BackupFormatTests
{
    internal static void UsePatchedSqlite()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        if (System.Version.Parse(connection.ServerVersion) < new System.Version(3, 54, 1))
            throw new InvalidOperationException($"수정된 SQLite를 불러오지 못했습니다. 현재 버전 {connection.ServerVersion}");
        Console.WriteLine($"PASS SQLite {connection.ServerVersion} 로드");
    }

    internal static void ChecklistBackup(string folder)
    {
        var sourcePath = Path.Combine(folder, "checklist-source.db");
        var file = Path.Combine(folder, "checklist.daybox");
        ChecklistItem[] homeItems = [new("연구노트 작성", true), new("보고서 전달")];
        ChecklistItem[] tabItems = [new("회의 확인")];
        using (var source = new CalendarStore(sourcePath))
        {
            source.SaveHomeWidgets([new(HomeWidgetKind.Checklist, ChecklistItems: homeItems)]);
            source.SaveUserTabs([new(Guid.NewGuid(), "연구", [new(HomeWidgetKind.Checklist, ChecklistItems: tabItems)])]);
            source.ExportBackup(file);
        }
        if (!CalendarStore.CheckStartupDatabase(sourcePath))
            throw new InvalidOperationException("체크리스트를 저장한 DB를 시작 검증에서 거부함");
        using var target = new CalendarStore(Path.Combine(folder, "checklist-target.db"));
        using var backup = target.OpenBackup(file);
        target.RestoreBackup(backup, full: true);
        if (!target.ReadHomeWidgets().Single().ChecklistItems!.SequenceEqual(homeItems) ||
            !target.ReadPanelConfiguration().Tabs.Single().Widgets.Single().ChecklistItems!.SequenceEqual(tabItems))
            throw new InvalidOperationException("체크리스트의 탭별 항목이나 완료 상태가 복원되지 않음");
        Console.WriteLine("PASS 전체 백업에서 탭별 체크리스트와 완료 상태 복원");
    }

    internal static void SnippetsBackup(string folder)
    {
        var sourcePath = Path.Combine(folder, "snippets-source.db");
        var file = Path.Combine(folder, "snippets.daybox");
        SavedSnippet[] home = [new("검토 기준", "첫 줄\r\n\r\n마지막 줄 ")];
        SavedSnippet[] tab = [new("인수인계", "다음 작업\n확인 사항")];
        using (var source = new CalendarStore(sourcePath))
        {
            source.SaveHomeWidgets([new(HomeWidgetKind.Snippets, Snippets: home)]);
            source.SaveUserTabs([new(Guid.NewGuid(), "연구", [new(HomeWidgetKind.Snippets, Snippets: tab)])]);
        }
        using (var source = new CalendarStore(sourcePath))
        {
            if (!source.ReadHomeWidgets().Single().Snippets!.SequenceEqual(home))
                throw new InvalidOperationException("재시작 후 여러 줄 문구나 여백이 달라짐");
            source.ExportBackup(file);
        }
        using var target = new CalendarStore(Path.Combine(folder, "snippets-target.db"));
        using var backup = target.OpenBackup(file);
        target.RestoreBackup(backup, full: true);
        if (!target.ReadHomeWidgets().Single().Snippets!.SequenceEqual(home) ||
            !target.ReadPanelConfiguration().Tabs.Single().Widgets.Single().Snippets!.SequenceEqual(tab))
            throw new InvalidOperationException("전체 백업에서 탭별 문구가 복원되지 않음");
        Console.WriteLine("PASS 여러 줄 문구의 재시작 및 탭별 전체 백업 복원");
    }

    internal static void TransferSchedulesWithoutLocalSettings(string folder)
    {
        var sourcePath = Path.Combine(folder, "transfer-source.db");
        var targetPath = Path.Combine(folder, "transfer-target.db");
        var transferFile = Path.Combine(folder, "transfer" + CalendarStore.ScheduleTransferExtension);
        var fullFile = Path.Combine(folder, "transfer-source.daybox");
        var today = new DateTime(2026, 12, 1);
        const string privateText = "SOURCE_SETTINGS_678901";
        using var source = new CalendarStore(sourcePath);
        source.SaveSchedule(new(0, "이틀 일정", true, today.AddDays(-1), today.AddDays(1)));
        source.SaveSchedule(new(0, "오늘 회의", false, today.AddHours(9), today.AddHours(10), Reminder: ScheduleReminder.TenMinutes));
        var lastRepeat = today.AddDays(1).AddMonths(2);
        source.SaveSchedule(new(0, "내일 일정", true, today.AddDays(1), today.AddDays(2), true, ScheduleReminder.PreviousDayAtNine, true, lastRepeat));
        source.SaveDeckEntry(new(0, privateText, DeckAction.Url, "https://example.com/source", "link", "#C8B8FF", false));
        source.SaveHomeWidgets([new(HomeWidgetKind.Note, NoteId: Guid.NewGuid(), NoteText: privateText)]);
        source.ExportSchedules(transferFile);
        source.ExportBackup(fullFile);

        if (ReadValue(transferFile, "SELECT count(*) FROM sqlite_schema WHERE type='table' AND name NOT LIKE 'sqlite_%'") is not 2L ||
            ReadValue(transferFile, "SELECT count(*) FROM sqlite_schema WHERE name IN ('settings','deck_entries')") is not 0L ||
            System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(transferFile)).Contains(privateText, StringComparison.Ordinal))
            throw new InvalidOperationException("일정 전송 파일에 다른 PC로 보낼 수 없는 데이터가 포함됨");

        using var target = new CalendarStore(targetPath);
        target.SaveHomeWidgets([new(HomeWidgetKind.Agenda)]);
        target.SaveTheme(new(DayBoxTheme.Dark));
        target.SaveDeckEntry(new(0, "이 PC 버튼", DeckAction.Url, "https://example.com/local", "link", "#C8B8FF", false));
        target.SaveSchedule(new(0, "이전 일정", true, today, today.AddDays(1)));
        using var transfer = target.OpenBackup(transferFile);
        if (!transfer.SchedulesOnly || transfer.Counts != (3L, 0L)) throw new InvalidOperationException("일정 파일 미리 보기 오류");

        var renamed = Path.Combine(folder, "renamed-as-full.daybox");
        File.Copy(transferFile, renamed);
        RejectFull(() => CalendarStore.ReadBackup(renamed));
        RejectFull(() => target.RestoreBackup(transfer, full: true));
        RejectFull(() => CalendarStore.RecoverDatabase(targetPath, transfer));

        var undoFile = target.RestoreBackup(transfer, full: false);
        using var reopened = new CalendarStore(targetPath);
        if (reopened.ReadSchedules(today, today.AddDays(1)) is not [{ Text: "이틀 일정", AllDay: true }, { Text: "오늘 회의", AllDay: false, Reminder: ScheduleReminder.TenMinutes }] ||
            reopened.ReadSchedules(lastRepeat, lastRepeat.AddDays(1)) is not [{ Text: "내일 일정", ShowDDay: true, Reminder: ScheduleReminder.PreviousDayAtNine, RepeatMonthly: true }])
            throw new InvalidOperationException("받은 오늘 일정·종일 경계·미래 일정이 올바르게 복원되지 않음");
        CheckLocalSettings(reopened);

        using var undo = target.OpenBackup(undoFile);
        if (undo.SchedulesOnly || undo.Counts != (1L, 1L)) throw new InvalidOperationException("가져오기 전 전체 백업 누락");
        target.RestoreBackup(undo, full: false);
        if (target.ReadSchedules(today, today.AddDays(1)) is not [{ Text: "이전 일정" }])
            throw new InvalidOperationException("일정 가져오기 되돌리기 실패");
        using var full = target.OpenBackup(fullFile);
        target.RestoreBackup(full, full: false);
        CheckLocalSettings(target);
        target.RestoreBackup(full, full: true);
        if (target.ReadDeck() is not [{ Name: privateText }] || target.ReadHomeWidgets() is not [{ NoteText: privateText }] ||
            target.ReadSchedules(lastRepeat, lastRepeat.AddDays(1)) is not [{ ShowDDay: true, Reminder: ScheduleReminder.PreviousDayAtNine, RepeatMonthly: true }])
            throw new InvalidOperationException("전체 백업에서 Deck과 홈 설정 복원 실패");
        Console.WriteLine("PASS 일정 전용 파일과 오늘 일정, 로컬 설정 보존, 되돌리기 및 전체 복원 분리");

        foreach (var validFile in new[] { transferFile, fullFile })
        {
            var damaged = Path.Combine(folder, "damaged" + Path.GetExtension(validFile));
            File.WriteAllBytes(damaged, File.ReadAllBytes(validFile)[..512]);
            try
            {
                using var rejected = target.OpenBackup(damaged);
            }
            catch (Exception ex) when (ex is InvalidDataException or SqliteException)
            {
                continue;
            }
            throw new InvalidOperationException("손상된 DayBox 파일이 미리보기를 통과함");
        }
        if (target.DataCounts() != (3L, 1L)) throw new InvalidOperationException("손상 파일을 읽은 뒤 운영 DB가 변경됨");
        Console.WriteLine("PASS 잘린 일정 및 전체 백업 파일 거부와 운영 DB 보존");

        var legacy = Path.Combine(folder, "legacy-transfer" + CalendarStore.ScheduleTransferExtension);
        File.Copy(transferFile, legacy);
        RemoveCalendarOptions(legacy, 1);
        using var legacyTransfer = target.OpenBackup(legacy);
        target.RestoreBackup(legacyTransfer, full: false);
        if (target.ReadSchedules(today.AddDays(1), today.AddDays(2)) is not [{ Text: "내일 일정", ShowDDay: false, Reminder: ScheduleReminder.None }] ||
            Version(legacy) != 1)
            throw new InvalidOperationException("이전 일정 파일을 기본값으로 가져오거나 원본을 보존하지 못함");
        Console.WriteLine("PASS v1 일정 전용 파일은 기존 일정을 보존하고 새 옵션을 끈 상태로 가져옴");

        var oldReminderFile = Path.Combine(folder, "v2-transfer" + CalendarStore.ScheduleTransferExtension);
        File.Copy(transferFile, oldReminderFile);
        RemoveCalendarOptions(oldReminderFile, 2, keepReminders: true);
        using var oldReminderTransfer = target.OpenBackup(oldReminderFile);
        target.RestoreBackup(oldReminderTransfer, full: false);
        if (target.ReadSchedules(today.AddDays(1), today.AddDays(2)) is not
            [{ Text: "내일 일정", ShowDDay: true, Reminder: ScheduleReminder.PreviousDayAtNine, RepeatMonthly: false }])
            throw new InvalidOperationException("v2 일정 전송에서 기존 알림 옵션 유지 실패");
        Console.WriteLine("PASS v2 일정 파일의 D-Day·알림을 보존하고 반복은 기본값으로 가져옴");

        var invalidRepeat = Path.Combine(folder, "invalid-repeat" + CalendarStore.ScheduleTransferExtension);
        File.Copy(transferFile, invalidRepeat);
        ReadValue(invalidRepeat, "UPDATE schedules SET repeat_until='2026-11-01T00:00:00' WHERE repeat_monthly=1");
        var invalidRepeatRejected = false;
        try { using var rejected = target.OpenBackup(invalidRepeat); }
        catch (InvalidDataException) { invalidRepeatRejected = true; }
        if (!invalidRepeatRejected) throw new InvalidOperationException("잘못된 월간 반복 종료일을 가진 백업을 승인함");
        Console.WriteLine("PASS 유효하지 않은 반복 종료일을 가진 일정 파일 거부");

        static void CheckLocalSettings(CalendarStore store)
        {
            if (store.ReadDeck() is not [{ Name: "이 PC 버튼" }] ||
                store.ReadHomeWidgets() is not [{ Kind: HomeWidgetKind.Agenda }] || store.ReadTheme().Mode != DayBoxTheme.Dark)
                throw new InvalidOperationException("일정 가져오기 중 로컬 Deck 또는 홈 설정이 변경됨");
        }

        static void RejectFull(Action operation)
        {
            try { operation(); }
            catch (InvalidDataException) { return; }
            throw new InvalidOperationException("일정 전송 파일을 전체 백업으로 사용할 수 있음");
        }
    }

    internal static void ValidateUpdateSettings(string folder)
    {
        var db = Path.Combine(folder, "updates.db");
        var backup = Path.Combine(folder, "updates.daybox");
        using (var store = new CalendarStore(db))
        {
            store.ExportBackup(backup);
            using var preview = CalendarStore.ReadBackup(backup);
        }
        if (!CalendarStore.CheckStartupDatabase(db)) throw new InvalidOperationException("업데이트 설정이 없는 DB 거부");
        foreach (var path in new[] { db, backup })
        {
            using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT OR REPLACE INTO settings(key,value) VALUES('updates','null')";
            command.ExecuteNonQuery();
        }
        var accepted = CalendarStore.CheckStartupDatabase(db);
        try
        {
            using var preview = CalendarStore.ReadBackup(backup);
            throw new InvalidOperationException($"손상된 업데이트 설정 통과: 시작={accepted}, 백업=true");
        }
        catch (InvalidDataException) { }
        if (accepted) throw new InvalidOperationException("손상된 업데이트 설정이 시작 검사를 통과함");
        Console.WriteLine("PASS 업데이트 설정 누락 허용 및 손상된 DB·백업 차단");
    }

    internal static void RecoverWhenHomeWidgetsAreInvalid(string folder)
    {
        var db = Path.Combine(folder, "invalid-home.db");
        var backupPath = Path.Combine(folder, "healthy-home.daybox");
        using (var store = new CalendarStore(db))
        {
            store.SaveHomeWidgets([new(HomeWidgetKind.Clock)]);
            store.ExportBackup(backupPath);
        }
        if (!CalendarStore.CheckStartupDatabase(db)) throw new InvalidOperationException("정상 홈 설정이 시작 검사에서 거부됨");
        using (var connection = new SqliteConnection($"Data Source={db};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE settings SET value='{' WHERE key='home-widgets'";
            if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("홈 설정 손상 시나리오 준비 실패");
        }
        if (CalendarStore.CheckStartupDatabase(db)) throw new InvalidOperationException("손상된 홈 설정이 시작 검사를 통과함");
        var original = File.ReadAllBytes(db);
        using var backup = CalendarStore.ReadBackup(backupPath);
        var preserved = CalendarStore.RecoverDatabase(db, backup);
        using var restored = new CalendarStore(db);
        if (restored.ReadHomeWidgets() is not [{ Kind: HomeWidgetKind.Clock }] ||
            !File.ReadAllBytes(Path.Combine(preserved, "invalid-home.db")).SequenceEqual(original))
            throw new InvalidOperationException("홈 복구 후 설정 또는 손상 원본 보존 실패");
        Console.WriteLine("PASS 손상된 홈 설정을 시작 검사에서 감지하고 원본을 보존해 복구함");
    }

    public static void UpgradeAndReadLegacyBackup(string folder, int legacyVersion)
    {
        var profile = Directory.CreateDirectory(Path.Combine(folder, $"backup-v{legacyVersion}")).FullName;
        var path = Path.Combine(profile, "daybox.db");
        var oldBackup = Path.Combine(profile, "legacy.daybox");
        var newBackup = Path.Combine(profile, "current.daybox");
        using (var original = new CalendarStore(path))
        {
            original.SaveDeckEntry(new(0, "기존 버튼", DeckAction.Url, "https://example.com/", "link", "#C8B8FF", true));
            original.SaveHomeWidgets([new(HomeWidgetKind.Clock)]);
            if (legacyVersion >= 5)
            {
                var tab = new UserTab(Guid.NewGuid(), "Device", [new(HomeWidgetKind.WakeOnLan)]);
                original.SaveUserTabsAndPanelState([tab], new(PanelTab.Home, CustomTabId: tab.Id));
            }
            original.ExportBackup(oldBackup);
        }
        RemoveCalendarOptions(path, legacyVersion);
        RemoveCalendarOptions(oldBackup, legacyVersion);
        using var store = new CalendarStore(path);
        var preserved = Directory.EnumerateFiles(profile, "daybox-before-v8-*.db").SingleOrDefault();
        if (preserved is null || Version(preserved) != legacyVersion ||
            ReadValue(preserved, "SELECT name FROM deck_entries") is not "기존 버튼" ||
            !Equals(ReadValue(preserved, "SELECT value FROM settings WHERE key='home-widgets'"),
                ReadValue(oldBackup, "SELECT value FROM settings WHERE key='home-widgets'")))
            throw new InvalidOperationException($"v{legacyVersion} 운영 DB의 변경 전 보존본이 누락되거나 달라짐");
        using var backup = store.OpenBackup(oldBackup);
        store.RestoreBackup(backup, full: true);
        store.ExportBackup(newBackup);
        if (Version(path) != 8 || Version(newBackup) != 8 || Version(oldBackup) != legacyVersion ||
            store.ReadDeck() is not [{ Name: "기존 버튼", Favorite: true }] || store.ReadHomeWidgets() is not [{ Kind: HomeWidgetKind.Clock }])
            throw new InvalidOperationException("이전 백업의 데이터나 새 형식 번호가 올바르지 않음");
        if (legacyVersion >= 5 && (store.ReadPanelConfiguration().Tabs is not
            [{ Name: "Device", Widgets: [{ Kind: HomeWidgetKind.WakeOnLan }] }] ||
            !CalendarStore.CheckStartupDatabase(preserved)))
            throw new InvalidOperationException("기존 WOL 탭과 보존본을 이전 후 사용할 수 없음");
        Console.WriteLine($"PASS v{legacyVersion} 운영 DB를 보존한 뒤 이전하고 기존 백업을 복원해 v8로 내보냄");

        Stamp(newBackup, 9);
        try { using var unsupported = store.OpenBackup(newBackup); }
        catch (CalendarStore.NewerBackupFormatException ex) when (ex.Message.Contains("최신 DayBox", StringComparison.Ordinal))
        {
            Console.WriteLine("PASS 더 최신 백업은 손상 파일과 구분해 업데이트를 안내함");
            return;
        }
        throw new InvalidOperationException("지원하지 않는 백업 형식에 업데이트 안내가 누락됨");
    }

    public static void CheckLegacyAutomaticBackup(string folder, int version)
    {
        var profile = Path.Combine(folder, $"automatic-v{version}");
        var automatic = Directory.CreateDirectory(Path.Combine(profile, "Backups", "Automatic")).FullName;
        var first = new DateTime(2026, 11, 30);
        var latest = Path.Combine(automatic, "자동-2026-11-30.daybox");
        using var store = new CalendarStore(Path.Combine(profile, "daybox.db"));
        store.SaveSchedule(new(0, "기존 일정", true, first, first.AddDays(1)));
        store.ExportBackup(latest);
        RemoveCalendarOptions(latest, version);
        var original = File.ReadAllBytes(latest);

        store.CheckAutomaticBackup(first);
        if (!store.AutomaticBackupStatus.StartsWith("최근 자동 백업", StringComparison.Ordinal))
            throw new InvalidOperationException(store.AutomaticBackupStatus);
        var second = first.AddDays(1);
        store.CheckAutomaticBackup(second);
        if (Directory.GetFiles(automatic).Length != 1 ||
            !store.AutomaticBackupStatus.StartsWith("최근 자동 백업", StringComparison.Ordinal))
            throw new InvalidOperationException(store.AutomaticBackupStatus);

        store.SaveSchedule(new(0, "새 일정", true, second, second.AddDays(1)));
        store.CheckAutomaticBackup(second);
        var updated = Path.Combine(automatic, "자동-2026-12-01.daybox");
        using var backup = store.OpenBackup(updated);
        if (Version(updated) != 8 || backup.Store.ReadSchedules(second, second.AddDays(1)) is not [{ Text: "새 일정" }] ||
            !File.ReadAllBytes(latest).SequenceEqual(original))
            throw new InvalidOperationException("이전 자동 백업 보존 또는 새 자동 백업 내용이 올바르지 않음");
        Console.WriteLine($"PASS v{version} 자동 백업을 보존하고 일정 변경 시에만 새 자동 백업을 생성함");
    }

    public static void UpgradeV1WithoutLosingSchedules(string folder)
    {
        var profile = Directory.CreateDirectory(Path.Combine(folder, "legacy-calendar")).FullName;
        var path = Path.Combine(profile, "daybox.db");
        var day = new DateTime(2026, 11, 30);
        using (var original = new CalendarStore(path))
            original.SaveSchedule(new(0, "기존 일정", true, day, day.AddDays(1)));
        ReadValue(path, "DROP TABLE deck_entries");
        RemoveCalendarOptions(path, 1);

        using var store = new CalendarStore(path);
        var preserved = Directory.EnumerateFiles(profile, "daybox-before-v2-*.db").Single();
        if (Version(preserved) != 1 || ReadValue(preserved, "SELECT text FROM schedules") is not "기존 일정" ||
            Version(path) != 8 || store.ReadDeck().Count != 0 ||
            store.ReadSchedules(day, day.AddDays(1)) is not [{ Text: "기존 일정", ShowDDay: false, Reminder: ScheduleReminder.None }])
            throw new InvalidOperationException("v1 달력 이전에서 원본이나 기존 일정이 누락됨");
        Console.WriteLine("PASS v1 운영 DB의 원본과 일정을 보존하고 실행 덱 테이블을 생성함");
    }

    public static void RefreshAutomaticBackupAfterEachSave(string folder)
    {
        var profile = Path.Combine(folder, "automatic-same-day");
        var day = new DateTime(2026, 12, 3);
        var now = day.AddHours(1);
        var path = Path.Combine(profile, "daybox.db");
        var automatic = Path.Combine(profile, "Backups", "Automatic");
        var yesterday = Path.Combine(automatic, "자동-2026-12-02.daybox");
        var today = Path.Combine(automatic, "자동-2026-12-03.daybox");
        var tab = new UserTab(Guid.NewGuid(), "Device", [new(HomeWidgetKind.Clock)]);
        var state = new PanelState(PanelTab.Home, CustomTabId: tab.Id);

        using (var before = new CalendarStore(path))
        {
            before.SaveSchedule(new(0, "기존 일정", true, day, day.AddDays(1)));
            before.CheckAutomaticBackup(day.AddDays(-1));
            before.SaveOptions(new());
            before.CheckAutomaticBackup(now);
        }

        var preserved = File.ReadAllBytes(yesterday);
        using var store = new CalendarStore(path);
        var changes = new List<bool>();
        store.DataSaved += panelStateOnly =>
        {
            changes.Add(panelStateOnly);
            store.CheckAutomaticBackup(now);
        };
        store.CheckAutomaticBackup(now);
        var schedule = store.ReadSchedules(day, day.AddDays(1)).Single();
        store.SaveSchedule(schedule with { Text = "변경 일정" });
        using (var backup = CalendarStore.ReadBackup(today))
            if (backup.Store.ReadSchedules(day, day.AddDays(1)) is not [{ Text: "변경 일정" }])
                throw new InvalidOperationException("같은 날 수정한 일정이 자동 백업에 누락됨");

        store.SaveUserTabsAndPanelState([tab], state);
        using (var backup = CalendarStore.ReadBackup(today))
        {
            var (panel, tabs) = backup.Store.ReadPanelConfiguration();
            if (panel.CustomTabId != tab.Id || tabs is not [{ Name: "Device", Widgets: [{ Kind: HomeWidgetKind.Clock }] }])
                throw new InvalidOperationException("자동 백업에 사용자 탭과 활성 탭이 함께 저장되지 않음");
        }

        var stable = File.ReadAllBytes(today);
        var deck = new DeckEntry(0, "실행 버튼", DeckAction.Url, "https://example.com/", "link", "#C8B8FF", true);
        using (File.Open(today, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            store.SaveDeckLayout([deck], new(3));
            if (!store.AutomaticBackupStatus.StartsWith("자동 백업 오류", StringComparison.Ordinal) ||
                !File.ReadAllBytes(today).SequenceEqual(stable))
                throw new InvalidOperationException("갱신 실패 후 기존 백업을 보존하지 못함");
        }

        store.CheckAutomaticBackup(now);
        using (var backup = CalendarStore.ReadBackup(today))
            if (backup.Store.ReadDeck() is not [{ Name: "실행 버튼" }] ||
                backup.Store.ReadDeckPreferences().Columns != 3)
                throw new InvalidOperationException("재시도 후 자동 백업에 Deck 변경이 누락됨");

        stable = File.ReadAllBytes(today);
        store.SavePanelState(state);
        store.CheckAutomaticBackup(now);
        if (!changes.SequenceEqual([false, false, false]) || Directory.GetFiles(automatic).Length != 2 ||
            !File.ReadAllBytes(today).SequenceEqual(stable) || !File.ReadAllBytes(yesterday).SequenceEqual(preserved))
            throw new InvalidOperationException("동일한 설정을 다시 저장했거나 이전 날짜 백업을 덮어씀");
        store.SavePanelState(new(PanelTab.Deck));
        if (!changes.SequenceEqual([false, false, false, true]))
            throw new InvalidOperationException("일반 탭 이동이 예약 백업으로 표시되지 않음");
        Console.WriteLine("PASS 일정·탭·Deck 저장 때 당일 자동 백업 갱신과 실패 후 재시도");
    }

    public static void PreserveNewerAutomaticBackups(string folder)
    {
        var profile = Path.Combine(folder, "automatic-ahead");
        var automatic = Directory.CreateDirectory(Path.Combine(profile, "Backups", "Automatic")).FullName;
        var day = new DateTime(2026, 12, 3);
        using var store = new CalendarStore(Path.Combine(profile, "daybox.db"));
        store.SaveOptions(new());
        var today = Path.Combine(automatic, "자동-2026-12-03.daybox");
        var older = Path.Combine(automatic, "자동-2026-11-01.daybox");
        foreach (var path in new[] { today, older })
        {
            store.ExportBackup(path);
            Stamp(path, 9);
        }

        var latestBytes = File.ReadAllBytes(today);
        var olderBytes = File.ReadAllBytes(older);
        store.SaveSchedule(new(0, "새 일정", true, day, day.AddDays(1)));
        store.CheckAutomaticBackup(day);
        if (!File.ReadAllBytes(today).SequenceEqual(latestBytes) ||
            !store.AutomaticBackupStatus.Contains("최신 DayBox", StringComparison.Ordinal))
            throw new InvalidOperationException("당일 상위 버전 자동 백업 파일 또는 오류 안내 누락");

        for (var index = 1; index <= 8; index++)
        {
            store.SaveSchedule(new(0, $"다음 날 {index}", true, day, day.AddDays(1)));
            store.CheckAutomaticBackup(day.AddDays(index));
        }
        if (!File.ReadAllBytes(today).SequenceEqual(latestBytes) || !File.ReadAllBytes(older).SequenceEqual(olderBytes) ||
            Directory.GetFiles(automatic).Length != 9)
            throw new InvalidOperationException("다른 날짜 백업 생성이나 보존 정리가 상위 버전 파일을 훼손함");
        Console.WriteLine("PASS 더 최신 형식의 자동 백업은 당일 갱신과 보존 정리에서 유지");
    }

    public static void RecoverInvalidWakeSettings(string folder)
    {
        var profile = Path.Combine(folder, "invalid-wake-settings");
        var path = Path.Combine(profile, "daybox.db");
        var file = Path.Combine(profile, "good.daybox");
        using (var store = new CalendarStore(path))
        {
            store.SaveWakeTargets([new("작업 PC", "02:00:00:00:00:01")]);
            store.ExportBackup(file);
        }
        ReadValue(path, "UPDATE settings SET value='{' WHERE key='wol-targets'");
        if (CalendarStore.CheckStartupDatabase(path))
            throw new InvalidOperationException("손상된 WOL 설정이 시작 검사를 통과함");
        using var backup = CalendarStore.ReadBackup(file);
        var preserved = CalendarStore.RecoverDatabase(path, backup);
        using var restored = new CalendarStore(path);
        if (restored.ReadWakeTargets() is not [{ Name: "작업 PC" }] ||
            ReadValue(Path.Combine(preserved, "daybox.db"), "SELECT value FROM settings WHERE key='wol-targets'") is not "{")
            throw new InvalidOperationException("WOL 복구 후 원본이나 백업 설정을 찾을 수 없음");
        Console.WriteLine("PASS 손상된 WOL 설정을 시작 시 감지하고 원본을 보존한 뒤 복구");
    }

    private static long Version(string path) => (long)ReadValue(path, "PRAGMA user_version")!;

    private static void Stamp(string path, int version) => ReadValue(path, $"PRAGMA user_version = {version}");

    private static void RemoveCalendarOptions(string path, int version, bool keepReminders = false)
    {
        if (version < 5) ReadValue(path, "ALTER TABLE schedules DROP COLUMN repeat_monthly; ALTER TABLE schedules DROP COLUMN repeat_until");
        if (version < 4 && !keepReminders)
            ReadValue(path, "ALTER TABLE schedules DROP COLUMN show_dday; ALTER TABLE schedules DROP COLUMN reminder");
        Stamp(path, version);
    }

    private static object? ReadValue(string path, string sql)
    {
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
