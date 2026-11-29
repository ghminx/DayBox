using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace DayBox;

internal enum DeckAction { App, File, Folder, Url, Volume, Mute, Media }

internal sealed record DeckEntry(long Id, string Name, DeckAction Action, string Target, string Icon, string Color, bool Favorite);

internal sealed record DeckPreferences(int Columns = 4);

internal sealed partial class CalendarStore
{
    public DeckPreferences ReadDeckPreferences() => ReadSetting("deck", new DeckPreferences());
    public void SaveDeckPreferences(DeckPreferences value) => SaveSetting("deck", value);

    public List<DeckEntry> ReadDeck()
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,name,kind,target,icon,color,favorite FROM deck_entries ORDER BY position,id";
        using var reader = command.ExecuteReader();
        var entries = new List<DeckEntry>();
        while (reader.Read())
            entries.Add(new DeckEntry(reader.GetInt64(0), reader.GetString(1), (DeckAction)reader.GetInt32(2),
                reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetBoolean(6)));
        return entries;
    }

    public void SaveDeckEntry(DeckEntry entry)
    {
        using var command = connection.CreateCommand();
        command.CommandText = entry.Id == 0 ? """
            INSERT INTO deck_entries(name,kind,target,icon,color,favorite,position)
            VALUES ($name,$kind,$target,$icon,$color,$favorite,(SELECT coalesce(max(position),-1)+1 FROM deck_entries))
            """ : """
            UPDATE deck_entries SET name=$name,kind=$kind,target=$target,icon=$icon,color=$color,favorite=$favorite
            WHERE id=$id
            """;
        if (entry.Id != 0) command.Parameters.AddWithValue("$id", entry.Id);
        command.Parameters.AddWithValue("$name", entry.Name);
        command.Parameters.AddWithValue("$kind", (int)entry.Action);
        command.Parameters.AddWithValue("$target", entry.Target);
        command.Parameters.AddWithValue("$icon", entry.Icon);
        command.Parameters.AddWithValue("$color", entry.Color);
        command.Parameters.AddWithValue("$favorite", entry.Favorite);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("이 실행 버튼을 찾을 수 없습니다.");
    }

    public void DeleteDeckEntry(long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM deck_entries WHERE id=$id";
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("이 실행 버튼을 찾을 수 없습니다.");
    }

    public void SwapDeckEntries(long first, long second)
    {
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = "SELECT position FROM deck_entries WHERE id=$id";
        var parameter = command.Parameters.AddWithValue("$id", first);
        var firstPosition = command.ExecuteScalar();
        parameter.Value = second;
        var secondPosition = command.ExecuteScalar();
        if (firstPosition is not long a || secondPosition is not long b) throw new InvalidOperationException("이 실행 버튼을 찾을 수 없습니다.");
        command.Parameters.Clear();
        command.CommandText = "UPDATE deck_entries SET position=IIF(id=$first,$b,$a) WHERE id IN ($first,$second)";
        command.Parameters.AddWithValue("$first", first);
        command.Parameters.AddWithValue("$second", second);
        command.Parameters.AddWithValue("$a", a);
        command.Parameters.AddWithValue("$b", b);
        if (command.ExecuteNonQuery() != 2) throw new InvalidOperationException("실행 버튼 순서를 저장하지 못했습니다.");
        transaction.Commit();
    }
}
