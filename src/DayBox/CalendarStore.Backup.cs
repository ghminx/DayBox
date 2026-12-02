using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal sealed partial class CalendarStore
{
    private const string ScheduleColumns = "id,text,all_day,starts_at,ends_at,show_dday,reminder,repeat_monthly,repeat_until";
    private const string DeckColumns = "id,name,kind,target,icon,color,position,favorite";
    private const string SettingsColumns = "key,value";
    internal const string BackupExtension = ".daybox";
    internal const string ScheduleTransferExtension = ".daybox-schedules";
    private const int ScheduleTransferId = 0x44415953; // DAYS
    private const int ScheduleTransferReminderVersion = 2;
    private const int ScheduleTransferVersion = 3;

    private CalendarStore(SqliteConnection snapshot) => connection = snapshot;

    internal sealed class NewerBackupFormatException(long version)
        : IOException($"DB 형식 {version}을 지원하는 최신 DayBox에서 열어 주세요.");

    internal sealed class BackupPreview : IDisposable
    {
        internal CalendarStore Store { get; }
        public DateTimeOffset CreatedAt { get; }
        public (long Schedules, long Buttons) Counts { get; }
        public bool SchedulesOnly { get; }

        internal BackupPreview(CalendarStore store, DateTimeOffset createdAt, bool schedulesOnly)
        {
            Store = store;
            CreatedAt = createdAt;
            SchedulesOnly = schedulesOnly;
            Counts = store.CountData(schedulesOnly);
        }

        public void Dispose() => Store.Dispose();
    }

    public (long Schedules, long Buttons) DataCounts() => CountData(schedulesOnly: false);

    private (long Schedules, long Buttons) CountData(bool schedulesOnly)
    {
        using var command = connection.CreateCommand();
        command.CommandText = schedulesOnly
            ? "SELECT count(*), 0 FROM schedules"
            : "SELECT (SELECT count(*) FROM schedules), (SELECT count(*) FROM deck_entries)";
        using var reader = command.ExecuteReader();
        reader.Read();
        return (reader.GetInt64(0), reader.GetInt64(1));
    }

    public void ExportBackup(string path) => WriteBackup(path, schedulesOnly: false);

    public void ExportSchedules(string path)
    {
        if (!Path.GetExtension(path).Equals(ScheduleTransferExtension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"일정 파일의 확장자는 {ScheduleTransferExtension}입니다.");
        WriteBackup(path, schedulesOnly: true);
    }

    private void WriteBackup(string path, bool schedulesOnly)
    {
        RejectLiveDatabase(path);
        var temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, $".daybox-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var backup = new CalendarStore(OpenDatabase(temp, SqliteOpenMode.ReadWriteCreate)))
            {
                using var command = backup.connection.CreateCommand();
                if (schedulesOnly)
                {
                    // 빈 DB에서 시작해 다른 테이블과 삭제된 데이터도 전송 파일에서 제외.
                    command.CommandText = $"""
                        {ScheduleSchema}
                        PRAGMA application_id = {ScheduleTransferId};
                        PRAGMA user_version = {ScheduleTransferVersion};
                        """;
                    command.ExecuteNonQuery();
                    using var transaction = backup.connection.BeginTransaction();
                    command.Transaction = transaction;
                    CopyRows(connection, command, "schedules", ScheduleColumns);
                    transaction.Commit();
                    command.Transaction = null;
                }
                else connection.BackupDatabase(backup.connection);
                command.CommandText = """
                    CREATE TABLE backup_info (created_utc TEXT NOT NULL);
                    INSERT INTO backup_info(created_utc) VALUES ($created);
                    """;
                command.Parameters.AddWithValue("$created", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
                command.ExecuteNonQuery();
                backup.VerifyBackup(schedulesOnly);
            }
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public BackupPreview OpenBackup(string path)
    {
        RejectLiveDatabase(path);
        return ReadBackupCore(path, Path.GetExtension(path).Equals(ScheduleTransferExtension, StringComparison.OrdinalIgnoreCase));
    }

    internal static BackupPreview ReadBackup(string path) => ReadBackupCore(path, schedulesOnly: false);

    private static BackupPreview ReadBackupCore(string path, bool schedulesOnly)
    {
        var extension = schedulesOnly ? ScheduleTransferExtension : BackupExtension;
        if (!Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{extension} 파일을 선택하세요.");

        using var input = OpenDatabase(path, SqliteOpenMode.ReadOnly);
        long version;
        using (var identity = input.CreateCommand()) version = VerifyIdentity(identity, schedulesOnly);

        var snapshot = OpenDatabase(":memory:", SqliteOpenMode.Memory);
        try
        {
            input.BackupDatabase(snapshot);
            if (version < (schedulesOnly ? ScheduleTransferVersion : RepeatSchemaVersion))
            {
                using var upgrade = snapshot.CreateCommand();
                if (version < (schedulesOnly ? ScheduleTransferReminderVersion : ReminderSchemaVersion))
                    UpgradeScheduleColumns(upgrade);
                AddRepeatColumns(upgrade);
            }
            var store = new CalendarStore(snapshot);
            var time = store.VerifyBackup(schedulesOnly);
            return new BackupPreview(store, time, schedulesOnly);
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    public string RestoreBackup(BackupPreview preview, bool full)
    {
        if (full) RequireFullBackup(preview);
        var directory = BackupDirectory(connection.DataSource);
        Directory.CreateDirectory(directory);
        var safety = Path.Combine(directory, $"복원전-{DateTime.Now:yyyyMMdd-HHmmssfffffff}.daybox");
        ExportBackup(safety);
        ApplyBackup(preview, full);
        DataSaved?.Invoke(false);
        return safety;
    }

    private void ApplyBackup(BackupPreview preview, bool full)
    {
        using var transaction = connection.BeginTransaction();
        using var target = connection.CreateCommand();
        target.Transaction = transaction;
        ReplaceRows("schedules", ScheduleColumns);
        if (full)
        {
            ReplaceRows("deck_entries", DeckColumns);
            ReplaceRows("settings", SettingsColumns);
        }
        transaction.Commit();

        void ReplaceRows(string table, string columns)
        {
            target.CommandText = $"DELETE FROM {table}";
            target.ExecuteNonQuery();
            CopyRows(preview.Store.connection, target, table, columns);
        }
    }

    private static void RequireFullBackup(BackupPreview preview)
    {
        if (preview.SchedulesOnly) throw new InvalidDataException("일정 전송 파일은 일정 가져오기에서 열어 주세요.");
    }

    private static void CopyRows(SqliteConnection source, SqliteCommand target, string table, string columns)
    {
        using var query = source.CreateCommand();
        query.CommandText = $"SELECT {columns} FROM main.{table}";
        using var rows = query.ExecuteReader();
        var values = new SqliteParameter[rows.FieldCount];
        for (var index = 0; index < values.Length; index++)
            values[index] = target.Parameters.AddWithValue($"$p{index}", DBNull.Value);
        target.CommandText = $"INSERT INTO {table}({columns}) VALUES ({string.Join(',', Array.ConvertAll(values, parameter => parameter.ParameterName))})";
        while (rows.Read())
        {
            for (var index = 0; index < values.Length; index++) values[index].Value = rows.GetValue(index);
            target.ExecuteNonQuery();
        }
        target.Parameters.Clear();
    }

    private static SqliteConnection OpenDatabase(string path, SqliteOpenMode mode)
    {
        var database = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false
        }.ConnectionString);
        try
        {
            database.Open();
            using var command = database.CreateCommand();
            command.CommandText = "PRAGMA trusted_schema=OFF";
            command.ExecuteNonQuery();
            return database;
        }
        catch
        {
            database.Dispose();
            throw;
        }
    }

    private static long VerifyIdentity(SqliteCommand command, bool schedulesOnly)
    {
        command.CommandText = "PRAGMA application_id";
        var expectedId = schedulesOnly ? ScheduleTransferId : ApplicationId;
        if (command.ExecuteScalar() is not long id || id != expectedId)
            throw new InvalidDataException(schedulesOnly ? "DayBox 일정 전송 파일 형식이 아닙니다." : "DayBox 전체 백업 파일 형식이 아닙니다.");
        command.CommandText = "PRAGMA user_version";
        var version = (long)command.ExecuteScalar()!;
        if (schedulesOnly)
        {
            if (version is not (1 or ScheduleTransferReminderVersion or ScheduleTransferVersion))
                throw new InvalidDataException("지원하지 않는 DayBox 일정 파일 형식입니다.");
            return version;
        }
        if (version > SchemaVersion)
            throw new NewerBackupFormatException(version);
        if (version < DeckSchemaVersion)
            throw new InvalidDataException("지원하지 않는 DayBox 백업 형식입니다.");
        return version;
    }

    private DateTimeOffset VerifyBackup(bool schedulesOnly = false)
    {
        using var command = connection.CreateCommand();
        VerifyIdentity(command, schedulesOnly);
        command.CommandText = "PRAGMA integrity_check(1)";
        if (!Equals(command.ExecuteScalar(), "ok")) throw new InvalidDataException("백업 파일이 손상되었습니다.");

        var tables = schedulesOnly ? "'schedules','backup_info'" : "'schedules','deck_entries','settings','backup_info'";
        command.CommandText = $"""
            SELECT count(*) FROM pragma_table_list
            WHERE schema='main' AND type='table' AND name IN ({tables})
            """;
        if (!Equals(command.ExecuteScalar(), schedulesOnly ? 2L : 4L)) throw new InvalidDataException("필수 백업 데이터가 누락되었습니다.");
        command.CommandText = "SELECT created_utc FROM backup_info";
        DateTimeOffset createdAt;
        using (var reader = command.ExecuteReader())
        {
            if (!reader.Read() || reader.IsDBNull(0) ||
                !DateTimeOffset.TryParseExact(reader.GetString(0), "O", CultureInfo.InvariantCulture, DateTimeStyles.None, out createdAt) ||
                reader.Read())
                throw new InvalidDataException("백업 생성 시각을 읽을 수 없습니다.");
        }
        VerifyBackupContents(schedulesOnly);
        return createdAt;
    }

    private void VerifyBackupContents(bool schedulesOnly)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {ScheduleColumns} FROM schedules";
        using (var rows = command.ExecuteReader())
        {
            while (rows.Read())
            {
                if (rows.GetValue(5) is not (long and (0 or 1)) ||
                    rows.GetValue(6) is not (long and >= 0 and <= (long)ScheduleReminder.PreviousDayAtNine))
                    throw new InvalidDataException("백업에 잘못된 일정 표시나 알림 설정이 포함되어 있습니다.");
                if (rows.GetValue(7) is not (long and (0 or 1)) ||
                    !rows.IsDBNull(8) && (rows.GetValue(8) is not string until ||
                        !DateTime.TryParseExact(until, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
                    throw new InvalidDataException("백업에 잘못된 반복 일정 설정이 포함되어 있습니다.");

                var item = ReadSchedule(rows);
                if (string.IsNullOrWhiteSpace(item.Text) || item.End <= item.Start || rows.GetInt64(2) is not (0 or 1) ||
                    (item.AllDay && (item.Start.TimeOfDay != TimeSpan.Zero || item.End.TimeOfDay != TimeSpan.Zero)) ||
                    (item.Reminder != ScheduleReminder.None && item.ReminderAt() is null) || !item.HasValidRepeat)
                    throw new InvalidDataException("백업에 잘못된 일정이 포함되어 있습니다.");
            }
        }

        if (schedulesOnly) return;

        foreach (var entry in ReadDeck())
            if (!Enum.IsDefined(entry.Action) || string.IsNullOrWhiteSpace(entry.Name))
                throw new InvalidDataException("백업에 잘못된 실행 버튼이 포함되어 있습니다.");

        var calendar = ReadOptions();
        if (calendar.Weeks is < 2 or > 8 || calendar.PastWeeks < 0 || calendar.PastWeeks >= calendar.Weeks ||
            calendar.Gap is < 0 or > 10 || calendar.DateSize is < 9 or > 24 || calendar.EventSize is < 9 or > 22 ||
            !Enum.IsDefined(calendar.WeekStart) || string.IsNullOrWhiteSpace(calendar.Font) ||
            !CalendarOptions.IsColor(calendar.DateColor) || !CalendarOptions.IsColor(calendar.EventColor) || !CalendarOptions.IsColor(calendar.CellColor))
            throw new InvalidDataException("백업에 잘못된 화면 설정이 포함되어 있습니다.");
        ReadDeckPreferences();
        ReadHomeWidgets();
        ReadWakeTargets();
        ReadTheme();
        ReadBrightnessShortcuts();
        ReadAppearance();
        ReadPanelConfiguration();
    }

    private void RejectLiveDatabase(string path)
    {
        if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(connection.DataSource), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("사용 중인 DayBox 데이터 파일은 선택할 수 없습니다.");
    }

    internal static bool IsBackupError(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException or SqliteException
        or JsonException or FormatException or InvalidOperationException or ArgumentException or OverflowException;
}
