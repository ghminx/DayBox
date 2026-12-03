using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DayBox;

internal sealed class ProcessWidget : Border
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer actionStatusTimer = new();
    private readonly StackPanel rows = new();
    private readonly TextBlock summary = Label("측정 중…", 11, "MutedBrush");
    private readonly TextBlock status = CalendarDialogs.ErrorText();
    private readonly (RadioButton Button, TextBlock Heading, TextBlock Usage) cpuHeading = SortButton("CPU", selected: true);
    private readonly (RadioButton Button, TextBlock Heading, TextBlock Usage) memoryHeading = SortButton("메모리", selected: false);
    // 공통 입력 템플릿의 테두리와 스크롤 영역에 중복 적용되는 가로 여백 보정
    private readonly TextBox search = new() { FontSize = 12, MinHeight = 30,
        Padding = new Thickness(12.5, 3, 15, 3), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly Dictionary<string, (string? Name, string? Publisher, ImageSource? Icon)> appPresentation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Button> rowButtons = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> expanded = new(StringComparer.OrdinalIgnoreCase);
    private WindowsProcessSampler? sampler;
    private WindowsResourceSampler? resources;
    private ProcessGroup[] snapshot = [];
    private bool sortMemory, refreshing, operating;
    private ContextMenu? openMenu;

    internal ProcessWidget()
    {
        SetResourceReference(StyleProperty, "PanelCard");
        var content = new DockPanel();
        Child = content;
        var title = DayBoxIcons.WidgetLabel("프로세스", DayBoxIcons.Metrics, HomeWidgetKind.Processes);
        DockPanel.SetDock(title, Dock.Top);
        content.Children.Add(title);

        var searchRow = CreateSearchRow();
        DockPanel.SetDock(searchRow, Dock.Top);
        content.Children.Add(searchRow);
        summary.Margin = new Thickness(0, 1, 0, 5);
        DockPanel.SetDock(summary, Dock.Top);
        content.Children.Add(summary);
        cpuHeading.Button.Checked += (_, _) => ChangeSort(false);
        memoryHeading.Button.Checked += (_, _) => ChangeSort(true);
        var appColumn = Label("앱", 11, "MutedBrush");
        appColumn.Margin = new Thickness(4, 0, 0, 0);
        var header = MakeRow(appColumn, cpuHeading.Button, memoryHeading.Button, null, compact: true);
        DockPanel.SetDock(header, Dock.Top);
        content.Children.Add(header);
        status.FontSize = 11;
        status.Margin = new Thickness(0, 5, 0, 0);
        status.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(status, Dock.Bottom);
        content.Children.Add(status);
        var scroll = new ScrollViewer { Content = rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        scroll.ScrollChanged += (_, _) =>
        {
            if (scroll.ViewportWidth <= 0) return;
            var margin = new Thickness(0, 1, Math.Max(0, scroll.ActualWidth - scroll.ViewportWidth), 1);
            if (header.Margin != margin) header.Margin = margin;
        };
        AutomationProperties.SetName(scroll, "앱별 사용량");
        content.Children.Add(scroll);
        search.TextChanged += (_, _) =>
        {
            if (openMenu is { } menu) menu.IsOpen = false;
            RenderRows();
            scroll.ScrollToTop();
        };
        timer.Tick += async (_, _) => await RefreshAsync();
        actionStatusTimer.Tick += (_, _) =>
        {
            actionStatusTimer.Stop();
            status.Text = "";
            status.Visibility = Visibility.Collapsed;
        };
        SizeChanged += (_, e) =>
        {
            if ((e.PreviousSize.Width < 320) == (e.NewSize.Width < 320) &&
                (e.PreviousSize.Width < 245) == (e.NewSize.Width < 245)) return;
            SetRowWidths(header, e.NewSize.Width < 320);
            RenderRows();
        };
    }

    private Grid CreateSearchRow()
    {
        const string hint = "앱 이름, 게시자 또는 PID";
        AutomationProperties.SetName(search, "프로세스 검색");
        AutomationProperties.SetHelpText(search, hint);
        var row = new Grid { Margin = new Thickness(0, 4, 0, 6) };
        row.Children.Add(search);
        var icon = DayBoxIcons.Draw("M16 10.5a5.5 5.5 0 1 1-11 0 5.5 5.5 0 1 1 11 0 M15 15l5 5", 14, "MutedBrush");
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        icon.Margin = new Thickness(8, 0, 0, 0);
        icon.IsHitTestVisible = false;
        row.Children.Add(icon);
        var placeholder = Label(hint, 12, "MutedBrush");
        placeholder.Margin = new Thickness(28, 0, 30, 0);
        placeholder.IsHitTestVisible = false;
        row.Children.Add(placeholder);
        var clear = CalendarDialogs.DialogButton("", () => { search.Clear(); search.Focus(); });
        clear.Content = DayBoxIcons.Draw(DayBoxIcons.Close, 12);
        clear.Width = clear.Height = 24;
        clear.MinWidth = clear.MinHeight = 0;
        clear.Padding = new Thickness(0);
        clear.Margin = new Thickness(0, 0, 3, 0);
        clear.HorizontalAlignment = HorizontalAlignment.Right;
        clear.VerticalAlignment = VerticalAlignment.Center;
        clear.ToolTip = "검색 지우기";
        clear.Visibility = Visibility.Collapsed;
        AutomationProperties.SetName(clear, "검색 지우기");
        row.Children.Add(clear);
        search.TextChanged += (_, _) =>
        {
            placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = search.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        };
        return row;
    }

    internal void SetActive(bool active)
    {
        if (active == (sampler is not null)) return;
        if (active)
        {
            sampler = new WindowsProcessSampler();
            resources = new WindowsResourceSampler(PcMetric.Cpu | PcMetric.Ram);
            timer.Start();
            _ = RefreshAsync();
        }
        else
        {
            timer.Stop();
            sampler = null;
            resources?.Dispose();
            resources = null;
            if (openMenu is { } menu) menu.IsOpen = false;
        }
    }

    private async Task RefreshAsync()
    {
        if (sampler is not { } current || refreshing || operating || openMenu is not null) return;
        refreshing = true;
        try
        {
            var known = appPresentation.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var result = await Task.Run(() =>
            {
                var groups = current.Read();
                var loaded = new Dictionary<string, (string?, string?, ImageSource?)>(StringComparer.OrdinalIgnoreCase);
                foreach (var group in groups)
                {
                    if (System.Threading.Volatile.Read(ref sampler) != current) break;
                    if (known.Contains(group.Key)) continue;
                    var appIcon = group.AppId is { } appId ? DeckIconImage.Read(DeckIconImage.FromInstalledApp(appId)) : null;
                    if (appIcon is null && group.Path is { } path) appIcon = DeckIconImage.Read(DeckIconImage.FromProgram(path));
                    var (name, publisher) = ReadInstalledAppMetadata(group.AppId);
                    loaded[group.Key] = (name, publisher, appIcon);
                }
                return (groups, loaded);
            });
            if (sampler != current) return;
            foreach (var (key, presentation) in result.loaded) appPresentation[key] = presentation;
            snapshot = result.groups;
            if (resources is { } activeResources) ShowUsage(activeResources.Read());
            if (openMenu is null && !operating) RenderRows();
        }
        catch (Win32Exception)
        {
            if (sampler == current && snapshot.Length == 0) summary.Text = "프로세스를 읽을 수 없습니다.";
        }
        finally { refreshing = false; }
    }

    private void ShowUsage(PcResourceSnapshot usage)
    {
        cpuHeading.Usage.Text = usage.Cpu is { } cpu ? $"{cpu:0}%" : "—";
        memoryHeading.Usage.Text = usage.RamUsed is { } used && usage.RamTotal is > 0 and { } total
            ? $"{100d * used / total:0}%" : "—";
        AutomationProperties.SetHelpText(cpuHeading.Button, $"시스템 전체 CPU 사용률 {cpuHeading.Usage.Text}");
        AutomationProperties.SetHelpText(memoryHeading.Button, $"시스템 전체 메모리 사용률 {memoryHeading.Usage.Text}");
    }

    private static (string? Name, string? Publisher) ReadInstalledAppMetadata(string? appId)
    {
        if (appId is null) return (null, null);
        string? name = null;
        try
        {
            var app = Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(appId);
            name = app?.DisplayInfo.DisplayName;
            return (name, app?.Package?.PublisherDisplayName);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or COMException or UnauthorizedAccessException) { return (name, null); }
    }

    private void ChangeSort(bool memory)
    {
        sortMemory = memory;
        cpuHeading.Heading.Text = memory ? "CPU" : "CPU ↓";
        memoryHeading.Heading.Text = memory ? "메모리 ↓" : "메모리";
        RenderRows();
    }

    private void RenderRows()
    {
        if (openMenu is not null || operating) return;
        var focused = Keyboard.FocusedElement is Button { Tag: string key } button && IsAncestorOf(button) ? key : null;
        var query = search.Text.Trim();
        var pidText = query.StartsWith("PID ", StringComparison.OrdinalIgnoreCase) ? query.AsSpan(4).Trim() : query.AsSpan();
        int? pid = int.TryParse(pidText, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
        var ordered = (sortMemory ? snapshot.OrderByDescending(app => app.Memory) : snapshot.OrderByDescending(app => app.Cpu))
            .ThenBy(app => appPresentation.GetValueOrDefault(app.Key).Name ?? app.Name, StringComparer.CurrentCultureIgnoreCase);
        var compact = ActualWidth < 320;
        var peakCpu = Math.Max(0.1, snapshot.Select(app => app.Cpu ?? 0).DefaultIfEmpty().Max());
        var peakMemory = Math.Max(1, snapshot.Select(app => app.Memory ?? 0).DefaultIfEmpty().Max());
        rows.Children.Clear();
        rowButtons.Clear();
        if (snapshot.Length != 0)
            summary.Text = $"{snapshot.Length}개 앱 · {snapshot.Sum(app => app.Processes.Length)}개 프로세스";
        foreach (var app in ordered)
        {
            var presentation = appPresentation.GetValueOrDefault(app.Key);
            var appName = presentation.Name ?? app.Name;
            if (pid is int id && !app.Processes.Any(process => process.Target.Id == id)) continue;
            if (pid is null && query.Length != 0 && !MatchesSearch(app, query, appName, presentation.Publisher ?? app.Publisher)) continue;
            var targets = app.Processes.Select(process => process.Target).ToArray();
            var isExpanded = pid is not null || expanded.Contains(app.Key);
            var caption = new DockPanel();
            if (ActualWidth >= 245)
            {
                var glyph = DayBoxIcons.Draw(DayBoxIcons.Right, 10, "MutedBrush");
                if (isExpanded) glyph.LayoutTransform = new RotateTransform(90);
                glyph.Margin = new Thickness(0, 0, 4, 0);
                caption.Children.Add(glyph);
            }
            if (presentation.Icon is { } source)
                caption.Children.Add(new Image { Source = source, Width = 22, Height = 22, Margin = new Thickness(0, 0, 6, 0) });
            else
            {
                var fallback = DayBoxIcons.Draw(DayBoxIcons.Monitor, 18, "MutedBrush");
                fallback.Margin = new Thickness(0, 0, 6, 0);
                caption.Children.Add(fallback);
            }
            var name = Label(appName, 12, "TextBrush");
            if (targets.Length > 1)
            {
                var count = new Run($"  ×{targets.Length}") { FontSize = 10 };
                count.SetResourceReference(TextElement.ForegroundProperty, "MutedBrush");
                name.Inlines.Add(count);
            }
            caption.Children.Add(name);
            var expand = CalendarDialogs.DialogButton("", () =>
            {
                if (!expanded.Remove(app.Key)) expanded.Add(app.Key);
                RenderRows();
            });
            expand.Content = caption;
            expand.Tag = app.Key + "|expand";
            expand.Padding = new Thickness(2);
            expand.MinHeight = 29;
            expand.Margin = new Thickness(0);
            expand.IsEnabled = pid is null;
            expand.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            expand.Background = Brushes.Transparent;
            expand.BorderBrush = Brushes.Transparent;
            expand.ToolTip = appName;
            AutomationProperties.SetName(expand, $"{appName} 프로세스 {targets.Length}개 {(isExpanded ? "접기" : "펼치기")}");
            rowButtons[(string)expand.Tag] = expand;
            var menu = pid is null ? ActionsButton(app.Key + "|menu", appName, targets) : null;
            rows.Children.Add(MakeRow(expand, Metric(Cpu(app.Cpu), sortMemory ? 0 : (app.Cpu ?? 0) / peakCpu, "FocusBrush"),
                Metric(Memory(app.Memory), sortMemory ? (double)(app.Memory ?? 0) / peakMemory : 0, "SuccessBrush"), menu, compact));
            if (!isExpanded) continue;
            foreach (var process in app.Processes)
            {
                if (pid is int selectedPid && process.Target.Id != selectedPid) continue;
                var label = Label($"PID {process.Target.Id}", 11, "MutedBrush");
                label.Margin = new Thickness(19, 0, 0, 0);
                var item = ActionsButton($"{app.Key}|{process.Target.Id}", $"{appName} · PID {process.Target.Id}", [process.Target]);
                rows.Children.Add(MakeRow(label, Metric(Cpu(process.Cpu)), Metric(Memory(process.Memory)), item, compact));
            }
        }
        if (query.Length != 0 && rows.Children.Count == 0)
            rows.Children.Add(Label("검색 결과가 없습니다.", 11, "MutedBrush"));
        if (focused is not null && rowButtons.TryGetValue(focused, out var replacement)) replacement.Focus();
    }

    private static bool MatchesSearch(ProcessGroup app, string query, string name, string? publisher) =>
        name.Contains(query, StringComparison.CurrentCultureIgnoreCase) || app.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
        publisher?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true ||
        app.Processes.Any(process => process.Target.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(process.Target.Path)?.Contains(query, StringComparison.OrdinalIgnoreCase) == true);

    private Button ActionsButton(string key, string name, ProcessTarget[] targets)
    {
        var protectedTarget = targets.All(WindowsProcessSampler.IsProtected);
        var button = new Button { Content = "⋯" };
        button.Tag = key;
        button.Padding = new Thickness(2);
        button.MinHeight = 27;
        button.Margin = new Thickness(3, 0, 0, 0);
        button.ToolTip = protectedTarget ? "시스템 또는 보호된 프로세스입니다." : $"{name} 작업";
        button.IsEnabled = !protectedTarget;
        ToolTipService.SetShowOnDisabled(button, true);
        AutomationProperties.SetName(button, $"{name} 작업");
        rowButtons[key] = button;
        if (protectedTarget) return button;

        var menu = new ContextMenu { Placement = PlacementMode.Bottom, PlacementTarget = button };
        var canClose = targets.Any(target => target.HasWindow && !WindowsProcessSampler.IsProtected(target));
        var close = new MenuItem { Header = "앱 닫기", IsEnabled = canClose, ToolTip = canClose ? null : "닫을 기본 창이 없습니다." };
        ToolTipService.SetShowOnDisabled(close, true);
        close.Click += async (_, _) => await RunActionAsync(name, targets.Where(target => target.HasWindow).ToArray(), false);
        var end = new MenuItem { Header = "작업 끝내기" };
        end.Click += async (_, _) => await RunActionAsync(name, targets, true);
        menu.Items.Add(close);
        menu.Items.Add(end);
        menu.Opened += (_, _) => openMenu = menu;
        menu.Closed += (_, _) => { if (openMenu == menu) openMenu = null; };
        button.ContextMenu = menu;
        button.Click += (_, _) => { if (!operating) menu.IsOpen = true; };
        return button;
    }

    private async Task RunActionAsync(string name, ProcessTarget[] targets, bool force)
    {
        if (sampler is null || operating) return;
        var allowed = targets.Where(target => !WindowsProcessSampler.IsProtected(target)).ToArray();
        if (allowed.Length == 0) return;
        operating = true;
        try
        {
            if (force && !CalendarDialogs.Confirm("작업 끝내기",
                $"{name} 프로세스 {allowed.Length}개를 끝낼까요? 저장하지 않은 작업이 사라질 수 있습니다.", "작업 끝내기")) return;
            var results = await Task.Run(() => allowed.Select(target => WindowsProcessSampler.Act(target, force)).ToArray());
            var parts = results.GroupBy(result => result).Select(group => $"{group.Key switch
            {
                ProcessActionResult.Requested => force ? "종료 요청" : "닫기 요청",
                ProcessActionResult.Exited => "이미 종료됨",
                ProcessActionResult.Protected => "보호됨",
                ProcessActionResult.NoWindow => "닫을 창 없음",
                _ => "Windows 권한으로 처리할 수 없음"
            }} {group.Count()}개");
            ShowActionStatus($"{name} · {string.Join(" · ", parts)}",
                results.Any(result => result is not (ProcessActionResult.Requested or ProcessActionResult.Exited)));
        }
        finally { operating = false; }
        await RefreshAsync();
    }

    private void ShowActionStatus(string message, bool error)
    {
        actionStatusTimer.Stop();
        status.Text = message;
        status.SetResourceReference(TextBlock.ForegroundProperty, error ? "ErrorBrush" : "MutedBrush");
        status.Visibility = Visibility.Visible;
        actionStatusTimer.Interval = TimeSpan.FromSeconds(error ? 7 : 4);
        actionStatusTimer.Start();
    }

    private static (RadioButton Button, TextBlock Heading, TextBlock Usage) SortButton(string label, bool selected)
    {
        var heading = Label(selected ? $"{label} ↓" : label, 10, "MutedBrush");
        var usage = Label("—", 14, "TextBrush");
        heading.TextAlignment = usage.TextAlignment = TextAlignment.Right;
        usage.FontWeight = FontWeights.Bold;
        var content = new StackPanel();
        content.Children.Add(usage);
        content.Children.Add(heading);
        var button = new RadioButton { Content = content, IsChecked = selected, GroupName = "ProcessSort",
            FontSize = 11, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            ToolTip = $"시스템 전체 {label} 사용률 · 앱을 사용량 순으로 정렬" };
        AutomationProperties.SetName(button, $"{label} 사용량 순으로 정렬");
        button.SetResourceReference(StyleProperty, "ThemeSegmentButton");
        return (button, heading, usage);
    }

    private static Grid MakeRow(FrameworkElement name, FrameworkElement cpu, FrameworkElement memory, Button? action, bool compact)
    {
        var row = new Grid { MinHeight = 28, Margin = new Thickness(0, 1, 0, 1) };
        for (var column = 0; column < 4; column++) row.ColumnDefinitions.Add(new ColumnDefinition());
        SetRowWidths(row, compact);
        Add(name, 0);
        Add(cpu, 1);
        Add(memory, 2);
        if (action is not null) Add(action, 3);
        return row;

        void Add(FrameworkElement child, int column)
        {
            Grid.SetColumn(child, column);
            row.Children.Add(child);
        }
    }

    private static void SetRowWidths(Grid row, bool compact)
    {
        row.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
        row.ColumnDefinitions[1].Width = new GridLength(compact ? 54 : 78);
        row.ColumnDefinitions[2].Width = new GridLength(compact ? 67 : 94);
        row.ColumnDefinitions[3].Width = new GridLength(32);
    }

    private static Border Metric(string text, double ratio = 0, string brush = "FocusBrush")
    {
        var label = Label(text, 11, "TextBrush");
        label.TextAlignment = TextAlignment.Right;
        var cell = new Border { Child = label, CornerRadius = new CornerRadius(5), Padding = new Thickness(0, 0, 9, 0),
            Margin = new Thickness(2, 1, 0, 1) };
        if (ratio > 0 && App.ThemeBrush(brush) is SolidColorBrush tint)
            cell.Background = new SolidColorBrush(tint.Color) { Opacity = .05 + .18 * Math.Clamp(ratio, 0, 1) };
        return cell;
    }

    private static TextBlock Label(string text, double size, string brush)
    {
        var label = new TextBlock { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis };
        label.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return label;
    }

    private static string Cpu(double? value) => value is { } measured ? $"{measured:0.0}%" : "—";
    private static string Memory(long? value) => value switch
    {
        null => "—",
        >= 1L << 30 => $"{value / (double)(1L << 30):0.0} GB",
        _ => $"{value / (double)(1L << 20):0} MB"
    };
}
