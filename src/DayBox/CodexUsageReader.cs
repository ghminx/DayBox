using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DayBox;

internal static class CodexUsageReader
{
    public static async Task<AgentReading> ReadAsync(string executable, bool showSessions, bool showCompleted, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        var token = timeout.Token;
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardInputEncoding = new System.Text.UTF8Encoding(false)
        };
        start.ArgumentList.Add("app-server");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Codex에 연결할 수 없습니다.");
        var phase = "연결";
        AgentLimit[] limits = [];
        AgentSession[] sessions = [];
        DateTimeOffset? measuredAt = null;
        try
        {
            process.BeginErrorReadLine();
            using var output = process.StandardOutput;
            using var input = process.StandardInput;
            input.NewLine = "\n";
            input.AutoFlush = true;
            var requestId = 0;
            var responses = new System.Collections.Generic.Dictionary<int, JsonElement>();
            await Request("initialize", new { clientInfo = new { name = "daybox", version = "1.0.0" } });
            await Send(new { method = "initialized" });
            var quotaRequest = await StartRequest("account/rateLimits/read", null);
            var threadRequest = showSessions
                ? await StartRequest("thread/list", new { limit = 4, sortKey = "updated_at", sourceKinds = new[] { "cli", "vscode", "appServer" } })
                : 0;
            phase = "사용량 조회";
            var quota = await ReadResponse(quotaRequest);
            var now = DateTimeOffset.UtcNow;
            limits = AgentWidgetData.CodexLimits(quota, now);
            if (AgentWidgetData.Get(quota, "rateLimits").ValueKind == JsonValueKind.Object ||
                AgentWidgetData.Get(AgentWidgetData.Get(quota, "rateLimitsByLimitId"), "codex").ValueKind == JsonValueKind.Object)
                measuredAt = now;
            var notice = limits.Length == 0 ? "사용량 조회 불가" : null;
            if (showSessions)
            {
                phase = "최근 세션 조회";
                var threads = await ReadResponse(threadRequest);
                sessions = AgentWidgetData.CodexSessions(threads);
                if (threads.ValueKind == JsonValueKind.Undefined) notice = "세션 조회 불가";
                if (showCompleted)
                {
                    phase = "응답 완료 조회";
                    for (var index = 0; index < Math.Min(4, sessions.Length); index++)
                    {
                        var session = sessions[index];
                        var turns = await Request("thread/turns/list", new { threadId = session.Id, limit = 4, itemsView = "notLoaded" });
                        sessions[index] = session with { CompletedAt = AgentWidgetData.CodexCompleted(turns) };
                    }
                }
            }
            return new(limits, sessions, measuredAt, notice);

            async Task Send(object payload) => await input.WriteLineAsync(JsonSerializer.Serialize(payload).AsMemory(), token).ConfigureAwait(false);

            async Task<JsonElement> Request(string method, object? parameters) =>
                await ReadResponse(await StartRequest(method, parameters));

            async Task<int> StartRequest(string method, object? parameters)
            {
                var id = ++requestId;
                if (parameters is null) await Send(new { id, method });
                else await Send(new { id, method, @params = parameters });
                return id;
            }

            async Task<JsonElement> ReadResponse(int id)
            {
                if (responses.Remove(id, out var buffered)) return buffered;
                while (await output.ReadLineAsync(token).ConfigureAwait(false) is { } line)
                {
                    using var document = JsonDocument.Parse(line);
                    var reply = document.RootElement;
                    if (AgentWidgetData.Get(reply, "id") is { ValueKind: JsonValueKind.Number } replyId &&
                        replyId.TryGetInt32(out var number))
                    {
                        var result = AgentWidgetData.Get(reply, "result");
                        var value = result.ValueKind == JsonValueKind.Undefined ? default : result.Clone();
                        if (number == id) return value;
                        responses[number] = value;
                    }
                }
                throw new IOException("Codex 연결이 종료되었습니다.");
            }
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            return new(limits, sessions, measuredAt, $"Codex {phase} 시간 초과");
        }
        finally
        {
            if (!process.HasExited)
            {
                try { process.Kill(); }
                catch (InvalidOperationException) when (process.HasExited) { }
            }
        }
    }
}
