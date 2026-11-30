using DayBox;
using Microsoft.Data.Sqlite;

internal static class ProjectLauncherTests
{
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
        foreach (var full in new[] { false, true })
        {
            target.RestoreBackup(backup, full);
            AssertDeck(target);
        }
        Console.WriteLine("PASS 단일 버튼과 프로젝트 런처의 대상·순서를 재실행, PC 가져오기, 전체 복원 후 유지함");

        void AssertDeck(CalendarStore store)
        {
            if (store.ReadDeck() is not [{ Action: DeckAction.Url, Target: "https://example.com", LaunchTargets: null },
                { Action: DeckAction.Project, Favorite: true, LaunchTargets: { } ordered }] || !ordered.SequenceEqual(targets))
                throw new InvalidOperationException("실행 덱 복원 결과가 저장한 구성을 유지하지 못함");
        }
    }
}
