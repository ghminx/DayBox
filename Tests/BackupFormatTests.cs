using DayBox;
using Microsoft.Data.Sqlite;

internal static class BackupFormatTests
{
    public static void UpgradeV2AndReadItsBackup(string folder)
    {
        var profile = Directory.CreateDirectory(Path.Combine(folder, "backup-versions")).FullName;
        var path = Path.Combine(profile, "daybox.db");
        var oldBackup = Path.Combine(profile, "legacy.daybox");
        var newBackup = Path.Combine(profile, "current.daybox");
        using (var original = new CalendarStore(path))
        {
            original.SaveDeckEntry(new(0, "기존 버튼", DeckAction.Url, "https://example.com/", "link", "#C8B8FF", true));
            original.SaveHomeWidgets([new(HomeWidgetKind.Clock)]);
            original.ExportBackup(oldBackup);
        }
        Stamp(path, 2);
        Stamp(oldBackup, 2);
        using var store = new CalendarStore(path);
        var preserved = Directory.EnumerateFiles(profile, "daybox-before-v3-*.db").SingleOrDefault();
        if (preserved is null || Version(preserved) != 2 ||
            ReadValue(preserved, "SELECT name FROM deck_entries") is not "기존 버튼" ||
            !Equals(ReadValue(preserved, "SELECT value FROM settings WHERE key='home-widgets'"),
                ReadValue(oldBackup, "SELECT value FROM settings WHERE key='home-widgets'")))
            throw new InvalidOperationException("v2 운영 DB의 변경 전 보존본이 누락되거나 달라짐");
        using var backup = store.OpenBackup(oldBackup);
        store.RestoreBackup(backup, full: true);
        store.ExportBackup(newBackup);
        if (Version(path) != 3 || Version(newBackup) != 3 || Version(oldBackup) != 2 ||
            store.ReadDeck() is not [{ Name: "기존 버튼", Favorite: true }] || store.ReadHomeWidgets() is not [{ Kind: HomeWidgetKind.Clock }])
            throw new InvalidOperationException("이전 백업의 데이터나 새 형식 번호가 올바르지 않음");
        Console.WriteLine("PASS v2 운영 DB를 보존한 뒤 이전하고 v2 백업을 복원해 v3로 내보냄");

        Stamp(newBackup, 4);
        try { using var unsupported = store.OpenBackup(newBackup); }
        catch (InvalidDataException ex) when (ex.Message.Contains("최신 DayBox", StringComparison.Ordinal))
        {
            Console.WriteLine("PASS 더 최신 백업은 손상 파일과 구분해 업데이트를 안내함");
            return;
        }
        throw new InvalidOperationException("지원하지 않는 백업 형식에 업데이트 안내가 누락됨");
    }

    public static void UpgradeV1WithoutLosingSchedules(string folder)
    {
        var profile = Directory.CreateDirectory(Path.Combine(folder, "legacy-calendar")).FullName;
        var path = Path.Combine(profile, "daybox.db");
        var day = new DateTime(2026, 11, 30);
        using (var original = new CalendarStore(path))
            original.SaveSchedule(new(0, "기존 일정", true, day, day.AddDays(1)));
        ReadValue(path, "DROP TABLE deck_entries; PRAGMA user_version = 1");

        using var store = new CalendarStore(path);
        var preserved = Directory.EnumerateFiles(profile, "daybox-before-v2-*.db").Single();
        if (Version(preserved) != 1 || ReadValue(preserved, "SELECT text FROM schedules") is not "기존 일정" ||
            Version(path) != 3 || store.ReadDeck().Count != 0 || store.ReadSchedules(day, day.AddDays(1)) is not [{ Text: "기존 일정" }])
            throw new InvalidOperationException("v1 달력 이전에서 원본이나 기존 일정이 누락됨");
        Console.WriteLine("PASS v1 운영 DB의 원본과 일정을 보존하고 실행 덱 테이블을 생성함");
    }

    private static long Version(string path) => (long)ReadValue(path, "PRAGMA user_version")!;

    private static void Stamp(string path, int version) => ReadValue(path, $"PRAGMA user_version = {version}");

    private static object? ReadValue(string path, string sql)
    {
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
