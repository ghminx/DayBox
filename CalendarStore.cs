using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal enum ScheduleReminder
{
    None, AtStart, FiveMinutes, TenMinutes, ThirtyMinutes, OneHour, SameDayAtNine, PreviousDayAtNine
}

internal sealed record Schedule(long Id, string Text, bool AllDay, DateTime Start, DateTime End,
    bool ShowDDay = false, ScheduleReminder Reminder = ScheduleReminder.None)
{
    public bool Overlaps(DateTime day) => Start < day.AddDays(1) && End > day;

    internal string? DDay(DateTime today)
    {
        var days = (Start.Date - today.Date).Days;
        return ShowDDay && days > 0 ? $"D-{days}" : null;
    }

    internal DateTime? ReminderAt()
    {
        if (AllDay && Reminder == ScheduleReminder.SameDayAtNine) return Start.Date.AddHours(9);
        if (AllDay && Reminder == ScheduleReminder.PreviousDayAtNine && Start.Date > DateTime.MinValue)
            return Start.Date.AddDays(-1).AddHours(9);
        if (AllDay) return null;

        var minutes = Reminder switch
        {
            ScheduleReminder.AtStart => 0,
            ScheduleReminder.FiveMinutes => 5,
            ScheduleReminder.TenMinutes => 10,
            ScheduleReminder.ThirtyMinutes => 30,
            ScheduleReminder.OneHour => 60,
            _ => -1
        };
        return minutes >= 0 && Start.Ticks >= TimeSpan.FromMinutes(minutes).Ticks ? Start.AddMinutes(-minutes) : null;
    }
}

internal sealed record CalendarOptions
{
    public const string DefaultFont = "NanumSquare";
    public const string DefaultDateColor = "#F8F4FF";
    public const string DefaultEventColor = "#E2D8F8";
    public const string DefaultCellColor = "#2D2743";
    public bool MonthView { get; init; }
    public int Weeks { get; init; } = 5;
    public int PastWeeks { get; init; } = 1;
    public DayOfWeek WeekStart { get; init; } = DayOfWeek.Sunday;
    public int Gap { get; init; } = 4;
    public string Font { get; init; } = DefaultFont;
    public int DateSize { get; init; } = 14;
    public int EventSize { get; init; } = 12;
    public string DateColor { get; init; } = DefaultDateColor;
    public string EventColor { get; init; } = DefaultEventColor;
    public string CellColor { get; init; } = DefaultCellColor;
    public bool HighlightToday { get; init; } = true;
    public bool HighlightWeekend { get; init; } = true;

    internal static bool IsColor(string? value)
    {
        var text = value?.Trim();
        return text is { Length: 7 } && text[0] == '#' &&
            uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);
    }
}

internal sealed partial class CalendarStore : IDisposable
{
    private const int ApplicationId = 0x44415942; // DAYB
    private const int DeckSchemaVersion = 2;
    private const int PreviousSchemaVersion = 3;
    private const int SchemaVersion = 4;
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss";
    private const string ScheduleSchema = """
        CREATE TABLE schedules (
            id INTEGER PRIMARY KEY,
            text TEXT NOT NULL CHECK (length(trim(text)) > 0),
            all_day INTEGER NOT NULL CHECK (all_day IN (0, 1)),
            starts_at TEXT NOT NULL,
            ends_at TEXT NOT NULL CHECK (ends_at > starts_at),
            show_dday INTEGER NOT NULL DEFAULT 0 CHECK (show_dday IN (0, 1)),
            reminder INTEGER NOT NULL DEFAULT 0 CHECK (reminder BETWEEN 0 AND 7)
        );
        CREATE INDEX schedules_starts_at ON schedules(starts_at);
        """;
    private readonly SqliteConnection connection;

