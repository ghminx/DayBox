using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal enum ScheduleReminder
{
    None, AtStart, FiveMinutes, TenMinutes, ThirtyMinutes, OneHour, SameDayAtNine, PreviousDayAtNine
}

internal sealed record Schedule(long Id, string Text, bool AllDay, DateTime Start, DateTime End,
    bool ShowDDay = false, ScheduleReminder Reminder = ScheduleReminder.None,
    bool RepeatMonthly = false, DateTime? RepeatUntil = null)
{
    public bool Overlaps(DateTime day) => Start < day.AddDays(1) && End > day;

    internal bool IsValidForStorage =>
        !string.IsNullOrWhiteSpace(Text) && Start < End &&
        (!AllDay || Start.TimeOfDay == TimeSpan.Zero && End.TimeOfDay == TimeSpan.Zero) &&
        (Reminder == ScheduleReminder.None || ReminderAt() is not null) && HasValidRepeat;

    internal bool HasValidRepeat => RepeatUntil is null ||
        RepeatMonthly && RepeatUntil.Value == RepeatUntil.Value.Date && RepeatUntil.Value >= Start.Date;

    internal IEnumerable<Schedule> Occurrences(DateTime from, DateTime until)
    {
        if (!RepeatMonthly)
        {
            if (Start < until && End > from) yield return this;
            yield break;
        }

        var duration = End - Start;
        var overlapStart = from.Ticks >= duration.Ticks ? from - duration : DateTime.MinValue;
        var first = overlapStart > Start ? overlapStart : Start;
        var month = new DateTime(first.Year, first.Month, 1);
        while (month < until && (RepeatUntil is not { } last || month <= last))
        {
            var start = month.AddDays(OccurrenceDay(month) - 1) + Start.TimeOfDay;
            if (start < until && OccurrenceAt(start) is { } occurrence && occurrence.End > from)
                yield return occurrence;
            if (month.Year == 9999 && month.Month == 12) yield break;
            month = month.AddMonths(1);
        }
    }

    internal Schedule? OccurrenceAt(DateTime start)
    {
        if (start == Start) return this;
        if (!RepeatMonthly || start < Start || start.Day != OccurrenceDay(start) || start.TimeOfDay != Start.TimeOfDay ||
            RepeatUntil is { } last && start.Date > last || (DateTime.MaxValue - start) < End - Start)
            return null;
        return this with { Start = start, End = start + (End - Start) };
    }

    internal Schedule? ShiftOccurrence(Schedule occurrence, int days, bool copy)
    {
        if (OccurrenceAt(occurrence.Start) != occurrence) return null;
        try
        {
            var item = copy ? occurrence with { Id = 0, RepeatMonthly = false, RepeatUntil = null } : this;
            var shifted = item with
            {
                Start = item.Start.AddDays(days), End = item.End.AddDays(days),
                RepeatUntil = item.RepeatUntil?.AddDays(days)
            };
            if (item.RepeatUntil is { } last && shifted.RepeatUntil is { } movedLast &&
                item.MonthlyCount(last) != shifted.MonthlyCount(movedLast))
            {
                // 월말 보정으로 회차 수가 달라질 때만 마지막 회차 날짜로 종료일 조정
                shifted = shifted with { RepeatUntil = shifted.Start.Date.AddMonths(item.MonthlyCount(last) - 1) };
            }
            // 월말 보정으로 드롭한 날짜에 회차가 생기지 않는 이동 방지
            return shifted.IsValidForStorage && shifted.OccurrenceAt(occurrence.Start.AddDays(days)) is not null ? shifted : null;
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    private int MonthlyCount(DateTime last)
    {
        var months = (last.Year - Start.Year) * 12 + last.Month - Start.Month;
        return months + (last.Day >= OccurrenceDay(last) ? 1 : 0);
    }

    private int OccurrenceDay(DateTime month) => Math.Min(Start.Day, DateTime.DaysInMonth(month.Year, month.Month));

    internal Schedule? NextOccurrence(DateTime from)
    {
        if (Start >= from) return this;
        if (!RepeatMonthly || RepeatUntil is { } last && last < from.Date) return null;
        var until = (DateTime.MaxValue - from).TotalDays > 92 ? from.AddDays(92) : DateTime.MaxValue;
        return Occurrences(from, until).FirstOrDefault(item => item.Start >= from);
    }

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
    public bool ShowKoreanHolidays { get; init; } = true;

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
    private const int ReminderSchemaVersion = 4;
    private const int RepeatSchemaVersion = 5;
    private const int SchemaVersion = 8;
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss";
    private const string ScheduleSchema = """
        CREATE TABLE schedules (
            id INTEGER PRIMARY KEY,
            text TEXT NOT NULL CHECK (length(trim(text)) > 0),
            all_day INTEGER NOT NULL CHECK (all_day IN (0, 1)),
            starts_at TEXT NOT NULL,
            ends_at TEXT NOT NULL CHECK (ends_at > starts_at),
            show_dday INTEGER NOT NULL DEFAULT 0 CHECK (show_dday IN (0, 1)),
            reminder INTEGER NOT NULL DEFAULT 0 CHECK (reminder BETWEEN 0 AND 7),
            repeat_monthly INTEGER NOT NULL DEFAULT 0 CHECK (repeat_monthly IN (0, 1)),
            repeat_until TEXT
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
        if (!isNew && (id != ApplicationId || version is < 1 or >= SchemaVersion))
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
        if (!isNew)
        {
            if (version < ReminderSchemaVersion) UpgradeScheduleColumns(command);
            if (version < RepeatSchemaVersion) AddRepeatColumns(command);
        }
        command.CommandText = $"PRAGMA user_version = {SchemaVersion}";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public List<Schedule> ReadSchedules(DateTime start, DateTime end)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ScheduleColumns} FROM schedules
            WHERE starts_at < $end AND (ends_at > $start OR repeat_monthly = 1)
            """;
        command.Parameters.AddWithValue("$start", Format(start));
        command.Parameters.AddWithValue("$end", Format(end));
        using var reader = command.ExecuteReader();
        var schedules = new List<Schedule>();
        while (reader.Read())
            schedules.AddRange(ReadSchedule(reader).Occurrences(start, end));
        return schedules.OrderByDescending(item => item.AllDay).ThenBy(item => item.Start).ThenBy(item => item.Id).ToList();
    }

    public Schedule? ReadNextSchedule(DateTime now)
    {
        if (now == DateTime.MaxValue) return null;
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ScheduleColumns} FROM schedules
            WHERE starts_at > $now OR repeat_monthly = 1
            ORDER BY starts_at, id
            """;
        command.Parameters.AddWithValue("$now", Format(now));
        using var reader = command.ExecuteReader();
        Schedule? next = null;
        while (reader.Read())
        {
            var item = ReadSchedule(reader);
            if (next is not null && item.Start > next.Start) break;
            if (item.NextOccurrence(now.AddTicks(1)) is { } upcoming &&
                (next is null || upcoming.Start < next.Start || upcoming.Start == next.Start && upcoming.Id < next.Id))
                next = upcoming;
        }
        return next;
    }

    public List<Schedule> SearchSchedules(string keyword)
    {
        keyword = keyword.Trim();
        if (keyword.Length == 0) return [];
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {ScheduleColumns} FROM schedules
            WHERE instr(lower(text), lower($keyword)) > 0
            """;
        command.Parameters.AddWithValue("$keyword", keyword);
        using var reader = command.ExecuteReader();
        var matches = new List<Schedule>();
        var today = DateTime.Today;
        while (reader.Read())
        {
            var item = ReadSchedule(reader);
            matches.Add(item.RepeatMonthly ? item.NextOccurrence(today) ?? item : item);
        }
        return matches.OrderByDescending(item => item.Start.Date).ThenBy(item => item.Start).ThenBy(item => item.Id).ToList();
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
            WHERE reminder <> 0 AND starts_at < $until
              AND (repeat_monthly = 1 OR (starts_at >= $from AND ends_at > $now))
            """;
        var from = after.Date;
        var until = through.Date.AddDays(2);
        command.Parameters.AddWithValue("$from", Format(from));
        command.Parameters.AddWithValue("$until", Format(until));
        command.Parameters.AddWithValue("$now", Format(through));
        using var reader = command.ExecuteReader();
        var due = new List<Schedule>();
        while (reader.Read())
        {
            foreach (var item in ReadSchedule(reader).Occurrences(from, until))
                if (item.Start >= from && item.End > through && item.ReminderAt() is { } target && target > after && target <= through)
                    due.Add(item);
        }
        return due.OrderBy(item => item.ReminderAt()).ThenBy(item => item.Id).ToList();
    }

    private static Schedule ReadSchedule(SqliteDataReader reader) => new(reader.GetInt64(0), reader.GetString(1), reader.GetBoolean(2),
        Parse(reader.GetString(3)), Parse(reader.GetString(4)), reader.GetBoolean(5), (ScheduleReminder)reader.GetInt32(6),
        reader.GetBoolean(7), reader.IsDBNull(8) ? null : Parse(reader.GetString(8)));

    private static void UpgradeScheduleColumns(SqliteCommand command)
    {
        command.CommandText = """
            ALTER TABLE schedules ADD COLUMN show_dday INTEGER NOT NULL DEFAULT 0 CHECK (show_dday IN (0, 1));
            ALTER TABLE schedules ADD COLUMN reminder INTEGER NOT NULL DEFAULT 0 CHECK (reminder BETWEEN 0 AND 7);
            """;
        command.ExecuteNonQuery();
    }

    private static void AddRepeatColumns(SqliteCommand command)
    {
        command.CommandText = """
            ALTER TABLE schedules ADD COLUMN repeat_monthly INTEGER NOT NULL DEFAULT 0 CHECK (repeat_monthly IN (0, 1));
            ALTER TABLE schedules ADD COLUMN repeat_until TEXT;
            """;
        command.ExecuteNonQuery();
    }

    public void SaveSchedule(Schedule schedule)
    {
        if (!schedule.IsValidForStorage)
            throw new ArgumentException("일정 내용과 시작·종료 시간을 확인하세요.");

        using var command = connection.CreateCommand();
        command.CommandText = schedule.Id == 0
            ? """
                INSERT INTO schedules(text, all_day, starts_at, ends_at, show_dday, reminder, repeat_monthly, repeat_until)
                VALUES ($text, $allDay, $start, $end, $dday, $reminder, $monthly, $repeatUntil)
                """
            : """
                UPDATE schedules SET text=$text, all_day=$allDay, starts_at=$start, ends_at=$end, show_dday=$dday,
                    reminder=$reminder, repeat_monthly=$monthly, repeat_until=$repeatUntil WHERE id=$id
                """;
        if (schedule.Id != 0) command.Parameters.AddWithValue("$id", schedule.Id);
        command.Parameters.AddWithValue("$text", schedule.Text);
        command.Parameters.AddWithValue("$allDay", schedule.AllDay);
        command.Parameters.AddWithValue("$start", Format(schedule.Start));
        command.Parameters.AddWithValue("$end", Format(schedule.End));
        command.Parameters.AddWithValue("$dday", schedule.ShowDDay);
        command.Parameters.AddWithValue("$reminder", (int)schedule.Reminder);
        command.Parameters.AddWithValue("$monthly", schedule.RepeatMonthly);
        command.Parameters.AddWithValue("$repeatUntil", schedule.RepeatUntil is { } last ? Format(last) : DBNull.Value);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("일정을 찾을 수 없습니다.");
        DataSaved?.Invoke(false);
    }

    public void DeleteSchedule(long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM schedules WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("일정을 찾을 수 없습니다.");
        DataSaved?.Invoke(false);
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
        DataSaved?.Invoke(false);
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
            ON CONFLICT(key) DO UPDATE SET value=excluded.value WHERE settings.value <> excluded.value
            """;
        command.Parameters.AddWithValue("$value", JsonSerializer.Serialize(options));
        command.Parameters.AddWithValue("$key", key);
        if (command.ExecuteNonQuery() != 0 && transaction is null) DataSaved?.Invoke(key == "panel-state");
    }

    private static string Format(DateTime timestamp) => timestamp.ToString(DateFormat, CultureInfo.InvariantCulture);
    private static DateTime Parse(string value) => DateTime.ParseExact(value, DateFormat, CultureInfo.InvariantCulture);
    public void Dispose() => connection.Dispose();
}
