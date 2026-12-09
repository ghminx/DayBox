using System.Text.Json;
using DayBox;

internal static class AgentWidgetTests
{
    public static void ReadCodexQuotaAndSession()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1800000000);
        using var quota = JsonDocument.Parse("""
            {"rateLimitsByLimitId":{"codex":{"primary":{"usedPercent":72,"windowDurationMins":10080,"resetsAt":1800000600},
            "secondary":{"usedPercent":30,"windowDurationMins":300,"resetsAt":1799999999}}}}
            """);
        var limits = AgentWidgetData.CodexLimits(quota.RootElement, now);
        using var credits = JsonDocument.Parse("""{"rateLimitsByLimitId":{"codex":{"credits":{"balance":"2200.5"}}}}""");
        using var zero = JsonDocument.Parse("""{"rateLimits":{"credits":{"balance":"0"}}}""");
        Check(AgentWidgetData.CodexCredits(credits.RootElement) == "2,201" &&
              AgentWidgetData.CodexCredits(zero.RootElement) == "0" &&
              AgentWidgetData.CodexCredits(quota.RootElement) is null, "Codex 크레딧 잔액과 누락 구분");
        Check(limits is [{ Minutes: 10080, Used: 72 }], "Codex 주간 한도를 실제 기간으로 골라 만료된 값과 구분함");

        using var pro = JsonDocument.Parse("""
            {"rateLimitsByLimitId":{"codex":{"planType":"pro","primary":{"usedPercent":15,"windowDurationMins":10080},
            "secondary":null}},"rateLimits":{"secondary":{"usedPercent":80,"windowDurationMins":300}}}
            """);
        using var twoWindows = JsonDocument.Parse("""
            {"rateLimits":{"primary":{"usedPercent":0,"windowDurationMins":300},
            "secondary":{"usedPercent":15,"windowDurationMins":10080}}}
            """);
        Check(AgentWidgetData.CodexLimits(pro.RootElement, now) is [{ Minutes: 10080, Used: 15 }] &&
              AgentWidgetData.CodexLimits(twoWindows.RootElement, now) is [{ Minutes: 300, Used: 0 }, { Minutes: 10080, Used: 15 }],
            "Codex가 제공한 한도만 표시하며 유효한 0% 사용량 유지");

        using var threads = JsonDocument.Parse("""
            {"data":[{"id":"620afcb1-e37d-4216-8f4e-7ae5ef14a64c","cwd":"C:\\WIP\\DayBox","preview":"대화 본문",
            "updatedAt":1800000000,"status":{"type":"idle"}}]}
            """);
        var session = AgentWidgetData.CodexSessions(threads.RootElement).Single();
        Check(session.Title == "DayBox" && !session.Active && session.CompletedAt is null,
            "세션 제목은 프로젝트명으로 대체하고 유휴 상태를 완료로 계산하지 않음");
        using var turns = JsonDocument.Parse("""
            {"data":[{"status":"failed","completedAt":1800000040},{"status":"interrupted","completedAt":1800000030},
            {"status":"completed","completedAt":1800000020}]}
            """);
        Check(AgentWidgetData.CodexCompleted(turns.RootElement) == now.AddSeconds(20),
            "실패·취소 응답을 최근 정상 완료로 계산하지 않음");
    }

    public static void ObserveClaudeAndRestoreSizes(string folder)
    {
        var path = Path.Combine(folder, "agent-observations");
        const string id = "620afcb1-e37d-4216-8f4e-7ae5ef14a64c";
        var now = DateTimeOffset.FromUnixTimeSeconds(1800000000);
        using var status = JsonDocument.Parse("""
            {"session_id":"620afcb1-e37d-4216-8f4e-7ae5ef14a64c","cwd":"C:\\WIP\\DayBox","prompt":"저장 금지",
            "rate_limits":{"five_hour":{"used_percentage":32.5,"resets_at":1800000400}}}
            """);
        Check(ClaudeAgentBridge.Capture(path, status.RootElement, false, now) &&
              ClaudeAgentBridge.Read(path, now).Limits is [{ Minutes: 300, Used: 32.5 }] &&
              !File.ReadAllText(Path.Combine(path, id + ".status.json")).Contains("\"prompt\"", StringComparison.Ordinal),
            "Claude 상태줄은 허용된 사용량·메타데이터만 저장함");
        using var missingQuota = JsonDocument.Parse(JsonSerializer.Serialize(new { session_id = id }));
        ClaudeAgentBridge.Capture(path, missingQuota.RootElement, false, now.AddSeconds(1));
        Check(ClaudeAgentBridge.Read(path, now.AddSeconds(1)) is { Limits: [{ Used: 32.5 }], Notice: "이전 사용량 표시 중" } &&
              ClaudeAgentBridge.Read(path, now.AddSeconds(401)).Limits.Length == 0,
            "Claude 사용량이 누락되면 만료 전까지만 이전 값을 구분해 표시함");
        Observe("UserPromptSubmit", now);
        Check(ClaudeAgentBridge.Read(path, now.AddMinutes(1)).Sessions.Single().Active &&
              !ClaudeAgentBridge.Read(path, now.AddMinutes(11)).Sessions.Single().Active,
            "오래된 진행 중 상태와 만료된 한도를 구분함");
        Observe("StopFailure", now.AddMinutes(1));
        Check(ClaudeAgentBridge.Read(path, now.AddMinutes(2)).Sessions.Single() is { Active: false, CompletedAt: null },
            "Claude 실패 이벤트가 응답 완료로 남지 않음");
        Observe("Stop", now.AddMinutes(2));
        Check(ClaudeAgentBridge.Read(path, now.AddMinutes(3)).Sessions.Single().CompletedAt == now.AddMinutes(2),
            "Claude Stop에서만 응답 완료 시각을 기록함");

        var database = Path.Combine(folder, "agent-sizes.db");
        var widget = new HomeWidget(HomeWidgetKind.Agents, true, Size: WidgetSize.Large, AgentProviders: AgentProvider.Codex);
        using (var store = new CalendarStore(database)) store.SaveHomeWidgets([widget, new(HomeWidgetKind.Agenda)]);
        using var reopened = new CalendarStore(database);
        Check(reopened.ReadHomeWidgets() is [var saved, { Size: null, FullWidth: false }] && saved == widget,
            "AI 크기·제공자 선택과 기존 카드 설정의 기본값이 재실행 후 유지됨");

        void Observe(string name, DateTimeOffset at)
        {
            using var payload = JsonDocument.Parse(JsonSerializer.Serialize(new { session_id = id, hook_event_name = name }));
            ClaudeAgentBridge.Capture(path, payload.RootElement, true, at);
        }
    }

    public static void KeepEachClaudeLimitUntilReset(string folder)
    {
        var path = Path.Combine(folder, "claude-partial-limits");
        var now = DateTimeOffset.FromUnixTimeSeconds(1800000000);
        using var both = JsonDocument.Parse("""
            {"session_id":"620afcb1-e37d-4216-8f4e-7ae5ef14a64c","rate_limits":{
                "five_hour":{"used_percentage":15,"resets_at":1800000400},
                "seven_day":{"used_percentage":70,"resets_at":1800000200}}}
            """);
        using var partial = JsonDocument.Parse("""
            {"session_id":"620afcb1-e37d-4216-8f4e-7ae5ef14a64c","rate_limits":{
                "five_hour":{"used_percentage":21,"resets_at":1800000400}}}
            """);
        ClaudeAgentBridge.Capture(path, both.RootElement, false, now);
        var later = now.AddSeconds(10);
        ClaudeAgentBridge.Capture(path, partial.RootElement, false, later);
        Check(ClaudeAgentBridge.Read(path, later) is
            { Limits: [{ Minutes: 300, Used: 21 } fresh, { Minutes: 10080, Used: 70 } cached], Notice: "이전 사용량 표시 중" } &&
            fresh.MeasuredAt == later && cached.MeasuredAt == now,
            "Claude 부분 갱신에서 아직 유효한 주간 한도를 유지함");
        Check(ClaudeAgentBridge.Read(path, now.AddSeconds(200)) is { Limits: [{ Used: 21 }], Notice: null },
            "만료된 주간 한도는 표시와 이전 값 안내에서 제외함");
        ClaudeAgentBridge.Capture(path, both.RootElement, false, now.AddSeconds(20));
        Check(ClaudeAgentBridge.Read(path, now.AddSeconds(20)) is { Limits: [{ Used: 15 }, { Used: 70 }], Notice: null },
            "전체 한도가 다시 들어오면 기간별 값과 안내를 갱신함");
    }

    private static void Check(bool passed, string label)
    {
        if (!passed) throw new InvalidOperationException(label);
        Console.WriteLine($"PASS {label}");
    }
}
