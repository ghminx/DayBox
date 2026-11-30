using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private StackPanel? agentPanel;
    private WidgetSize agentSize;
    private AgentProvider agentProviders;
    private (WidgetSize Size, AgentProvider Providers) sampledAgents;
    private CancellationTokenSource? agentSampling;
    private AgentReading? lastCodex;
    private AgentReading? lastClaude;
    private string? codexExecutable;
    private string? claudeExecutable;

    private Border CreateAgentCard(WidgetSize size, AgentProvider providers)
    {
        agentSize = size;
        agentProviders = providers;
        var content = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
        var guide = CommandButton("연결 안내", "AI 에이전트 연결 안내", OpenAgentGuide);
        DockPanel.SetDock(guide, Dock.Right);
        header.Children.Add(guide);
        header.Children.Add(new TextBlock { Text = "AI 에이전트", FontSize = 16, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(header);
        agentPanel = new StackPanel();
        content.Children.Add(agentPanel);
        RenderAgents();
        var card = new Border { Child = content, VerticalAlignment = VerticalAlignment.Top };
        card.SetResourceReference(StyleProperty, "PanelCard");
        return card;
    }

    private void UpdateAgentSampling()
    {
        if (!IsLoaded || !panelVisible || HomePage.Visibility != Visibility.Visible || agentPanel is null)
        {
            StopAgentSampling();
            return;
        }
        var settings = (agentSize, agentProviders);
        if (agentSampling is not null && sampledAgents == settings) return;
        StopAgentSampling();
        sampledAgents = settings;
        agentSampling = new CancellationTokenSource();
        var token = agentSampling.Token;
        var directory = store.AgentObservationDirectory;
        _ = Task.Run(() => PollAgentsAsync(directory, settings.agentSize, settings.agentProviders, token));
    }

    private void StopAgentSampling()
    {
        if (agentSampling is null) return;
        agentSampling.Cancel();
        agentSampling.Dispose();
        agentSampling = null;
        lastCodex = ClearActiveSessions(lastCodex);
        lastClaude = ClearActiveSessions(lastClaude);

        static AgentReading? ClearActiveSessions(AgentReading? reading) => reading is null ? null :
            reading with { Sessions = reading.Sessions.Select(session => session with { Active = false }).ToArray() };
    }

    private async Task PollAgentsAsync(string directory, WidgetSize size, AgentProvider providers, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                var codex = providers.HasFlag(AgentProvider.Codex) ? AgentExecutables.Codex() : null;
                var claude = providers.HasFlag(AgentProvider.Claude) ? AgentExecutables.Claude() : null;
                AgentReading? codexReading = null;
                AgentReading? claudeReading = null;
                if (codex is not null)
                {
                    try { codexReading = await CodexUsageReader.ReadAsync(codex, size != WidgetSize.Small, size == WidgetSize.Large, token).ConfigureAwait(false); }
                    catch (Exception ex) when (ex is IOException or JsonException or Win32Exception or InvalidOperationException or UnauthorizedAccessException)
                    { codexReading = new([], [], null, "Codex 조회 불가"); }
                }
                if (providers.HasFlag(AgentProvider.Claude))
                {
                    try
                    {
                        var data = ClaudeAgentBridge.Read(directory, DateTimeOffset.UtcNow);
                        if (claude is not null || data.Sessions.Length > 0) claudeReading = data;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { if (claude is not null) claudeReading = new([], [], null, "Claude Code 조회 불가"); }
                }

                await Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested) return;
                    codexExecutable = codex;
                    claudeExecutable = claude;
                    lastCodex = KeepLastQuota(codexReading, lastCodex);
                    lastClaude = claudeReading;
                    RenderAgents();
                }, DispatcherPriority.Background, token);
                await Task.Delay(TimeSpan.FromSeconds(codexReading?.Notice is not null ? 120 : codex is null ? 15 : 60), token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || Dispatcher.HasShutdownStarted) { }
    }

    private static AgentReading? KeepLastQuota(AgentReading? reading, AgentReading? previous) =>
        reading is { Limits.Length: 0 } && previous is { Limits.Length: > 0 }
            ? reading with { Limits = previous.Limits, MeasuredAt = previous.MeasuredAt } : reading;

    private void RenderAgents()
    {
        if (agentPanel is not { } panel) return;
        panel.Children.Clear();
        if (agentProviders.HasFlag(AgentProvider.Codex) && lastCodex is { } codex) AddProvider("Codex", codex, codexExecutable, false);
        if (agentProviders.HasFlag(AgentProvider.Claude) && lastClaude is { } claude) AddProvider("Claude Code", claude, claudeExecutable, true);
        if (panel.Children.Count == 0) panel.Children.Add(Detail("사용 가능한 에이전트 연결을 확인하세요."));

        void AddProvider(string name, AgentReading reading, string? executable, bool claude)
        {
            panel.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 3) });
            var now = DateTimeOffset.UtcNow;
            var limits = reading.Limits.Where(limit => limit.ResetAt is null || limit.ResetAt > now);
            if (agentSize == WidgetSize.Small) limits = limits.Where(limit => limit.Minutes == (claude ? 300 : 10080));
            var displayed = limits.ToArray();
            foreach (var limit in displayed)
            {
                var period = limit.Minutes switch { 300 => "5시간", 10080 => "주간", _ => $"{limit.Minutes}분" };
                var reset = agentSize != WidgetSize.Small && limit.ResetAt is { } time ? $" · {time.ToLocalTime():M/d HH:mm} 재설정" : "";
                panel.Children.Add(Detail($"{period} 사용 {limit.Used:0}%{reset}"));
                if (claude && agentSize != WidgetSize.Small && (limit.MeasuredAt ?? reading.MeasuredAt) is { } updated)
                    panel.Children.Add(Detail($"갱신 {updated.ToLocalTime():M/d HH:mm}"));
                panel.Children.Add(new ProgressBar { Height = 4, Maximum = 100, Value = limit.Used, Margin = new Thickness(0, 0, 0, 5) });
            }
            if (displayed.Length == 0 || reading.Notice is not null) panel.Children.Add(Detail(reading.Notice ?? "사용량 조회 불가"));
            if (!claude && (agentSize != WidgetSize.Small || displayed.Length == 0) && reading.MeasuredAt is { } measured)
                panel.Children.Add(Detail($"갱신 {measured.ToLocalTime():M/d HH:mm}"));
            if (agentSize == WidgetSize.Small) return;

            if (agentSize == WidgetSize.Medium)
            {
                if (reading.Sessions.FirstOrDefault() is { } recent) AddSession(recent, "최근 세션");
                else panel.Children.Add(Detail("최근 세션 없음"));
            }
            else
            {
                var active = reading.Sessions.Where(session => session.Active).Take(3).ToArray();
                foreach (var session in active) AddSession(session, "진행 중");
                if (active.Length == 0) panel.Children.Add(Detail("진행 중 상태 확인 불가"));
                var completed = reading.Sessions.Where(session => session.CompletedAt.HasValue).MaxBy(session => session.CompletedAt);
                if (completed is not null) AddSession(completed, "최근 응답 완료");
                else
                {
                    panel.Children.Add(Detail("확인된 응답 완료 없음"));
                    if (reading.Sessions.FirstOrDefault() is { } recent) AddSession(recent, "최근 세션");
                }
            }
            if (executable is not null)
                panel.Children.Add(CommandButton("앱만 열기", $"{name} 앱만 열기", () => OpenAgent(executable, null, claude)));

            void AddSession(AgentSession session, string label)
            {
                var time = (label == "최근 응답 완료" ? session.CompletedAt ?? session.UpdatedAt : session.UpdatedAt).ToLocalTime();
                var button = CommandButton($"{label} · {session.Title}", $"{name} {label} {session.Title}",
                    () => OpenAgent(executable, session, claude));
                button.Content = new TextBlock { Text = $"{label} · {session.Title}", TextTrimming = TextTrimming.CharacterEllipsis };
                button.ToolTip = $"{session.Title} · {time:M/d HH:mm}\n{session.Folder}";
                button.HorizontalContentAlignment = HorizontalAlignment.Left;
                panel.Children.Add(button);
            }
        }
    }

    private static void OpenAgent(string? executable, AgentSession? session, bool claude)
    {
        try
        {
            if (executable is null) throw new InvalidOperationException("설치된 CLI를 찾을 수 없습니다.");
            AgentExecutables.Open(executable, session, claude);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or ArgumentException)
        { MessageBox.Show(ex.Message, "AI 에이전트 열기", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private static void OpenAgentGuide()
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, _) = CalendarDialogs.CreateWindow("AI 에이전트 연결 안내", form, 500, null);
        form.Children.Add(new TextBlock { Text = "Codex는 설치된 CLI의 App Server에서 읽습니다. Claude Code는 상태줄의 JSON을 DayBox에 전달하면 연결됩니다.", TextWrapping = TextWrapping.Wrap });
        var command = CalendarDialogs.Input($"\"{Environment.ProcessPath}\" --claude-status-line", 50, multiline: true);
        command.IsReadOnly = true;
        CalendarDialogs.AddField(form, "Claude Code 상태줄 연결 명령", command);
        form.Children.Add(new TextBlock { Text = "기존 상태줄을 사용 중이면 그 명령의 출력을 유지하면서 같은 JSON을 위 명령에도 전달하세요. 설정 예시는 프로젝트의 AI 에이전트 연결 문서를 참고하세요.", TextWrapping = TextWrapping.Wrap });
        var close = CalendarDialogs.DialogButton("닫기", window.Close);
        close.IsCancel = true;
        form.Children.Add(close);
        window.ShowDialog();
    }

    private void EditAgentProviders(int position)
    {
        var widgets = EditedWidgets;
        var current = widgets[position];
        var providers = current.AgentProviders ?? AgentProvider.All;
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("AI 에이전트 제공자", form, 340, null);
        var codex = new CheckBox { Content = "Codex", IsChecked = providers.HasFlag(AgentProvider.Codex) };
        var claude = new CheckBox { Content = "Claude Code", IsChecked = providers.HasFlag(AgentProvider.Claude) };
        form.Children.Add(codex);
        form.Children.Add(claude);
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "저장", () =>
        {
            var selected = (codex.IsChecked == true ? AgentProvider.Codex : 0) | (claude.IsChecked == true ? AgentProvider.Claude : 0);
            if (selected == 0) { error.Text = "표시할 제공자를 하나 이상 선택하세요."; return; }
            var next = (HomeWidget[])widgets.Clone();
            next[position] = current with { AgentProviders = selected };
            if (SaveHomeWidgets(next, next[position])) window.DialogResult = true;
            else error.Text = HomeWidgetNotice.Text;
        });
        window.ShowDialog();
    }
}
