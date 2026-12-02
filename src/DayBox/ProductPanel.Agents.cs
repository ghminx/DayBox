using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using ArcPath = System.Windows.Shapes.Path;
using Shape = System.Windows.Shapes.Shape;

namespace DayBox;

internal partial class ProductPanel
{
    private StackPanel? agentPanel;
    private WidgetSize agentSize;
    private StackPanel? agentContent;
    private double agentCardWidth, agentCardHeight;
    private bool agentAutomatic;
    private AgentProvider agentProviders;
    private (AgentProvider Providers, bool Sessions) sampledAgents;
    private CancellationTokenSource? agentSampling;
    private SemaphoreSlim? agentRefreshSignal;
    private Button? agentRefreshButton;
    private bool agentLoading;
    private AgentReading? lastCodex;
    private AgentReading? lastClaude;
    private string? codexExecutable;
    private string? claudeExecutable;

    private Border CreateAgentCard(WidgetSize size, AgentProvider providers)
    {
        agentSize = size;
        agentProviders = providers;
        var content = agentContent = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        agentRefreshButton = new Button { Content = DayBoxIcons.Draw(DayBoxIcons.Refresh, 13), Width = 28, MinHeight = 26, Padding = new Thickness(0) };
        AutomationProperties.SetName(agentRefreshButton, "사용량 새로고침");
        agentRefreshButton.Click += (_, _) =>
        {
            if (agentLoading || agentRefreshSignal is not { } wake) return;
            agentLoading = true;
            UpdateAgentRefresh();
            wake.Release();
        };
        DockPanel.SetDock(agentRefreshButton, Dock.Right);
        header.Children.Add(agentRefreshButton);
        var title = DayBoxIcons.WidgetLabel(WidgetName(HomeWidgetKind.Agents), DayBoxIcons.Spark, HomeWidgetKind.Agents);
        header.Children.Add(title);
        content.Children.Add(header);
        agentPanel = new StackPanel();
        content.Children.Add(agentPanel);
        RenderAgents();
        UpdateAgentRefresh();
        var body = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var card = new Border { Child = body, Padding = new Thickness(12, 10, 12, 10), VerticalAlignment = VerticalAlignment.Top };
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
        var settings = (Providers: agentProviders, Sessions: widgetDraft is not null || agentAutomatic || agentCardHeight >= 120);
        if (agentSampling is not null && sampledAgents == settings) return;
        StopAgentSampling(clearActiveSessions: false);
        sampledAgents = settings;
        agentSampling = new CancellationTokenSource();
        var wake = new SemaphoreSlim(0, 1);
        agentRefreshSignal = wake;
        agentLoading = true;
        UpdateAgentRefresh();
        var token = agentSampling.Token;
        var directory = store.AgentObservationDirectory;
        _ = Task.Run(async () =>
        {
            using (wake) await PollAgentsAsync(directory, settings.Providers, settings.Sessions, wake, token).ConfigureAwait(false);
        });
    }

    private void StopAgentSampling(bool clearActiveSessions = true)
    {
        if (agentSampling is null) return;
        agentSampling.Cancel();
        agentSampling.Dispose();
        agentSampling = null;
        agentRefreshSignal = null;
        agentLoading = false;
        UpdateAgentRefresh();
        if (clearActiveSessions)
        {
            lastCodex = ClearActiveSessions(lastCodex);
            lastClaude = ClearActiveSessions(lastClaude);
        }

        static AgentReading? ClearActiveSessions(AgentReading? reading) => reading is null ? null :
            reading with { Sessions = reading.Sessions.Select(session => session with { Active = false }).ToArray() };
    }

    private void UpdateAgentRefresh()
    {
        if (agentRefreshButton is not { } button) return;
        button.IsEnabled = !agentLoading && agentRefreshSignal is not null;
        button.ToolTip = agentLoading ? "사용량 확인 중…" : "사용량 새로고침";
        ToolTipService.SetShowOnDisabled(button, true);
    }

