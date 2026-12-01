using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal sealed partial class CalendarStore
{
    private const string AutomaticPrefix = "자동-";
    private const string AutomaticDateFormat = "yyyy-MM-dd";
    private (DateOnly Day, long Changes)? lastBackupCheck;
    private DateOnly? lastSuccessfulDay;

    public string AutomaticBackupStatus { get; private set; } = "자동 백업을 확인하는 중입니다.";
    internal string LocalBackupDirectory => BackupDirectory(connection.DataSource);

    private static string BackupDirectory(string database) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(database))!, "Backups");

    public void CheckAutomaticBackup(DateTime localTime)
    {
        try
        {
            var day = DateOnly.FromDateTime(localTime);
            if (lastSuccessfulDay == day) return;
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT total_changes()";
            var changes = (long)command.ExecuteScalar()!;
            if (lastBackupCheck == (day, changes)) return;

            var directory = Path.Combine(BackupDirectory(connection.DataSource), "Automatic");
            var backups = Directory.Exists(directory)
                ? Directory.EnumerateFiles(directory, $"{AutomaticPrefix}*.daybox")
                    .Where(file => TryAutomaticDay(file, out _))
                    .OrderByDescending(file => file, StringComparer.Ordinal)
                    .ToArray()
                : [];
            var today = Path.Combine(directory, $"{AutomaticPrefix}{day.ToString(AutomaticDateFormat, CultureInfo.InvariantCulture)}.daybox");
            if (File.Exists(today))
            {
                using var snapshot = new CalendarStore(OpenDatabase(today, SqliteOpenMode.ReadOnly));
                snapshot.VerifyBackup();
                foreach (var old in backups.Skip(7)) File.Delete(old);
                AutomaticBackupStatus = $"최근 자동 백업  {Path.GetFileName(today)}";
                lastSuccessfulDay = day;
            }
            else
            {
                var latest = backups.FirstOrDefault();
                if (latest is null ? HasSavedData() : HasChangedSince(latest))
                {
                    Directory.CreateDirectory(directory);
                    ExportBackup(today);
                    foreach (var old in backups.Skip(6)) File.Delete(old);
                    AutomaticBackupStatus = $"최근 자동 백업  {Path.GetFileName(today)}";
                    lastSuccessfulDay = day;
                }
                else
                {
                    AutomaticBackupStatus = latest is null ? "저장된 변경이 생기면 자동 백업합니다."
                        : $"최근 자동 백업  {Path.GetFileName(latest)}";
                }
            }
            lastBackupCheck = (day, changes);
        }
        catch (Exception ex) when (IsBackupError(ex))
        {
            AutomaticBackupStatus = $"자동 백업 오류  {ex.Message}";
        }
    }

    private bool HasSavedData()
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(SELECT 1 FROM schedules)
                OR EXISTS(SELECT 1 FROM deck_entries)
                OR EXISTS(SELECT 1 FROM settings)
            """;
        return Equals(command.ExecuteScalar(), 1L);
    }

    private bool HasChangedSince(string backup)
    {
        using var prior = new CalendarStore(OpenDatabase(backup, SqliteOpenMode.ReadOnly));
        try { prior.VerifyBackup(); }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or FormatException or
                                   SqliteException { SqliteErrorCode: 11 or 26 }) { return true; }
        return !SameRows($"SELECT {ScheduleColumns} FROM schedules ORDER BY id")
            || !SameRows($"SELECT {DeckColumns} FROM deck_entries ORDER BY id")
            || !SameRows($"SELECT {SettingsColumns} FROM settings ORDER BY key");

        bool SameRows(string sql)
        {
            using var currentCommand = connection.CreateCommand();
            using var priorCommand = prior.connection.CreateCommand();
            currentCommand.CommandText = priorCommand.CommandText = sql;
            using var current = currentCommand.ExecuteReader();
            using var previous = priorCommand.ExecuteReader();
            while (current.Read())
            {
                if (!previous.Read()) return false;
                for (var index = 0; index < current.FieldCount; index++)
                    if (!Equals(current.GetValue(index), previous.GetValue(index))) return false;
            }
            return !previous.Read();
        }
    }

    private static bool TryAutomaticDay(string path, out DateOnly day) => DateOnly.TryParseExact(
        Path.GetFileNameWithoutExtension(path).AsSpan(AutomaticPrefix.Length),
        AutomaticDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out day);
}