    public CalendarStore(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Pooling = false
        }.ConnectionString);
        try
        {
            connection.Open();
            Initialize();
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private void Initialize()
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA application_id";
        var id = (long)command.ExecuteScalar()!;
        command.CommandText = "PRAGMA user_version";
        var version = (long)command.ExecuteScalar()!;
        if (id == ApplicationId && version == SchemaVersion) return;
        if (id == ApplicationId && version > SchemaVersion)
            throw new InvalidDataException($"DB 형식 {version}을 지원하는 최신 DayBox에서 열어 주세요.");

        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE name NOT GLOB 'sqlite_*'";
        var isNew = id == 0 && version == 0 && (long)command.ExecuteScalar()! == 0;
        if (!isNew && (id != ApplicationId || version is not (1 or DeckSchemaVersion or PreviousSchemaVersion)))
            throw new InvalidDataException("현재 DayBox에서 사용할 수 없는 데이터베이스입니다.");

        if (!isNew)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(connection.DataSource))!;
            var upgradeVersion = version == 1 ? DeckSchemaVersion : SchemaVersion;
            var path = Path.Combine(directory, $"daybox-before-v{upgradeVersion}-{DateTime.UtcNow:yyyyMMdd-HHmmssfffffff}.db");
            using var snapshot = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ConnectionString);
            snapshot.Open();
            connection.BackupDatabase(snapshot);
        }

        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        if (isNew)
        {
            command.CommandText = $"""
            {ScheduleSchema}
            CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
            PRAGMA application_id = {ApplicationId};
            """;
            command.ExecuteNonQuery();
        }
        if (version < DeckSchemaVersion)
        {
            command.CommandText = """
            CREATE TABLE deck_entries (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                kind INTEGER NOT NULL,
                target TEXT NOT NULL,
                icon TEXT NOT NULL,
                color TEXT NOT NULL,
                position INTEGER NOT NULL,
                favorite INTEGER NOT NULL CHECK (favorite IN (0, 1))
            );
            """;
            command.ExecuteNonQuery();
        }
        if (!isNew) UpgradeScheduleColumns(command);
        command.CommandText = $"PRAGMA user_version = {SchemaVersion}";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public List<Schedule> ReadSchedules(DateTime start, DateTime end)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ScheduleColumns} FROM schedules
            WHERE starts_at < $end AND ends_at > $start
            ORDER BY all_day DESC, starts_at, id
            """;
        command.Parameters.AddWithValue("$start", Format(start));
        command.Parameters.AddWithValue("$end", Format(end));
        using var reader = command.ExecuteReader();
        var schedules = new List<Schedule>();
        while (reader.Read())
            schedules.Add(ReadSchedule(reader));
        return schedules;
    }

    public Schedule? ReadNextSchedule(DateTime now)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ScheduleColumns} FROM schedules
            WHERE starts_at > $now ORDER BY starts_at, id LIMIT 1
            """;
        command.Parameters.AddWithValue("$now", Format(now));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadSchedule(reader) : null;
    }

    public List<Schedule> SearchSchedules(string keyword)
    {
        keyword = keyword.Trim();
        if (keyword.Length == 0) return [];
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ScheduleColumns} FROM schedules
            WHERE instr(lower(text), lower($keyword)) > 0
            ORDER BY substr(starts_at, 1, 10) DESC, starts_at, id
            """;
        command.Parameters.AddWithValue("$keyword", keyword);
        using var reader = command.ExecuteReader();
        var matches = new List<Schedule>();
        while (reader.Read()) matches.Add(ReadSchedule(reader));
        return matches;
    }

    internal Schedule? FindSchedule(long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {ScheduleColumns} FROM schedules WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadSchedule(reader) : null;
    }

    internal List<Schedule> ReadReminders(DateTime after, DateTime through)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ScheduleColumns} FROM schedules
            WHERE reminder <> 0 AND starts_at >= $from AND starts_at < $until AND ends_at > $now
            ORDER BY starts_at, id
            """;
        command.Parameters.AddWithValue("$from", Format(after.Date));
        command.Parameters.AddWithValue("$until", Format(through.Date.AddDays(2)));
        command.Parameters.AddWithValue("$now", Format(through));
        using var reader = command.ExecuteReader();
        var due = new List<Schedule>();
        while (reader.Read())
        {
            var item = ReadSchedule(reader);
            if (item.ReminderAt() is { } target && target > after && target <= through) due.Add(item);
        }
        return due;
    }

    private static Schedule ReadSchedule(SqliteDataReader reader) => new(reader.GetInt64(0), reader.GetString(1), reader.GetBoolean(2),
        Parse(reader.GetString(3)), Parse(reader.GetString(4)), reader.GetBoolean(5), (ScheduleReminder)reader.GetInt32(6));

    private static void UpgradeScheduleColumns(SqliteCommand command)
    {
        command.CommandText = """
            ALTER TABLE schedules ADD COLUMN show_dday INTEGER NOT NULL DEFAULT 0 CHECK (show_dday IN (0, 1));
            ALTER TABLE schedules ADD COLUMN reminder INTEGER NOT NULL DEFAULT 0 CHECK (reminder BETWEEN 0 AND 7);
            """;
        command.ExecuteNonQuery();
    }

    public void SaveSchedule(Schedule schedule)
    {
        if (string.IsNullOrWhiteSpace(schedule.Text) || schedule.Start >= schedule.End ||
            (schedule.AllDay && (schedule.Start.TimeOfDay != TimeSpan.Zero || schedule.End.TimeOfDay != TimeSpan.Zero)) ||
            (schedule.Reminder != ScheduleReminder.None && schedule.ReminderAt() is null))
            throw new ArgumentException("일정 내용과 시작·종료 시간을 확인하세요.");

        using var command = connection.CreateCommand();
        command.CommandText = schedule.Id == 0
            ? "INSERT INTO schedules(text, all_day, starts_at, ends_at, show_dday, reminder) VALUES ($text, $allDay, $start, $end, $dday, $reminder)"
            : "UPDATE schedules SET text=$text, all_day=$allDay, starts_at=$start, ends_at=$end, show_dday=$dday, reminder=$reminder WHERE id=$id";
        if (schedule.Id != 0) command.Parameters.AddWithValue("$id", schedule.Id);
        command.Parameters.AddWithValue("$text", schedule.Text);
        command.Parameters.AddWithValue("$allDay", schedule.AllDay);
        command.Parameters.AddWithValue("$start", Format(schedule.Start));
        command.Parameters.AddWithValue("$end", Format(schedule.End));
        command.Parameters.AddWithValue("$dday", schedule.ShowDDay);
        command.Parameters.AddWithValue("$reminder", (int)schedule.Reminder);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("일정을 찾을 수 없습니다.");
    }

    public void DeleteSchedule(long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM schedules WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("일정을 찾을 수 없습니다.");
    }

    public CalendarOptions ReadOptions()
    {
        var options = ReadSetting("calendar", new CalendarOptions());
        return options.Font == "Paperlogy" ? options with { Font = CalendarOptions.DefaultFont } : options;
    }
    public void SaveOptions(CalendarOptions options) => SaveSetting("calendar", options);

    public void SaveCalendarAppearance(CalendarOptions options, PanelAppearance appearance)
    {
        using var transaction = connection.BeginTransaction();
        SaveSetting("calendar", options, transaction);
        SaveSetting("panel-appearance", appearance, transaction);
        transaction.Commit();
    }

    private T ReadSetting<T>(string key, T fallback) where T : class
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM settings WHERE key=$key";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() is string json
            ? JsonSerializer.Deserialize<T>(json) ?? throw new InvalidDataException("DayBox 설정을 읽을 수 없습니다.")
            : fallback;
    }

    private void SaveSetting<T>(string key, T options, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO settings(key, value) VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value=excluded.value
            """;
        command.Parameters.AddWithValue("$value", JsonSerializer.Serialize(options));
        command.Parameters.AddWithValue("$key", key);
        command.ExecuteNonQuery();
    }

    private static string Format(DateTime timestamp) => timestamp.ToString(DateFormat, CultureInfo.InvariantCulture);
    private static DateTime Parse(string value) => DateTime.ParseExact(value, DateFormat, CultureInfo.InvariantCulture);
    public void Dispose() => connection.Dispose();
}
