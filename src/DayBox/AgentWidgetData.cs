using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace DayBox;

internal sealed record AgentLimit(int Minutes, double Used, DateTimeOffset? ResetAt, DateTimeOffset? MeasuredAt = null);
internal sealed record AgentSession(string Id, string Title, string Folder, DateTimeOffset UpdatedAt, bool Active, DateTimeOffset? CompletedAt = null);
internal sealed record AgentReading(AgentLimit[] Limits, AgentSession[] Sessions, DateTimeOffset? MeasuredAt, string? Notice = null)
{
    public string? Credits { get; init; }
}

internal static class AgentWidgetData
{
    public static AgentLimit[] CodexLimits(JsonElement payload, DateTimeOffset now)
    {
        var windows = Get(Get(payload, "rateLimitsByLimitId"), "codex");
        if (windows.ValueKind != JsonValueKind.Object) windows = Get(payload, "rateLimits");
        return new[] { Get(windows, "primary"), Get(windows, "secondary") }
            .Select(window => ReadLimit(window, (int)(Integer(window, "windowDurationMins") ?? 0), "usedPercent", "resetsAt", now))
            .OfType<AgentLimit>().DistinctBy(limit => limit.Minutes).ToArray();
    }

    public static string? CodexCredits(JsonElement payload)
    {
        var bucket = Get(Get(payload, "rateLimitsByLimitId"), "codex");
        if (bucket.ValueKind != JsonValueKind.Object) bucket = Get(payload, "rateLimits");
        var balance = Text(Get(bucket, "credits"), "balance");
        return decimal.TryParse(balance, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var amount)
            ? decimal.Round(amount, 0, MidpointRounding.AwayFromZero).ToString("#,##0", System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    public static AgentSession[] CodexSessions(JsonElement payload) => Items(payload, "data").Select(thread =>
        Session(thread, "id", "name", Time(thread, "updatedAt"), Text(Get(thread, "status"), "type") == "active"))
        .OfType<AgentSession>().OrderByDescending(session => session.UpdatedAt).ToArray();

    public static DateTimeOffset? CodexCompleted(JsonElement payload) => Items(payload, "data")
        .Where(turn => Text(turn, "status") == "completed").Select(turn => Time(turn, "completedAt")).Max();

    public static AgentReading ClaudeStatusLine(JsonElement payload, DateTimeOffset now)
    {
        var windows = Get(payload, "rate_limits");
        var session = Session(payload, "session_id", "session_name", now, false);
        var limits = new[] { ReadLimit(Get(windows, "five_hour"), 300, "used_percentage", "resets_at", now),
            ReadLimit(Get(windows, "seven_day"), 10080, "used_percentage", "resets_at", now) }.OfType<AgentLimit>().ToArray();
        return new(limits, session is null ? [] : [session], now);
    }

    public static AgentSession? ClaudeEvent(JsonElement payload, DateTimeOffset now)
    {
        var name = Text(payload, "hook_event_name");
        var session = Session(payload, "session_id", "session_name", now, name == "UserPromptSubmit");
        return session is not null && name is "UserPromptSubmit" or "Stop" or "StopFailure" or "SessionEnd"
            ? session with { CompletedAt = name == "Stop" ? now : null } : null;
    }

    private static AgentSession? Session(JsonElement data, string idField, string nameField, DateTimeOffset? updated, bool active)
    {
        if (!Guid.TryParse(Text(data, idField), out var id) || updated is null) return null;
        var folder = Text(data, "cwd") ?? Text(Get(data, "workspace"), "current_dir") ?? "";
        var name = Text(data, nameField);
        if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileName(folder.TrimEnd('/', '\\').Replace('\\', '/'));
        return new(id.ToString(), string.IsNullOrWhiteSpace(name) ? "이름 없는 세션" : name, folder, updated.Value, active);
    }

    private static AgentLimit? ReadLimit(JsonElement window, int minutes, string percent, string reset, DateTimeOffset now)
    {
        var value = Get(window, percent);
        var resetAt = Time(window, reset);
        if (minutes <= 0 || value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var used) || !double.IsFinite(used) ||
            used < 0 || resetAt <= now) return null;
        return new(minutes, Math.Min(100, used), resetAt, now);
    }

    private static DateTimeOffset? Time(JsonElement value, string name) => Integer(value, name) is { } time && time is >= 0 and <= 253402300799
        ? DateTimeOffset.FromUnixTimeSeconds(time) : null;

    private static long? Integer(JsonElement value, string name) => Get(value, name) is { ValueKind: JsonValueKind.Number } field &&
        field.TryGetInt64(out var number) ? number : null;

    public static string? Text(JsonElement value, string name) => Get(value, name) is { ValueKind: JsonValueKind.String } field
        ? field.GetString() : null;

    public static JsonElement Get(JsonElement value, string name) => value.ValueKind == JsonValueKind.Object &&
        value.TryGetProperty(name, out var field) ? field : default;

    private static JsonElement[] Items(JsonElement value, string name) => Get(value, name) is { ValueKind: JsonValueKind.Array } field
        ? field.EnumerateArray().ToArray() : [];
}
