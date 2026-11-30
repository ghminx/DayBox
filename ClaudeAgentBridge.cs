using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace DayBox;

internal static class ClaudeAgentBridge
{
    public static bool Capture(string directory, JsonElement payload, bool hook, DateTimeOffset now)
    {
        if (hook)
        {
            if (AgentWidgetData.ClaudeEvent(payload, now) is not { } current) return false;
            var file = Path.Combine(directory, current.Id + ".event.json");
            var previous = ReadFile<AgentSession>(file);
            Write(directory, file, current with { CompletedAt = current.CompletedAt ?? previous?.CompletedAt });
        }
        else
        {
            var status = AgentWidgetData.ClaudeStatusLine(payload, now);
            if (status.Sessions is not [var session]) return false;
            var file = Path.Combine(directory, session.Id + ".status.json");
            if (ReadFile<AgentReading>(file) is { Limits.Length: > 0 } previous)
            {
                var retained = previous.Limits
                    .Where(limit => limit.ResetAt > now && status.Limits.All(fresh => fresh.Minutes != limit.Minutes))
                    .Select(limit => limit with { MeasuredAt = limit.MeasuredAt ?? previous.MeasuredAt });
                var limits = status.Limits.Concat(retained).OrderBy(limit => limit.Minutes).ToArray();
                status = status with { Limits = limits, MeasuredAt = limits.Max(limit => limit.MeasuredAt) };
            }
            Write(directory, file, status);
        }
        return true;
    }

    public static AgentReading Read(string directory, DateTimeOffset now)
    {
        var sessions = new Dictionary<string, AgentSession>(StringComparer.OrdinalIgnoreCase);
        AgentReading? latest = null;
        if (Directory.Exists(directory))
        {
            foreach (var file in Recent("*.status.json"))
            {
                if (ReadFile<AgentReading>(file.FullName) is not { Sessions: [var session] } status) continue;
                sessions[session.Id] = session;
                if (status.Limits.Length != 0 && (latest is null || status.MeasuredAt > latest.MeasuredAt)) latest = status;
            }
            foreach (var file in Recent("*.event.json"))
            {
                if (ReadFile<AgentSession>(file.FullName) is not { } observation) continue;
                var current = sessions.GetValueOrDefault(observation.Id, observation);
                sessions[observation.Id] = current with
                {
                    UpdatedAt = observation.UpdatedAt > current.UpdatedAt ? observation.UpdatedAt : current.UpdatedAt,
                    Active = observation.Active && now - observation.UpdatedAt < TimeSpan.FromMinutes(10),
                    CompletedAt = observation.CompletedAt
                };
            }
        }
        var limits = latest?.Limits.Where(limit => limit.ResetAt is null || limit.ResetAt > now).ToArray() ?? [];
        var previousUsage = latest is not null && limits.Any(limit =>
            (limit.MeasuredAt ?? latest.MeasuredAt) < latest.Sessions[0].UpdatedAt);
        return new(limits, sessions.Values.OrderByDescending(session => session.UpdatedAt).ToArray(), latest?.MeasuredAt,
            sessions.Count == 0 ? "상태줄 연결 대기" : limits.Length == 0 ? "사용량 조회 불가" :
            previousUsage ? "이전 사용량 표시 중" : null);

        IEnumerable<FileInfo> Recent(string pattern) => new DirectoryInfo(directory).EnumerateFiles(pattern)
            .OrderByDescending(file => file.LastWriteTimeUtc).Take(32);
    }

    private static T? ReadFile<T>(string path) where T : class
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            return JsonSerializer.Deserialize<T>(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private static void Write<T>(string directory, string path, T value)
    {
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
