using DayBox;
using Microsoft.Data.Sqlite;

internal static class ProjectLauncherTests
{
    internal static void ClassifyDroppedTargets(string folder)
    {
        var directory = Directory.CreateDirectory(Path.Combine(folder, "문서 폴더")).FullName;
        var executable = Path.Combine(directory, "Sample.exe");
        var document = Path.Combine(directory, "메모.txt");
        var shortcut = Path.Combine(directory, "바로가기.lnk");
        foreach (var file in new[] { executable, document, shortcut }) File.WriteAllText(file, "fixture");
        if (DeckDrop.FromPath(directory) is not { Name: "문서 폴더", Action: DeckAction.Folder } ||
            DeckDrop.FromPath(executable) is not { Name: "Sample", Action: DeckAction.App } ||
            DeckDrop.FromPath(document) is not { Name: "메모.txt", Action: DeckAction.File } ||
            DeckDrop.FromPath(shortcut) is not { Name: "바로가기", Action: DeckAction.App } ||
            DeckDrop.FromUrl("https://example.org/notes") is not { Name: "example.org", Action: DeckAction.Url } ||
            DeckDrop.FromUrl("file:///C:/demo.txt") is not null ||
            DeckDrop.FromPath(@"\\example.invalid\share\x.exe") is not null ||
            DeckDrop.FromPath(Path.Combine(directory, "missing.txt")) is not null)
            throw new InvalidOperationException("Deck 드롭의 대상 분류 또는 잘못된 입력 거부 실패");
        Console.WriteLine("PASS Deck 외부 드롭의 대상 분류 및 잘못된 주소·파일 거부");
    }

    public static void RecoverWhenStoredTargetsAreInvalid(string folder)
    {
        var profile = Directory.CreateDirectory(Path.Combine(folder, "launcher-recovery")).FullName;
        var path = Path.Combine(profile, "daybox.db");
        var snapshot = Path.Combine(profile, "healthy.daybox");
        var missing = Path.Combine(profile, "다른 PC의 앱.exe");
        using (var store = new CalendarStore(path))
        {
            store.SaveDeckEntry(new(0, "일반 버튼", DeckAction.File, missing, "file", "#C8B8FF", false));
            store.SaveDeckEntry(new(0, "프로젝트", DeckAction.Project, "", "folder", "#C8B8FF", true,
                [new(DeckAction.App, missing), new(DeckAction.Url, "https://example.com/")]));
            store.ExportBackup(snapshot);
        }
        if (!CalendarStore.CheckStartupDatabase(path)) throw new InvalidOperationException("다른 PC의 경로가 정상 런처를 차단함");

        using (var db = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            db.Open();
            using var corrupt = db.CreateCommand();
            corrupt.CommandText = "UPDATE deck_entries SET target='[]' WHERE kind=$kind";
            corrupt.Parameters.AddWithValue("$kind", (int)DeckAction.Project);
            corrupt.ExecuteNonQuery();
        }
        if (CalendarStore.CheckStartupDatabase(path)) throw new InvalidOperationException("손상된 런처가 시작 검사를 통과함");

        var original = File.ReadAllBytes(path);
        using var backup = CalendarStore.ReadBackup(snapshot);
        var archive = CalendarStore.RecoverDatabase(path, backup);
        using var restored = new CalendarStore(path);
        if (!File.ReadAllBytes(Path.Combine(archive, "daybox.db")).SequenceEqual(original) ||
            restored.ReadDeck() is not [{ Action: DeckAction.File }, { LaunchTargets.Length: 2 }])
            throw new InvalidOperationException("복구 중 원본 또는 정상 버튼이 보존되지 않음");
        Console.WriteLine("PASS 손상된 프로젝트 런처를 시작 검사에서 감지하고 원본을 보존해 복구함");
    }

    public static void ContinueAfterMissingTarget()
    {
        DeckTarget[] targets =
        [
            new(DeckAction.Url, "https://example.com/a"),
            new(DeckAction.File, @"C:\없는 파일.txt"),
            new(DeckAction.Url, "https://example.com/b")
        ];
        var attempts = new List<DeckTarget>();
        var result = ProjectLauncher.Run(targets, target =>
        {
            attempts.Add(target);
            if (target.Action == DeckAction.File) throw new InvalidOperationException("파일을 찾을 수 없습니다.");
        });
        if (!attempts.SequenceEqual(targets) || !result.HasError ||
            !result.Message.Contains("열기 요청 2/3건") || !result.Message.Contains("대상 2 · C:\\없는 파일.txt") ||
            !result.Message.Contains("파일을 찾을 수 없습니다."))
            throw new InvalidOperationException("부분 실패 결과나 대상 실행 순서가 올바르지 않음");
        Console.WriteLine("PASS 중간 대상이 실패해도 등록한 순서대로 한 번씩 요청하고 실패 이유를 알림");
    }