    private async Task PollAgentsAsync(string directory, AgentProvider providers, bool sessions, SemaphoreSlim wake, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Dispatcher.InvokeAsync(() => { agentLoading = true; UpdateAgentRefresh(); }, DispatcherPriority.Background, token);
                var codex = providers.HasFlag(AgentProvider.Codex) ? AgentExecutables.Codex() : null;
                var claude = providers.HasFlag(AgentProvider.Claude) ? AgentExecutables.Claude() : null;
                AgentReading? codexReading = null;
                AgentReading? claudeReading = null;
                if (codex is not null)
                {
                    try { codexReading = await CodexUsageReader.ReadAsync(codex, sessions, sessions, token).ConfigureAwait(false); }
                    catch (Exception ex) when (ex is IOException or JsonException or Win32Exception or InvalidOperationException or UnauthorizedAccessException)
                    { codexReading = new([], [], null, "Codex 조회 불가"); }
                }
                if (providers.HasFlag(AgentProvider.Claude))
                {
                    try
                    {
                        var data = ClaudeAgentBridge.Read(directory, DateTimeOffset.UtcNow);
                        if (claude is not null && (data.Sessions.Length > 0 || data.Limits.Length > 0)) claudeReading = data;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    { claudeReading = new([], [], null, "Claude Code 조회 불가"); }
                }

                await Dispatcher.InvokeAsync(() =>
                {
                    if (token.IsCancellationRequested) return;
                    codexExecutable = codex;
                    claudeExecutable = claude;
                    lastCodex = KeepLastQuota(codexReading, lastCodex);
                    lastClaude = claudeReading;
                    RenderAgents();
                    QueueWidgetReflow();
                    agentLoading = false;
                    UpdateAgentRefresh();
                }, DispatcherPriority.Background, token);
                await wake.WaitAsync(TimeSpan.FromSeconds(codexReading?.Notice is not null ? 120 : codex is null ? 15 : 60), token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || Dispatcher.HasShutdownStarted) { }
    }

    private static AgentReading? KeepLastQuota(AgentReading? reading, AgentReading? previous) =>
        reading is { Limits.Length: 0 } && previous is { Limits.Length: > 0 }
            ? reading with { Limits = previous.Limits, MeasuredAt = previous.MeasuredAt } : reading;

    private void FitAgents(double width, double height, bool automatic)
    {
        if (agentCardWidth == width && agentCardHeight == height && agentAutomatic == automatic) return;
        agentCardWidth = width;
        agentCardHeight = height;
        agentAutomatic = automatic;
        RenderAgents();
    }

    private void RenderAgents()
    {
        if (agentPanel is not { } panel || agentContent is not { } content) return;
        var sessionGroups = new System.Collections.Generic.List<(DockPanel Provider, StackPanel Details, StackPanel List, Button[] Buttons)>();
        var useRing = agentCardWidth >= 260 && (agentAutomatic || agentCardHeight >= 168);
        var maxHeight = agentAutomatic ? 296 : agentCardHeight;
        var maxSessions = agentAutomatic && agentCardWidth < 304 ? 1 : 3;
        panel.Children.Clear();
        if (agentProviders.HasFlag(AgentProvider.Codex) && lastCodex is { } codex) AddProvider("Codex", codex, codexExecutable, false);
        if (agentProviders.HasFlag(AgentProvider.Claude) && lastClaude is { } claude && (claude.Sessions.Length > 0 || claude.Limits.Length > 0)) AddProvider("Claude Code", claude, claudeExecutable, true);
        if (panel.Children.Count == 0) panel.Children.Add(Detail("표시할 에이전트 기록이 없습니다."));

        var contentWidth = Math.Max(0, agentCardWidth - 26);
        var measure = new Size(contentWidth, double.PositiveInfinity);
        content.Measure(measure);
        var remainingHeight = maxHeight - 22 - content.DesiredSize.Height;
        for (var index = 0; index < maxSessions; index++)
        {
            foreach (var (provider, details, list, buttons) in sessionGroups)
            {
                if (index >= buttons.Length || list.Children.Count != index) continue;
                var heightBefore = provider.DesiredSize.Height;
                list.Children.Add(buttons[index]);
                details.InvalidateMeasure();
                provider.InvalidateMeasure();
                provider.Measure(measure);
                var extraHeight = provider.DesiredSize.Height - heightBefore;
                if (extraHeight <= remainingHeight) remainingHeight -= extraHeight;
                else list.Children.RemoveAt(index);
            }
        }

        void AddProvider(string name, AgentReading reading, string? executable, bool claude)
        {
            var now = DateTimeOffset.UtcNow;
            var preferredPeriod = claude ? 300 : 10080;
            var displayed = reading.Limits.Where(limit => limit.ResetAt is null || limit.ResetAt > now)
                .OrderByDescending(limit => limit.Minutes == preferredPeriod).Take(agentSize == WidgetSize.Large ? 2 : 1).ToArray();
            var details = new StackPanel();
            var provider = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            panel.Children.Add(provider);
            for (var index = 0; index < displayed.Length; index++)
            {
                var limit = displayed[index];
                var period = limit.Minutes switch { 300 => "5시간", 10080 => "주간", _ => $"{limit.Minutes}분" };
                if (index == 0)
                {
                    var heading = new DockPanel();
                    if (limit.ResetAt is { } primaryReset)
                    {
                        var chip = ResetCountdown(primaryReset);
                        DockPanel.SetDock(chip, Dock.Right);
                        heading.Children.Add(chip);
                    }
                    heading.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
                    details.Children.Add(heading);
                }
                if (index == 0 && useRing)
                {
                    var gauge = UsageGauge(name, period, limit.Used, 66, claude ? "SuccessBrush" : "AccentBrush");
                    if ((limit.MeasuredAt ?? reading.MeasuredAt) is { } measured)
                        gauge.ToolTip = $"마지막 사용량 확인 {measured.ToLocalTime():M월 d일 HH:mm}";
                    gauge.Margin = new Thickness(0, 0, 9, 0);
                    gauge.VerticalAlignment = VerticalAlignment.Top;
                    DockPanel.SetDock(gauge, Dock.Left);
                    provider.Children.Add(gauge);
                    continue;
                }
                var usage = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
                var percent = new TextBlock { Text = $"{limit.Used:0}%", Width = 34, TextAlignment = TextAlignment.Right, FontWeight = FontWeights.Bold };
                DockPanel.SetDock(percent, Dock.Right);
                usage.Children.Add(percent);
                var label = Detail($"{period} 사용량");
                label.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(label, Dock.Left);
                usage.Children.Add(label);
                var meter = new Grid { Height = 6, MinWidth = 15, VerticalAlignment = VerticalAlignment.Center };
                meter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(limit.Used, GridUnitType.Star) });
                meter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - limit.Used, GridUnitType.Star) });
                var track = new Border { CornerRadius = new CornerRadius(3) };
                track.SetResourceReference(Border.BackgroundProperty, "OutlineBrush");
                Grid.SetColumnSpan(track, 2);
                meter.Children.Add(track);
                var fill = new Border { CornerRadius = new CornerRadius(3) };
                fill.SetResourceReference(Border.BackgroundProperty, claude ? "SuccessBrush" : "AccentBrush");
                meter.Children.Add(fill);
                usage.Children.Add(meter);
                if ((limit.MeasuredAt ?? reading.MeasuredAt) is { } updated)
                    usage.ToolTip = $"마지막 사용량 확인 {updated.ToLocalTime():M월 d일 HH:mm}";
                details.Children.Add(usage);
                if (index > 0 && limit.ResetAt is { } reset)
                    details.Children.Add(ResetCountdown(reset));
            }
            Border ResetCountdown(DateTimeOffset reset)
            {
                var hours = Math.Max(0, (int)Math.Floor((reset - now).TotalHours));
                var text = $"{hours / 24}d {hours % 24}h";
                var label = new TextBlock { Text = text, FontSize = 11, ToolTip = "한도 재설정까지 남은 시간" };
                AutomationProperties.SetName(label, $"한도 재설정까지 {text}");
                var chip = new Border { Child = label, CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 5, 1),
                    Margin = new Thickness(0, 1, 0, 1), HorizontalAlignment = HorizontalAlignment.Left };
                chip.SetResourceReference(Border.BackgroundProperty, "RaisedBrush");
                return chip;
            }
            provider.Children.Add(details);
            if (displayed.Length == 0 || reading.Notice is not null)
                details.Children.Add(Detail(reading.Notice ?? $"{name} 사용량 조회 불가"));
            var active = reading.Sessions.FirstOrDefault(session => session.Active);
            var completed = reading.Sessions.Where(session => session.CompletedAt is not null)
                .OrderByDescending(session => session.CompletedAt).FirstOrDefault();
            var preferred = new[] { active, completed }.OfType<AgentSession>();
            var rows = preferred.Concat(reading.Sessions).DistinctBy(session => session.Id).Take(maxSessions)
                .Select(session => SessionButton(session, session.Id == active?.Id ? "진행 중" :
                    session.Id == completed?.Id ? "최근 응답 완료" : "최근 세션",
                    session.Id == active?.Id && session.Id == completed?.Id ? session.CompletedAt : null))
                .ToArray();
            if (rows.Length == 0) return;
            var list = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
            details.Children.Add(list);
            sessionGroups.Add((provider, details, list, rows));

            Button SessionButton(AgentSession session, string label, DateTimeOffset? sharedCompletion)
            {
                var time = (label == "최근 응답 완료" ? session.CompletedAt ?? session.UpdatedAt : session.UpdatedAt).ToLocalTime();
                var stateLabel = sharedCompletion is { } completion
                    ? $"{label} · 최근 응답 완료 {completion.ToLocalTime():M/d HH:mm}" : label;
                var button = CommandButton($"{stateLabel} · {session.Title}", $"{name} {stateLabel} {session.Title}",
                    () => OpenAgent(executable, session, claude));
                button.Padding = new Thickness(6, 2, 6, 2);
                button.Margin = new Thickness(0, 3, 0, 0);
                var row = new DockPanel();
                var arrow = DayBoxIcons.Draw(DayBoxIcons.External, 13, "MutedBrush");
                arrow.Margin = new Thickness(6, 0, 0, 0);
                DockPanel.SetDock(arrow, Dock.Right);
                row.Children.Add(arrow);
                var badge = DayBoxIcons.Badge(claude ? DayBoxIcons.Spark : DayBoxIcons.Code);
                badge.Width = badge.Height = 24;
                badge.Margin = new Thickness(0, 0, 7, 0);
                row.Children.Add(badge);
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = session.Title, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
                var state = Detail(stateLabel);
                state.Margin = new Thickness(0);
                state.FontSize = 10;
                state.TextTrimming = TextTrimming.CharacterEllipsis;
                if (session.Active) state.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
                text.Children.Add(state);
                row.Children.Add(text);
                button.Content = row;
                button.ToolTip = $"{session.Title} · {time:M/d HH:mm}\n{session.Folder}";
                button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                return button;
            }
        }
    }

    private static Grid UsageGauge(string name, string period, double used, int size, string accent, bool fullCircle = false)
    {
        var gauge = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(gauge, $"{name} {period} 사용량 {used:0}%");
        var sweep = fullCircle ? 359.99 : 270;
        gauge.Children.Add(Arc(sweep, "OutlineBrush"));
        if (used > 0) gauge.Children.Add(Arc(Math.Clamp(used, 0, 100) / 100 * sweep, accent));
        var labels = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text = $"{used:0}%", FontSize = fullCircle ? 16 : 24, FontWeight = FontWeights.Bold,
            TextAlignment = TextAlignment.Center });
        var label = new TextBlock { Text = fullCircle ? period : $"{period} 사용량", FontSize = 9, TextAlignment = TextAlignment.Center };
        label.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        labels.Children.Add(label);
        gauge.Children.Add(labels);
        return gauge;

        ArcPath Arc(double sweep, string brush)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                var start = fullCircle ? -90 : 135;
                context.BeginFigure(PointAt(start), isFilled: false, isClosed: false);
                var radius = size / 2d - 4;
                context.ArcTo(PointAt(start + sweep), new Size(radius, radius), 0, sweep > 180,
                    SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }
            geometry.Freeze();
            var arc = new ArcPath { Data = geometry, StrokeThickness = 4, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
            if (brush.StartsWith('#')) arc.Stroke = BrushFrom(brush);
            else arc.SetResourceReference(Shape.StrokeProperty, brush);
            return arc;
        }

        Point PointAt(double degrees)
        {
            var angle = degrees * Math.PI / 180;
            var center = size / 2d;
            return new Point(center + (center - 4) * Math.Cos(angle), center + (center - 4) * Math.Sin(angle));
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
        { CalendarDialogs.Alert("AI Usage · 세션 열기", ex.Message); }
    }

    private void EditAgentProviders(int position)
    {
        var widgets = EditedWidgets;
        var current = widgets[position];
        var providers = current.AgentProviders ?? AgentProvider.All;
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("AI Usage 제공자", form, 340, null);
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
            StageHomeWidgets(next);
            window.DialogResult = true;
        });
        window.ShowDialog();
    }
}
