using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal sealed partial class CalendarStore
{
    public static bool CheckStartupDatabase(string path)
    {
        if (!File.Exists(path)) return true;
        if (new FileInfo(path).Length == 0) return false;

        try { return ProbeDatabase(path, SqliteOpenMode.ReadOnly); }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 8)
        {
            // 읽기 전용 연결에서 롤백 저널을 처리하지 못할 때 SQLite의 정상 복구 허용
            return ProbeDatabase(path, SqliteOpenMode.ReadWrite);
        }
    }

    private static bool ProbeDatabase(string path, SqliteOpenMode mode)
    {
        try
        {
            using var store = new CalendarStore(OpenDatabase(path, mode));
            using var command = store.connection.CreateCommand();
            command.CommandText = "PRAGMA quick_check(1)";
            if (!Equals(command.ExecuteScalar(), "ok")) return false;

            command.CommandText = "PRAGMA application_id";
            if (!Equals(command.ExecuteScalar(), (long)ApplicationId)) return true;
            command.CommandText = "PRAGMA user_version";
            if (command.ExecuteScalar() is not (long and >= DeckSchemaVersion and <= SchemaVersion)) return true;
            command.CommandText = """
                SELECT count(*) FROM pragma_table_list
                WHERE schema='main' AND type='table' AND name IN ('schedules','settings','deck_entries')
                """;
            if (!Equals(command.ExecuteScalar(), 3L)) return false;
            store.ValidateStartupSettings();
            store.ReadDeck();
            return true;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 11 or 26) { return false; }
        catch (Exception ex) when (ex is InvalidDataException or JsonException) { return false; }
    }

    private void ValidateStartupSettings()
    {
        ReadAppearance();
        ReadPanelConfiguration();
        ReadHomeWidgets();
        ReadWakeTargets();
        ReadDeckPreferences();
        ReadUpdatePreference();
    }

    public static string RecoverDatabase(string original, BackupPreview preview)
    {
        RequireFullBackup(preview);
        var directory = Path.GetDirectoryName(Path.GetFullPath(original))!;
        var preserved = Path.Combine(BackupDirectory(original), $"복구전-{DateTime.Now:yyyyMMdd-HHmmssfffffff}");
        var temporary = Path.Combine(directory, $"복구-{Guid.NewGuid():N}.db");
        var movedLogs = new List<(string Original, string Preserved)>();
        try
        {
            using (var replacement = new CalendarStore(temporary))
                replacement.ApplyBackup(preview, full: true);
            if (!CheckStartupDatabase(temporary)) throw new InvalidDataException("복구용 DB 검증에 실패했습니다.");

            Directory.CreateDirectory(preserved);
            var originalCopy = Path.Combine(preserved, Path.GetFileName(original));
            File.Copy(original, originalCopy);
            foreach (var suffix in new[] { "-wal", "-shm", "-journal" })
            {
                var log = original + suffix;
                if (!File.Exists(log)) continue;
                var preservedLog = originalCopy + suffix;
                File.Move(log, preservedLog);
                movedLogs.Add((log, preservedLog));
            }
            File.Replace(temporary, original, null);
            return preserved;
        }
        catch
        {
            foreach (var (log, saved) in movedLogs)
                if (!File.Exists(log)) File.Copy(saved, log);
            throw;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