    internal static void SaveWindowsSettingsTargets(string folder)
    {
        var path = Path.Combine(folder, "deck-windows-settings.db");
        string[] pages =
        [
            "ms-settings:", "ms-settings:appsfeatures", "ms-settings:bluetooth", "ms-settings:display",
            "ms-settings:network-wifi", "ms-settings:apps-volume", "ms-settings:windowsupdate-history",
            "ms-settings:privacy-microphone", "MS-SETTINGS:regionlanguage-jpnime"
        ];
        if (pages.Any(page => DeckTarget.Validate(DeckAction.App, page) is not null ||
                DeckTarget.Validate(DeckAction.Url, page) is null) ||
            DeckTarget.Validate(DeckAction.App, "ms-settings:unknown-page") is null ||
            DeckTarget.Validate(DeckAction.App, "ms-settings:bluetooth?test=1") is null)
            throw new InvalidOperationException("Windows 설정 실행 대상 검증 실패");
        if (DeckWindowsSettings.Find("ms-settings:display-advanced")?.Target != "ms-settings:display" ||
            DeckWindowsSettings.Find("ms-settings:easeofaccess-hearingaids") is not { } hearing ||
            hearing.IsAvailableOn(22631) || !hearing.IsAvailableOn(26100) ||
            DeckWindowsSettings.Find("ms-settings:holographic-headset") is not { } mixedReality ||
            !mixedReality.IsAvailableOn(22631) || mixedReality.IsAvailableOn(26100))
            throw new InvalidOperationException("Windows 설정의 별칭 또는 버전 제한 적용 실패");
        using (var store = new CalendarStore(path))
            foreach (var page in pages)
                store.SaveDeckEntry(new(0, page, DeckAction.App, page, "app", "#C8B8FF", false));
        using var reopened = new CalendarStore(path);
        if (!reopened.ReadDeck().Select(entry => entry.Target).SequenceEqual(pages))
            throw new InvalidOperationException("Windows 설정 타일을 다시 읽지 못함");
        Console.WriteLine("PASS Windows 설정 타일 저장·복원, 주소 제한·별칭·지원 버전 확인");
    }

    public static void RestoreOrderedTargets(string folder)
    {
        var file = Path.Combine(folder, "launcher-source.db");
        var backupFile = Path.Combine(folder, "launcher.daybox");
        DeckTarget[] targets =
        [
            new(DeckAction.Folder, Path.GetFullPath(folder)),
            new(DeckAction.App, Path.GetFullPath(Path.Combine(folder, "한글 앱.exe"))),
            new(DeckAction.Url, "https://example.com/project")
        ];
        using (var source = new CalendarStore(file))
        {
            source.SaveDeckEntry(new(0, "기존 버튼", DeckAction.Url, "https://example.com", "link", "#C8B8FF", false));
            source.SaveDeckEntry(new(0, "작업 준비", DeckAction.Project, "", "folder", "#C8B8FF", true, targets));
            source.ExportBackup(backupFile);
        }
        using var reopened = new CalendarStore(file);
        AssertDeck(reopened);
        using var target = new CalendarStore(Path.Combine(folder, "launcher-target.db"));
        using var backup = target.OpenBackup(backupFile);
        target.SaveDeckEntry(new(0, "받는 PC 버튼", DeckAction.Url, "https://example.com/local", "link", "#C8B8FF", false));
        target.RestoreBackup(backup, full: false);
        if (target.ReadDeck() is not [{ Name: "받는 PC 버튼" }])
            throw new InvalidOperationException("일정 가져오기가 받는 PC의 Deck을 바꿈");
        target.RestoreBackup(backup, full: true);
        AssertDeck(target);
        Console.WriteLine("PASS 일정 가져오기에서 받는 PC의 Deck 유지 및 전체 복원에서 원래 대상·순서 복원");

        void AssertDeck(CalendarStore store)
        {
            if (store.ReadDeck() is not [{ Action: DeckAction.Url, Target: "https://example.com", LaunchTargets: null },
                { Action: DeckAction.Project, Favorite: true, LaunchTargets: { } ordered }] || !ordered.SequenceEqual(targets))
                throw new InvalidOperationException("실행 덱 복원 결과가 저장한 구성을 유지하지 못함");
        }
    }
}
