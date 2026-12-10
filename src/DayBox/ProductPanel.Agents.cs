using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Threading;

namespace DayBox;

internal partial class ProductPanel
{
    private StackPanel? agentPanel;
    private const double AgentWideWidth = 380;
    private const double AgentAutoHeight = 296;
    private const double AgentEditHeaderSpace = 94;
    private double agentCardWidth, agentCardHeight;
    private int agentMinimumMeasuredHeight;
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

    private Border CreateAgentCard(AgentProvider providers)
    {
        agentProviders = providers;
        var content = agentPanel = new StackPanel();
        agentRefreshButton = new Button { Content = DayBoxIcons.Draw(DayBoxIcons.Refresh, 13), Width = 32, Height = 32,
            MinHeight = 32, Margin = new Thickness(0), Padding = new Thickness(0) };
        AutomationProperties.SetName(agentRefreshButton, "사용량 새로고침");
        agentRefreshButton.Click += (_, _) =>
        {
            if (agentLoading || agentRefreshSignal is not { } wake) return;
            agentLoading = true;
            UpdateAgentRefresh();
            wake.Release();
        };
        DockPanel.SetDock(agentRefreshButton, Dock.Right);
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
                    try { codexReading = await CodexUsageReader.ReadAsync(codex, sessions, token).ConfigureAwait(false); }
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
        reading is { Limits.Length: 0, MeasuredAt: null } && previous is { Limits.Length: > 0 }
            ? reading with { Limits = previous.Limits, MeasuredAt = previous.MeasuredAt } : reading;

    private void FitAgents(double width, double height, bool automatic)
    {
        var layoutHeight = automatic && height == 0 ? AgentAutoHeight : height;
        if (agentCardWidth == width && agentCardHeight == layoutHeight && agentAutomatic == automatic) return;
        agentCardWidth = width;
        agentCardHeight = layoutHeight;
        agentAutomatic = automatic;
        RenderAgents();
    }

    private void RenderAgents()
    {
        if (agentPanel is not { } panel || agentRefreshButton is not { } refresh) return;
        var restoreRefreshFocus = refresh.IsKeyboardFocused;
        var (detailedCount, mayHideRows) = RenderAgentLayout(panel, refresh, allowDetails: true);
        if (mayHideRows)
        {
            var (plainCount, _) = RenderAgentLayout(panel, refresh, allowDetails: false);
            if (plainCount <= detailedCount) RenderAgentLayout(panel, refresh, allowDetails: true);
        }
        if (restoreRefreshFocus) refresh.Focus();
    }

    private (int Shown, bool MayHideRows) RenderAgentLayout(StackPanel panel, Button refresh, bool allowDetails)
    {
        var readings = new List<(string Name, AgentReading Reading, string? Executable, bool Claude)>(2);
        if (agentProviders.HasFlag(AgentProvider.Codex) && lastCodex is { } codex)
            readings.Add(("Codex", codex, codexExecutable, false));
        if (agentProviders.HasFlag(AgentProvider.Claude) && lastClaude is { } claude &&
            (claude.Sessions.Length > 0 || claude.Limits.Length > 0))
            readings.Add(("Claude Code", claude, claudeExecutable, true));

        var wide = agentCardWidth >= AgentWideWidth;
        var multiple = readings.Count > 1;
        var mediumHeight = multiple ? (wide ? 200 : 224) : 152;
        var detailedHeight = multiple ? (wide ? 272 : 312) : (wide ? 232 : 272);
        var compact = agentCardHeight < mediumHeight;
        var detailed = allowDetails && agentCardHeight >= detailedHeight;
        var editing = widgetDraft is not null;
        var maxSessions = compact ? 0 : 3;
        var now = DateTimeOffset.UtcNow;
        var available = new Size(Math.Max(0, agentCardWidth - 26), double.PositiveInfinity);
        var heightLimit = agentCardHeight - 22;
        var sessionGroups = new List<(StackPanel Provider, AgentSession[] Sessions, AgentSession? LatestResponse,
            string Name, string? Executable, bool Claude)>();
        var secondaryQuotas = new List<(StackPanel Provider, int Index, FrameworkElement Summary)>();
        FrameworkElement? compactEditorQuota = null;

        if (refresh.Parent is Panel previousHeader) previousHeader.Children.Remove(refresh);
        panel.Children.Clear();
        panel.VerticalAlignment = compact && !editing ? VerticalAlignment.Center : VerticalAlignment.Top;
        foreach (var (name, reading, executable, isClaude) in readings)
        {
            var limits = reading.Limits.Where(limit => limit.ResetAt is null || limit.ResetAt > now)
                .OrderByDescending(limit => limit.Minutes == (isClaude ? 300 : 10080)).Take(2).ToArray();
            var firstProvider = panel.Children.Count == 0;
            var provider = new StackPanel { Margin = new Thickness(0, firstProvider ? 0 : compact ? 3 : 7, 0, 0) };
            var header = new DockPanel { MinHeight = compact && !firstProvider ? 20 : editing ? 24 : 32 };
            if (firstProvider)
            {
                if (editing) header.Margin = new Thickness(0, 0, AgentEditHeaderSpace, 0);
                else header.Children.Add(refresh);
            }
            var icon = isClaude ? DayBoxIcons.Spark : DayBoxIcons.Code;
            var title = DayBoxIcons.WidgetLabel(name, icon, HomeWidgetKind.Agents);
            if (compact)
            {
                var badge = (FrameworkElement)title.Children[0];
                badge.Width = badge.Height = 20;
                badge.Margin = new Thickness(0, 0, 5, 0);
            }
            provider.Children.Add(header);
            panel.Children.Add(provider);

            if (compact && limits.Length > 0)
            {
                title.Margin = new Thickness(0, 0, 8, 0);
                title.ToolTip = reading.Notice;
                DockPanel.SetDock(title, Dock.Left);
                header.Children.Add(title);
                var summary = AgentQuota(name, reading, limits[0], now, isClaude, wide, compact, detailed);
                summary.Margin = new Thickness(0, 0, refresh.Parent == header ? 8 : 0, 0);
                if (editing && firstProvider)
                {
                    provider.Children.Add(summary);
                    if (!multiple) compactEditorQuota = summary;
                }
                else header.Children.Add(summary);
                if (limits[0].ResetAt is { } time)
                    provider.Children.Add(AgentResetCountdown(time, now, fontSize: 10));
            }
            else
            {
                header.Children.Add(title);
                if (limits.Length > 0)
                    provider.Children.Add(AgentQuota(name, reading, limits[0], now, isClaude, wide, compact, detailed));
                if (limits.Length == 0 || reading.Notice is not null)
                    provider.Children.Add(Detail(reading.Notice ?? $"{name} 사용량 조회 불가"));
                if (detailed && limits.Length > 1)
                    secondaryQuotas.Add((provider, provider.Children.Count,
                        AgentQuota(name, reading with { Credits = null }, limits[1], now, isClaude, wide, compact: false, detailed: false)));
            }

            if (maxSessions == 0 || reading.Sessions.Length == 0) continue;
            var active = reading.Sessions.FirstOrDefault(session => session.Active);
            var completed = reading.Sessions.Where(session => session.CompletedAt is not null)
                .OrderByDescending(session => session.CompletedAt).FirstOrDefault();
            var sessions = new[] { active, completed }.OfType<AgentSession>()
                .Concat(reading.Sessions).DistinctBy(session => session.Id).Take(maxSessions).ToArray();
            sessionGroups.Add((provider, sessions, completed, name, executable, isClaude));
        }

        if (panel.Children.Count == 0)
        {
            var header = new DockPanel { MinHeight = 24 };
            if (editing) header.Margin = new Thickness(0, 0, AgentEditHeaderSpace, 0);
            else header.Children.Add(refresh);
            header.Children.Add(DayBoxIcons.WidgetLabel(WidgetName(HomeWidgetKind.Agents), DayBoxIcons.Spark, HomeWidgetKind.Agents));
            panel.Children.Add(header);
            panel.Children.Add(Detail("표시할 에이전트 기록이 없습니다."));
        }

        var displayed = 0;
        for (var index = 0; index < maxSessions && displayed < maxSessions; index++)
        {
            foreach (var (provider, sessions, latestResponse, name, executable, isClaude) in sessionGroups)
            {
                if (index >= sessions.Length || displayed == maxSessions) continue;
                if (provider.Children.OfType<Grid>().Count() != index) continue;
                TextBlock? heading = null;
                if (detailed && index == 0)
                {
                    heading = Detail("최근 세션");
                    heading.FontSize = 11;
                    var separator = new Border { BorderThickness = new Thickness(0, 1, 0, 0),
                        Margin = new Thickness(0, 7, 0, 0), Padding = new Thickness(0, 4, 0, 0), Child = heading };
                    separator.SetResourceReference(Border.BorderBrushProperty, "OutlineBrush");
                    heading.Margin = new Thickness(0);
                    provider.Children.Add(separator);
                }
                var session = sessions[index];
                var row = AgentSessionButton(name, executable, isClaude, detailed, session, session.Id == latestResponse?.Id);
                provider.Children.Add(row);
                MeasureProviders(provider);
                if (panel.DesiredSize.Height <= heightLimit) displayed++;
                else
                {
                    provider.Children.Remove(row);
                    if (heading?.Parent is Border separator) provider.Children.Remove(separator);
                    MeasureProviders(provider);
                }
            }
        }

        foreach (var (provider, index, summary) in secondaryQuotas)
        {
            provider.Children.Insert(index, summary);
            MeasureProviders(provider);
            if (panel.DesiredSize.Height > heightLimit)
            {
                provider.Children.Remove(summary);
                MeasureProviders(provider);
            }
        }
        panel.Measure(available);
        var spareHeight = Math.Max(0, heightLimit - panel.DesiredSize.Height);
        if (compactEditorQuota is not null)
            compactEditorQuota.Margin = new Thickness(0, Math.Min(8, spareHeight / 3), 0, 0);
        if (displayed > 0)
        {
            // 남은 높이의 일부를 요약 구분과 세션 사이에 배분하고 하단 여백 유지
            var visibleGroups = sessionGroups.Count(group => group.Provider.Children.OfType<Grid>().Any());
            var gap = Math.Min(6, spareHeight / (displayed + visibleGroups + 1));
            foreach (var (provider, _, _, _, _, _) in sessionGroups)
            {
                var rows = provider.Children.OfType<Grid>().ToArray();
                for (var index = 0; index < rows.Length; index++)
                {
                    FrameworkElement item = rows[index];
                    if (index == 0 && detailed && provider.Children[provider.Children.IndexOf(item) - 1] is Border heading)
                        item = heading;
                    var margin = item.Margin;
                    margin.Top += index == 0 ? 2 * gap : gap;
                    item.Margin = margin;
                }
            }
        }
        // 자동 측정과 최종 배치 사이에서 같은 세션 수를 유지할 수 있는 최소 높이
        agentMinimumMeasuredHeight = displayed == 0 ? 72 : detailed ? detailedHeight : mediumHeight;
        return (displayed, detailed && displayed < Math.Min(maxSessions, sessionGroups.Sum(group => group.Sessions.Length)));

        void MeasureProviders(StackPanel provider)
        {
            provider.InvalidateMeasure();
            panel.InvalidateMeasure();
            panel.Measure(available);
        }
    }

    private static FrameworkElement AgentQuota(string name, AgentReading reading, AgentLimit limit, DateTimeOffset now,
        bool claude, bool wide, bool compact, bool detailed)
    {
        var period = limit.Minutes switch { 300 => "5시간", 10080 => "주간", _ => $"{limit.Minutes}분" };
        var percent = new TextBlock { Text = $"{limit.Used:0}%", FontWeight = FontWeights.Bold,
            FontSize = compact ? 14 : detailed ? 20 : 16, VerticalAlignment = VerticalAlignment.Center };
        var usage = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (!compact && !(detailed && wide && limit.Minutes == (claude ? 300 : 10080)))
        {
            var label = Detail($"{period} 사용량");
            label.FontSize = 12;
            label.Margin = new Thickness(0, 0, 8, 0);
            label.VerticalAlignment = VerticalAlignment.Center;
            usage.Children.Add(label);
        }
        usage.Children.Add(percent);
        if (!claude && reading.Credits is { } balance)
        {
            var credits = Detail("");
            credits.FontSize = compact ? 10 : 12;
            credits.Margin = new Thickness(8, 0, 0, 0);
            credits.VerticalAlignment = VerticalAlignment.Center;
            credits.Inlines.Add(new Run("Credits "));
            var value = new Run(balance) { FontSize = percent.FontSize, FontWeight = FontWeights.Bold };
            value.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
            credits.Inlines.Add(value);
            usage.Children.Add(credits);
        }

        var used = Math.Clamp(limit.Used, 0, 100);
        var meter = new Grid { Height = 5, MinWidth = 18, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(meter, $"{name} {period} 사용량 {limit.Used:0}%");
        meter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(used, GridUnitType.Star) });
        meter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - used, GridUnitType.Star) });
        var track = new Border { CornerRadius = new CornerRadius(3) };
        track.SetResourceReference(Border.BackgroundProperty, "OutlineBrush");
        Grid.SetColumnSpan(track, 2);
        meter.Children.Add(track);
        var fill = new Border { CornerRadius = new CornerRadius(3) };
        fill.SetResourceReference(Border.BackgroundProperty, claude ? "SuccessBrush" : "AccentBrush");
        meter.Children.Add(fill);

        var measured = limit.MeasuredAt ?? reading.MeasuredAt;
        if (measured is { } updated)
            usage.ToolTip = meter.ToolTip = $"마지막 사용량 확인 {updated.ToLocalTime():M월 d일 HH:mm}";

        var reset = !compact && limit.ResetAt is { } time ? AgentResetCountdown(time, now) : null;
        if (wide || compact)
        {
            var line = new DockPanel { Margin = compact ? new Thickness(0) : new Thickness(0, 3, 0, 0) };
            if (reset is not null)
            {
                reset.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(reset, Dock.Right);
                line.Children.Add(reset);
            }
            usage.Margin = compact ? new Thickness(8, 0, 0, 0) : new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(usage, compact ? Dock.Right : Dock.Left);
            line.Children.Add(usage);
            line.Children.Add(meter);
            return line;
        }

        var stack = new StackPanel { Margin = new Thickness(0, 3, 0, 0) };
        stack.Children.Add(usage);
        meter.Margin = new Thickness(0, 4, 0, reset is null ? 0 : 4);
        stack.Children.Add(meter);
        if (reset is not null) stack.Children.Add(reset);
        return stack;
    }

    private static TextBlock AgentResetCountdown(DateTimeOffset reset, DateTimeOffset now, double fontSize = 11)
    {
        var minutes = Math.Max(0, (long)Math.Floor((reset - now).TotalMinutes));
        var hours = minutes / 60;
        var text = hours == 0 ? $"{minutes}m" : $"{hours / 24}d {hours % 24}h";
        var localReset = reset.ToLocalTime();
        var stamp = localReset.ToString("M'/'d HH':'mm", CultureInfo.InvariantCulture);
        var description = $"한도 재설정까지 {text} · {localReset:M월 d일 HH:mm}";
        var countdown = new TextBlock { FontSize = fontSize, TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center, ToolTip = description };
        var label = new Run("Reset ");
        label.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
        var value = new Run(text) { FontWeight = FontWeights.SemiBold };
        value.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
        countdown.Inlines.Add(label);
        countdown.Inlines.Add(value);
        var separator = new Run(" · ");
        separator.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
        countdown.Inlines.Add(separator);
        var date = new Run(stamp);
        date.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
        countdown.Inlines.Add(date);
        AutomationProperties.SetName(countdown, description);
        return countdown;
    }

    private static Grid AgentSessionButton(string name, string? executable, bool claude, bool detailed,
        AgentSession session, bool latestResponse)
    {
        var time = (latestResponse && !session.Active ? session.CompletedAt ?? session.UpdatedAt : session.UpdatedAt).ToLocalTime();
        var stateLabel = session.Active ? "진행 중" : latestResponse ? "최근 응답 완료" : "최근 세션";
        if (session.Active && latestResponse && session.CompletedAt is { } completion)
            stateLabel += $" · 최근 응답 완료 {completion.ToLocalTime():M/d HH:mm}";

        var sessionRow = new Grid { Margin = new Thickness(0, 3, 0, 0) };
        var button = CommandButton($"{stateLabel} · {session.Title}", $"{name} {stateLabel} {session.Title}",
            () =>
            {
                if (claude) OpenAgent(executable, session, claude: true);
                else OpenCodexSession(executable, session, Window.GetWindow(sessionRow));
            });
        button.MinHeight = 32;
        button.Padding = new Thickness(7, 3, 7, 3);
        button.Margin = new Thickness(0);
        var row = new DockPanel();
        var arrow = DayBoxIcons.Draw(DayBoxIcons.External, 13, "MutedBrush");
        arrow.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(arrow, Dock.Right);
        row.Children.Add(arrow);
        var badge = DayBoxIcons.Badge(claude ? DayBoxIcons.Spark : DayBoxIcons.Code);
        badge.Width = badge.Height = 22;
        badge.Margin = new Thickness(0, 0, 7, 0);
        row.Children.Add(badge);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = session.Title, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
        if (detailed && (session.Active || latestResponse))
        {
            var state = Detail(stateLabel);
            state.Margin = new Thickness(0);
            state.FontSize = 10;
            if (session.Active) state.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
            text.Children.Add(state);
        }
        row.Children.Add(text);
        button.Content = row;
        button.ToolTip = $"{session.Title} · {time:M/d HH:mm}\n{session.Folder}";
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        sessionRow.Children.Add(button);
        if (claude) return sessionRow;

        var menu = new ContextMenu();
        var terminal = new MenuItem { Header = "터미널에서 열기" };
        terminal.Click += (_, _) => OpenAgent(executable, session, claude: false);
        menu.Items.Add(terminal);
        button.ContextMenu = menu;
        var more = new Button { Content = new TextBlock { Text = "⋯", FontSize = 18 },
            Width = 32, MinHeight = 32, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(0),
            ToolTip = "세션 열기 옵션" };
        AutomationProperties.SetName(more, $"{session.Title} 세션 열기 옵션");
        more.Click += (_, _) =>
        {
            menu.PlacementTarget = more;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        };
        button.ContextMenuOpening += (_, _) =>
        {
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.MousePoint;
        };
        sessionRow.ColumnDefinitions.Add(new ColumnDefinition());
        sessionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(more, 1);
        sessionRow.Children.Add(more);
        return sessionRow;
    }

    private static void OpenCodexSession(string? executable, AgentSession session, Window? owner)
    {
        try { AgentExecutables.OpenCodexDesktop(session.Id); }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            var body = new StackPanel { Margin = new Thickness(18) };
            var (window, _) = CalendarDialogs.CreateWindow("Codex Desktop을 열 수 없습니다", body, 410, owner);
            body.Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap });
            CalendarDialogs.AddActions(body, window, "터미널에서 열기", () => window.DialogResult = true);
            if (window.ShowDialog() == true) OpenAgent(executable, session, claude: false);
        }
    }

    private static void OpenAgent(string? executable, AgentSession session, bool claude)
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
