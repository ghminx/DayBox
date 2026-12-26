using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DayBox;

internal sealed partial class HomeAssistantWidget : Border
{
    private const string ThermometerIcon = "M10 14V5a2 2 0 0 1 4 0v9a4 4 0 1 1-4 0z M12 11v6";
    private const string HumidityIcon = "M12 3c3 4 6 7.4 6 11a6 6 0 0 1-12 0c0-3.6 3-7 6-11z";
    private const string LightIcon = "M9 18v-2c0-2-3-3-3-7a6 6 0 1 1 12 0c0 4-3 5-3 7v2z M10 21h4";
    private readonly string profilePath;
    private readonly Button add;
    private readonly Button layout;
    private readonly Button refresh;
    private readonly FrameworkElement refreshGlyph;
    private readonly ProgressBar refreshSpinner = new() { Width = 15, Height = 15, Visibility = Visibility.Collapsed };
    private readonly Button connectButton;
    private readonly StackPanel content = new();
    private readonly Grid dashboard = new();
    private readonly Grid dashboardLayer = new();
    private readonly Canvas editOverlay = new() { IsHitTestVisible = false };
    private readonly ScrollViewer dashboardScroll;
    private readonly DockPanel widgetHeader = new() { Margin = new Thickness(0, 0, 0, 6) };
    private readonly StackPanel editToolbar = new() { Visibility = Visibility.Collapsed };
    private readonly StackPanel primaryTools = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock status = Label("", true);
    private readonly Ellipse connectionDot = new() { Width = 7, Height = 7 };
    private readonly Border connectionStatus = new() { Width = 22, Height = 26, Background = Brushes.Transparent };
    private string connectionSummary = "";
    private string connectionDetails = "";
    private string? machineStartNotice;
    private DateTime bootingUntil;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(8) };
    private HomeAssistantClient? client;
    private Dictionary<string, HomeAssistantEntity> entities = new(StringComparer.Ordinal);
    private HomeAssistantDeviceRegistry? deviceRegistry;
    private bool registryRequested;
    private HomeAssistantTile[] selection = [];
    private HomeAssistantCard[]? savedCards;
    private Guid? selectionTab;
    private Action<HomeAssistantTile[], HomeAssistantCard[]?>? saveSelection;
    private CancellationTokenSource? request;
    private bool available;
    private bool acting;
    private bool active;
    private bool wide;
    private string? renderedState;
    private const string HouseIcon = DayBoxIcons.House;
    public event Action? ContentChanged;

    internal HomeAssistantWidget(string path)
    {
        profilePath = path;
        SetResourceReference(StyleProperty, "PanelCard");
        refresh = IconControl("연결 상태 새로고침", DayBoxIcons.Refresh, async () => await RefreshAsync(manual: true));
        refreshGlyph = (FrameworkElement)refresh.Content;
        refreshSpinner.SetResourceReference(StyleProperty, "UpdateSpinner");
        refreshSpinner.SetResourceReference(Control.ForegroundProperty, "AccentBrush");
        ToolTipService.SetShowOnDisabled(refresh, true);
        var refreshDisplay = new Grid();
        refresh.Content = null;
        refreshDisplay.Children.Add(refreshGlyph);
        refreshDisplay.Children.Add(refreshSpinner);
        refresh.Content = refreshDisplay;
        var settings = IconControl("연결 설정", "M4 7h16M4 17h16M8 4v6m8 4v6", ShowConnection);
        layout = IconControl("배치 편집", "M12 3v18M3 12h18M9 6l3-3 3 3m-6 12 3 3 3-3M6 9l-3 3 3 3m12-6 3 3-3 3", StartCardEditing);
        add = IconControl("기기 추가", DayBoxIcons.Plus, ShowDevices);
        foreach (var button in new[] { refresh, settings, layout, add })
        {
            button.MinWidth = 0;
            button.Width = button.Height = 34;
            button.Margin = new Thickness(4, 0, 0, 0);
            primaryTools.Children.Add(button);
        }
        DockPanel.SetDock(primaryTools, Dock.Right);
        widgetHeader.Children.Add(primaryTools);
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(DayBoxIcons.WidgetLabel("Home Assistant", HouseIcon, HomeWidgetKind.HomeAssistant));
        connectionDot.HorizontalAlignment = HorizontalAlignment.Center;
        connectionDot.VerticalAlignment = VerticalAlignment.Center;
        connectionStatus.Child = connectionDot;
        title.Children.Add(connectionStatus);
        widgetHeader.Children.Add(title);
        var shell = new DockPanel();
        DockPanel.SetDock(widgetHeader, Dock.Top);
        shell.Children.Add(widgetHeader);
        DockPanel.SetDock(editToolbar, Dock.Top);
        shell.Children.Add(editToolbar);
        status.Margin = new Thickness(0, 3, 0, 8);
        content.Children.Add(status);
        connectButton = CalendarDialogs.DialogButton("연결", ShowConnection);
        connectButton.HorizontalAlignment = HorizontalAlignment.Left;
        content.Children.Add(connectButton);
        content.Children.Add(dashboard);
        dashboardScroll = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        dashboardLayer.Children.Add(dashboardScroll);
        dashboardLayer.Children.Add(editOverlay);
        shell.Children.Add(dashboardLayer);
        Child = shell;
        InitializeCardEditor();
        try
        {
            client = HomeAssistantClient.Load(profilePath);
            ShowConnectionStatus(client is null ? "연결 설정 필요" : "연결 확인 대기 중", "MutedBrush");
        }
        catch (Exception ex) when (ConnectionError(ex))
        { ShowConnectionStatus(ex is InvalidDataException ? ex.Message : "연결 설정을 다시 입력하세요.", "ErrorBrush"); }
        timer.Tick += async (_, _) => await RefreshAsync();
        SizeChanged += (_, e) =>
        {
            var isWide = e.NewSize.Width >= 528;
            if (wide == isWide) return;
            wide = isWide;
            PlaceEditorActions();
            Render();
        };
        Render();
    }

    internal void SetSelection(Guid? tab, HomeAssistantTile[]? tiles, HomeAssistantCard[]? cards, Action<HomeAssistantTile[], HomeAssistantCard[]?> save)
    {
        if (selectionTab != tab) EndCardEditing(apply: false);
        saveSelection = save;
        selectionTab = tab;
        if (selection.SequenceEqual(tiles ?? []) && ReferenceEquals(savedCards, cards)) return;
        selection = tiles ?? [];
        savedCards = cards;
        Render();
    }

    internal void SetActive(bool value)
    {
        if (active == value) return;
        active = value;
        if (value) { timer.Start(); _ = RefreshAsync(); }
        else { timer.Stop(); request?.Cancel(); ShowRefreshProgress(false); EndCardEditing(apply: false); }
    }

    private async Task RefreshAsync(bool afterAction = false, bool manual = false)
    {
        if (!active || editor is not null || client is not { } source || !manual && request is { IsCancellationRequested: false } || acting && !afterAction ||
            !afterAction && Mouse.Captured is DependencyObject captured && IsAncestorOf(captured)) return;
        if (manual) request?.Cancel();
        using var read = new CancellationTokenSource();
        request = read;
        if (manual)
        {
            refresh.IsEnabled = false;
            ShowConnectionStatus("연결 확인 중…", "WidgetAmberBrush", inProgress: true);
        }
        try
        {
            var next = await source.ReadAsync(read.Token);
            if (read.IsCancellationRequested || client != source) return;
            var recovered = !available;
            var wasBooting = bootingUntil != default;
            var waitingForDevices = DateTime.UtcNow < bootingUntil && selection.Length > 0 &&
                !selection.Any(tile => next.TryGetValue(tile.EntityId, out var entity) && entity.State is not ("unknown" or "unavailable"));
            if (!waitingForDevices) bootingUntil = default;
            machineStartNotice = null;
            entities = next;
            available = true;
            status.Text = "";
            Render();
            if (manual || recovered || wasBooting)
                ShowConnectionStatus(waitingForDevices ? "서버 연결됨 · 기기 응답 기다리는 중…" : "서버 연결됨",
                    "SuccessBrush", inProgress: waitingForDevices);
            if (manual) await RefreshConnectionDetailsAsync(source, read.Token);
            if (deviceRegistry is null && !registryRequested && selection.Length != 0)
            {
                registryRequested = true;
                try
                {
                    var loaded = await source.ReadDeviceRegistryAsync(read.Token);
                    if (read.IsCancellationRequested || client != source) return;
                    deviceRegistry ??= loaded;
                    Render();
                }
                catch (Exception ex) when (ex is WebSocketException || ConnectionError(ex))
                {
                    if (read.IsCancellationRequested && client == source) registryRequested = false;
                }
            }
        }
        catch (OperationCanceledException) when (read.IsCancellationRequested) { }
        catch (Exception ex) when (ConnectionError(ex))
        {
            if (client != source || read.IsCancellationRequested) return;
            var readDetails = manual || available || connectionDetails.Length == 0;
            available = false;
            var summary = ex switch
            {
                InvalidDataException => ex.Message,
                HttpRequestException or OperationCanceledException => "서버 응답 없음",
                _ => "서버 상태를 읽지 못했습니다."
            };
            status.Text = "";
            Render();
            var noResponse = ex is HttpRequestException { StatusCode: null } or OperationCanceledException;
            if (noResponse && manual && source.BaseUri.IsLoopback)
            {
                machineStartNotice = null;
                await TryRecoverLocalMachineAsync(source.BaseUri, read.Token);
                if (read.IsCancellationRequested || client != source) return;
            }
            var booting = noResponse && DateTime.UtcNow < bootingUntil;
            if (noResponse && !booting && bootingUntil != default)
            {
                bootingUntil = default;
                machineStartNotice ??= "부팅 후 서버 응답 없음 · 새로고침으로 재시작 확인";
            }
            ShowConnectionStatus(booting ? "Home Assistant 부팅 중…" : noResponse ? machineStartNotice ?? summary : summary,
                booting ? "WidgetAmberBrush" : "ErrorBrush", readDetails ? "" : connectionDetails, booting);
            if (readDetails) await RefreshConnectionDetailsAsync(source, read.Token);
        }
        finally
        {
            if (request == read) request = null;
            if (manual) refresh.IsEnabled = true;
        }
    }

    private async Task TryRecoverLocalMachineAsync(Uri address, CancellationToken token)
    {
        try
        {
            if (HomeAssistantSetup.VirtualBoxExecutable() is not { } executable) return;
            var (machine, _) = await HomeAssistantSetup.FindVirtualMachineAsync(executable, token);
            if (machine?.State == "running" && address == HomeAssistantSetup.LocalAddress)
            {
                if (DateTime.UtcNow < bootingUntil) return;
                if (await HomeAssistantSetup.RunningSinceAsync(machine, token) is not { } since || token.IsCancellationRequested) return;
                var deadline = since.UtcDateTime.AddMinutes(2);
                if (DateTime.UtcNow < deadline)
                {
                    bootingUntil = deadline;
                    return;
                }
                machineStartNotice = "서버 응답 없음 · 새로고침으로 재시작 가능";
                ShowConnectionStatus(machineStartNotice, "ErrorBrush");
                if (!CalendarDialogs.Confirm("Home Assistant 재시작",
                    "Home Assistant가 응답하지 않습니다. 가상 머신을 강제로 재시작할까요? 저장하지 않은 작업은 사라질 수 있습니다.",
                    "재시작", Window.GetWindow(this))) return;
                ShowConnectionStatus("Home Assistant 재시작 중…", "WidgetAmberBrush", inProgress: true);
                if (await HomeAssistantSetup.RestartAsync(machine, since, token, HomeAssistantSetup.IsServerAsync))
                {
                    machineStartNotice = null;
                    bootingUntil = DateTime.UtcNow.AddMinutes(2);
                }
                else machineStartNotice = "재시작 생략 · 연결 상태 다시 확인 중";
                return;
            }
            if (machine?.CanStart != true) return;
            ShowConnectionStatus("Home Assistant 가상 머신 시작 중…", "WidgetAmberBrush", inProgress: true);
            try
            {
                if (!await HomeAssistantSetup.StartAsync(machine, token)) return;
            }
            catch (HomeAssistantSavedStateException ex)
            {
                if (token.IsCancellationRequested) return;
                machineStartNotice = "저장 상태 손상 · 처음부터 부팅 필요";
                ShowConnectionStatus(machineStartNotice, "ErrorBrush");
                if (!CalendarDialogs.Confirm("Home Assistant 처음부터 부팅",
                    "VirtualBox가 손상된 저장 상태를 읽지 못했습니다. 처음부터 부팅하면 가상 디스크의 설정과 데이터는 유지되지만 저장 당시 메모리에서 실행 중이던 작업은 이어지지 않습니다.",
                    "처음부터 부팅", Window.GetWindow(this))) return;
                ShowConnectionStatus("Home Assistant 가상 머신 시작 중…", "WidgetAmberBrush", inProgress: true);
                if (!await HomeAssistantSetup.ColdBootAsync(ex, token))
                {
                    machineStartNotice = "가상 머신 상태가 바뀌었습니다. 새로고침을 다시 눌러 주세요.";
                    return;
                }
            }
            machineStartNotice = null;
            bootingUntil = DateTime.UtcNow.AddMinutes(2);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (HomeAssistantSetup.IsSetupError(ex))
        {
            machineStartNotice = "가상 머신 시작 실패";
        }
    }

    private void ShowConnectionStatus(string summary, string brush, string details = "", bool inProgress = false)
    {
        connectionSummary = summary;
        connectionDot.SetResourceReference(Shape.FillProperty, brush);
        ShowRefreshProgress(inProgress);
        SetConnectionDetails(details);
    }

    private void ShowRefreshProgress(bool inProgress)
    {
        refreshSpinner.Visibility = inProgress ? Visibility.Visible : Visibility.Collapsed;
        refreshGlyph.Visibility = inProgress ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetConnectionDetails(string details)
    {
        connectionDetails = details;
        var tooltip = details.Length == 0 ? connectionSummary : $"{connectionSummary}\n{details}";
        connectionStatus.ToolTip = tooltip;
        refresh.ToolTip = $"연결 상태 새로고침\n{tooltip}";
        AutomationProperties.SetHelpText(refresh, tooltip);
    }

    private async Task RefreshConnectionDetailsAsync(HomeAssistantClient source, CancellationToken token)
    {
        var serverAvailable = available;
        var bridgeTask = Task.Run(() =>
        {
            try
            {
                if (!WindowsBluetoothBridge.IsInstalled) return "설치 안 됨";
                var (running, connected, processRunning) = WindowsBluetoothBridge.ReadStatus();
                if (connected && running) return "실행 중 · 연결됨";
                if (running) return serverAvailable ? "실행 중 · 연결 안 됨" : "실행 중 · 연결 확인 불가";
                return processRunning ? "실행 중 · 상태 확인 불가" : "중지됨";
            }
            catch (Exception ex) when (HomeAssistantSetup.IsSetupError(ex)) { return "상태 확인 불가"; }
        });
        var machine = "외부 서버";
        if (source.BaseUri.IsLoopback)
        {
            try
            {
                if (HomeAssistantSetup.VirtualBoxExecutable() is { } executable)
                {
                    var (vm, multiple) = await HomeAssistantSetup.FindVirtualMachineAsync(executable, token);
                    machine = vm?.State switch
                    {
                        "running" => "실행 중",
                        "starting" or "restoring" => "시작 중",
                        "paused" => "일시정지",
                        "poweroff" or "saved" or "aborted" => "중지됨",
                        "aborted-saved" => "저장 상태 복원 실패",
                        _ => multiple ? "여러 대 등록됨" : vm is null ? "등록된 가상 머신 없음" : "상태 확인 불가"
                    };
                }
                else machine = "VirtualBox 없음";
            }
            catch (Exception ex) when (HomeAssistantSetup.IsSetupError(ex)) { machine = "상태 확인 불가"; }
        }
        var bridge = await bridgeTask;
        if (token.IsCancellationRequested || client != source) return;
        SetConnectionDetails($"가상 머신 · {machine}\n미니빅 브리지 · {bridge}");
    }

    private void ShowConnection()
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var address = CalendarDialogs.Input(client?.BaseUri.AbsoluteUri ?? HomeAssistantSetup.LocalAddress.AbsoluteUri, height: 34);
        address.Margin = new Thickness(0, 4, 0, 4);
        var addressHint = Label("다른 기기의 Home Assistant에는 HTTPS 주소를 사용하세요.", true);
        addressHint.FontSize = 12;
        addressHint.Margin = new Thickness(0, 0, 0, 10);
        var token = new PasswordBox { Margin = new Thickness(0, 4, 0, 10) };
        address.TextChanged += (_, _) => token.Clear();
        AutomationProperties.SetName(address, "서버 주소");
        AutomationProperties.SetName(token, "장기 액세스 토큰");
        var setup = new StackPanel();
        if (client is null) form.Children.Add(setup);
        form.Children.Add(Label("서버 주소"));
        form.Children.Add(address);
        form.Children.Add(addressHint);
        form.Children.Add(Label("장기 액세스 토큰"));
        form.Children.Add(token);
        var (window, error) = CalendarDialogs.CreateWindow("Home Assistant 연결", form, 470, Window.GetWindow(this));
        var tokenHelp = CalendarDialogs.DialogButton("토큰 발급 화면 열기", () =>
        {
            error.Visibility = Visibility.Visible;
            error.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
            try
            {
                var profile = new Uri(HomeAssistantClient.ParseAddress(address.Text), "profile/security");
                if (TryOpenSetupPage(profile, error)) error.Visibility = Visibility.Collapsed;
            }
            catch (InvalidDataException ex) { error.Text = ex.Message; }
        });
        tokenHelp.HorizontalAlignment = HorizontalAlignment.Left;
        form.Children.Add(tokenHelp);
        var tokenHint = Label(client is null
            ? "Home Assistant에 로그인한 뒤 프로필 → 보안 → 장기 액세스 토큰에서 토큰을 만들고 붙여넣으세요."
            : "같은 서버 주소에서 토큰 입력을 비워 두면 저장된 토큰을 사용합니다.", true);
        tokenHint.Margin = new Thickness(0, 4, 0, 0);
        form.Children.Add(tokenHint);
        error.Margin = new Thickness(0, 0, 0, 8);
        error.Visibility = Visibility.Collapsed;
        form.Children.Add(error);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = CalendarDialogs.DialogButton("취소", window.Close);
        var connect = new Button { Content = "연결", IsDefault = true, MinWidth = 64, Margin = new Thickness(4, 8, 0, 0) };
        connect.SetResourceReference(StyleProperty, "PrimaryButton");
        actions.Children.Add(cancel);
        actions.Children.Add(connect);
        form.Children.Add(actions);

        using var lifetime = new CancellationTokenSource();
        window.Closed += (_, _) => lifetime.Cancel();
        if (client is null) InitializeServerSetup(window, address, setup, lifetime.Token);
        connect.Click += async (_, _) =>
        {
            address.IsEnabled = token.IsEnabled = connect.IsEnabled = false;
            error.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
            error.Visibility = Visibility.Visible;
            error.Text = "연결 확인 중…";
            try
            {
                var server = HomeAssistantClient.ParseAddress(address.Text);
                var credential = token.Password.Length == 0 && client?.BaseUri == server ? client.Token : token.Password;
                var candidate = HomeAssistantClient.FromInput(server.AbsoluteUri, credential);
                var data = await candidate.ReadAsync(lifetime.Token);
                if (lifetime.IsCancellationRequested) return;
                candidate.Save(profilePath);
                request?.Cancel();
                client = candidate;
                deviceRegistry = null;
                registryRequested = false;
                entities = data;
                available = true;
                status.Text = "";
                ShowConnectionStatus("서버 연결됨", "SuccessBrush");
                Render();
                window.Close();
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception ex) when (ConnectionError(ex))
            {
                error.SetResourceReference(TextBlock.ForegroundProperty, "ErrorBrush");
                error.Text = ex is HttpRequestException or OperationCanceledException
                    ? "Home Assistant에 연결할 수 없습니다. 브라우저에서 서버 주소가 열리는지 확인하세요."
                    : Message(ex);
            }
            finally { address.IsEnabled = token.IsEnabled = connect.IsEnabled = true; }
        };
        window.ShowDialog();
    }

    private void ShowDevices()
    {
        if (client is not { } source || saveSelection is not { } save) return;
        var editing = editor;
        var selected = (editing?.Tiles ?? selection).ToList();
        var form = new StackPanel { Margin = new Thickness(18) };
        var search = new TextBox { Margin = new Thickness(0, 4, 0, 8) };
        var showSystem = new CheckBox { Content = "시스템 항목 표시", VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(search, "기기 검색");
        var listTools = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var rows = new StackPanel();
        form.Children.Add(Label("기기 검색"));
        form.Children.Add(search);
        form.Children.Add(listTools);
        form.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        var (window, error) = CalendarDialogs.CreateWindow("기기 목록", form, 525, Window.GetWindow(this));
        form.Children.Add(error);
        var items = entities;
        var inventoryKnown = available || items.Count > 0;
        var registry = deviceRegistry;
        var expandedDevices = new HashSet<string>(StringComparer.Ordinal);
        var listReady = false;
        using var lifetime = new CancellationTokenSource();
        window.Closed += (_, _) => lifetime.Cancel();
        var registration = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
        var footer = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition());
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(registration);
        var actions = CalendarDialogs.AddActions(footer, window, "적용", () =>
        {
            if (selected.Count(tile => tile.Content != HomeAssistantTileContent.Readings) > HomeAssistantTile.Limit) { error.Text = $"기기는 최대 {HomeAssistantTile.Limit}개까지 선택할 수 있습니다."; return; }
            var ordered = selection.Length == 0 ? selected.OrderBy(tile =>
            {
                if (!entities.TryGetValue(tile.EntityId, out var entity)) return 2;
                if (IsSummary(tile, entity)) return 0;
                return entity.Domain == "climate" ? 1 : 2;
            }) : (IEnumerable<HomeAssistantTile>)selected;
            if (CalendarDialogs.TrySave(error, () =>
            {
                var tiles = ordered.ToArray();
                if (editing is null) save(tiles, savedCards is null ? null : ResolveCards(tiles, savedCards));
                else
                {
                    editing.Tiles = tiles;
                    editing.Cards = ResolveCards(tiles, editing.Cards);
                    DrawCards(editing.Cards);
                }
            })) window.Close();
        });
        Grid.SetColumn(actions, 1);
        actions.VerticalAlignment = VerticalAlignment.Bottom;
        var apply = (Button)actions.Children[1];
        form.Children.Add(footer);

        var refresh = CalendarDialogs.DialogButton("목록 갱신", async () => await LoadAsync());
        DayBoxIcons.SetButtonLabel(refresh, "목록 갱신", DayBoxIcons.Refresh);
        refresh.Margin = new Thickness(4, 0, 0, 0);
        DockPanel.SetDock(refresh, Dock.Right);
        listTools.Children.Add(refresh);
        listTools.Children.Add(showSystem);
        var addDevice = CalendarDialogs.DialogButton("기기 추가", async () =>
        {
            if (ShowRegistrationOptions(window, source)) await LoadAsync();
        });
        DayBoxIcons.SetButtonLabel(addDevice, "기기 추가", DayBoxIcons.Plus);
        addDevice.Margin = new Thickness(0, 8, 0, 0);
        registration.Children.Add(addDevice);

        search.TextChanged += (_, _) => RenderRows();
        showSystem.Checked += (_, _) => RenderRows();
        showSystem.Unchecked += (_, _) => RenderRows();
        window.Loaded += async (_, _) => await LoadAsync();
        rows.Children.Add(Label("기기 목록을 불러오는 중입니다.", true));
        window.ShowDialog();

        async Task LoadAsync()
        {
            registration.IsEnabled = listTools.IsEnabled = apply.IsEnabled = false;
            try
            {
                items = await source.ReadAsync(lifetime.Token);
                if (lifetime.IsCancellationRequested || client != source) return;
                inventoryKnown = true;
                error.Text = "";
                try
                {
                    var loaded = await source.ReadDeviceRegistryAsync(lifetime.Token);
                    if (lifetime.IsCancellationRequested || client != source) return;
                    registry = deviceRegistry = loaded;
                    if (registry.DeviceNames is null) error.Text = "기기 이름을 불러오지 못했습니다.";
                }
                catch (Exception ex) when (!lifetime.IsCancellationRequested && (ex is WebSocketException || ConnectionError(ex)))
                {
                    error.Text = "시스템 항목 분류를 갱신하지 못했습니다.";
                }
                if (lifetime.IsCancellationRequested || client != source) return;
                entities = items;
                available = true;
                status.Text = "";
                Render();
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception ex) when (ConnectionError(ex)) { error.Text = Message(ex); }
            finally
            {
                if (!lifetime.IsCancellationRequested)
                {
                    listReady = true;
                    RenderRows();
                    registration.IsEnabled = listTools.IsEnabled = apply.IsEnabled = true;
                }
            }
        }

        void RenderRows()
        {
            if (!listReady) return;
            rows.Children.Clear();
            var query = search.Text.Trim();
            var candidates = items.Values.Concat(selected.Where(tile => tile.Content != HomeAssistantTileContent.Readings && !items.ContainsKey(tile.EntityId))
                .Select(tile => new HomeAssistantEntity(tile.EntityId, "unavailable", default))).ToArray();
            showSystem.Visibility = candidates.Any(IsSystemEntity) ? Visibility.Visible : Visibility.Collapsed;
            var devices = candidates.Where(item => showSystem.IsChecked == true || !IsSystemEntity(item)).ToArray();
            var groups = devices.GroupBy(item => Registration(item)?.DeviceId ?? item.Id).Select(group =>
            {
                var members = group.OrderBy(item => item.Name).ToArray();
                var primary = members.Length == 1 ? members[0] : PrimaryDeviceEntity(members, registry);
                var name = registry?.DeviceNames?.GetValueOrDefault(group.Key) ?? primary?.Name ?? members[0].Name;
                return (Id: group.Key, Name: name, Members: members, Primary: primary);
            });
            foreach (var group in groups.OrderBy(item => item.Name))
            {
                var matchesHeader = Matches(group.Name) || group.Primary is { } primary && MatchesEntity(primary);
                var remaining = group.Members.Where(item => item != group.Primary && (matchesHeader || MatchesEntity(item))).ToArray();
                if (!matchesHeader && remaining.Length == 0) continue;
                if (group.Members.Length == 1)
                {
                    rows.Children.Add(DeviceChoice(group.Members[0], group.Members[0].Name));
                    continue;
                }

                var section = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
                var header = new DockPanel();
                var details = new StackPanel { Margin = new Thickness(22, 0, 0, 0),
                    Visibility = remaining.Length > 0 && (expandedDevices.Contains(group.Id) || !matchesHeader)
                        ? Visibility.Visible : Visibility.Collapsed };
                foreach (var entity in remaining) details.Children.Add(DeviceChoice(entity, entity.Name));
                if (remaining.Length > 0)
                {
                    var label = $"{group.Name} 세부 항목";
                    var toggle = new Button { Width = 34, Padding = new Thickness(0), Margin = new Thickness(4, 0, 0, 0) };
                    AutomationProperties.SetName(toggle, label);
                    toggle.Click += (_, _) =>
                    {
                        var open = details.Visibility != Visibility.Visible;
                        details.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                        if (open) expandedDevices.Add(group.Id);
                        else expandedDevices.Remove(group.Id);
                        UpdateDisclosure();
                    };
                    UpdateDisclosure();
                    DockPanel.SetDock(toggle, Dock.Right);
                    header.Children.Add(toggle);

                    void UpdateDisclosure()
                    {
                        var open = details.Visibility == Visibility.Visible;
                        toggle.Content = DayBoxIcons.Draw(open ? "M6 9l6 6 6-6" : "M9 6l6 6-6 6", 12);
                        toggle.ToolTip = open ? "세부 항목 접기" : "세부 항목 펼치기";
                    }
                }
                if (group.Primary is { } item)
                {
                    var caption = item.Domain == "switch" && !group.Name.EndsWith("전원", StringComparison.Ordinal)
                        ? $"{group.Name} 전원" : group.Name;
                    header.Children.Add(DeviceChoice(item, caption, group.Members));
                }
                else header.Children.Add(Label(group.Name));
                section.Children.Add(header);
                section.Children.Add(details);
                rows.Children.Add(section);
            }
            if (rows.Children.Count == 0 && inventoryKnown)
                rows.Children.Add(Label(devices.Length == 0 ? "기기가 없습니다." : "일치하는 기기가 없습니다.", true));

            bool Matches(string text) => text.Contains(query, StringComparison.OrdinalIgnoreCase);
            bool MatchesEntity(HomeAssistantEntity entity) => Matches(entity.Name) || Matches(entity.Id);
        }

        CheckBox DeviceChoice(HomeAssistantEntity entity, string caption, HomeAssistantEntity[]? members = null)
        {
            var option = new CheckBox { Content = Label(caption), ToolTip = entity.Id, IsChecked = selected.Any(tile => tile.EntityId == entity.Id),
                Margin = new Thickness(4, 5, 4, 5) };
            AutomationProperties.SetName(option, caption);
            option.Checked += (_, _) =>
            {
                var firstForDevice = members is not null && !selected.Any(tile => members.Any(member => member.Id == tile.EntityId));
                selected.Add(new(entity.Id));
                if (!firstForDevice) return;
                foreach (var member in members!.Where(item => item.Id != entity.Id && item.Domain == "select" &&
                    Registration(item)?.IsSecondary != true && item.Options("options").Length != 0))
                {
                    if (selected.Count >= HomeAssistantTile.Limit) break;
                    selected.Add(new(member.Id));
                }
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
                {
                    if (lifetime.IsCancellationRequested) return;
                    RenderRows();
                    search.Focus();
                }));
            };
            option.Unchecked += (_, _) => selected.RemoveAll(tile => tile.EntityId == entity.Id);
            return option;
        }

        HomeAssistantEntityRegistration? Registration(HomeAssistantEntity entity) => registry?.Entities.GetValueOrDefault(entity.Id);
        bool IsSystemEntity(HomeAssistantEntity entity) =>
            entity.Domain is "zone" or "conversation" or "person" || Registration(entity)?.IsSystem == true;
    }

    private static HomeAssistantEntity? PrimaryDeviceEntity(IEnumerable<HomeAssistantEntity> members, HomeAssistantDeviceRegistry? registry)
    {
        var controls = members.Where(item => registry?.Entities.GetValueOrDefault(item.Id)?.IsSecondary != true &&
            item.Domain is "climate" or "light" or "fan" or "humidifier" or "switch");
        var firstTier = controls.GroupBy(item => item.Domain == "switch" ? 1 : 0).OrderBy(tier => tier.Key).FirstOrDefault();
        return firstTier?.Take(2).ToArray() is [var primary] ? primary : null;
    }

    private HomeAssistantEntityRegistration? Registration(HomeAssistantEntity entity) => deviceRegistry?.Entities.GetValueOrDefault(entity.Id);

    private string? DeviceName(HomeAssistantEntity entity) => Registration(entity)?.DeviceId is { } id
        ? deviceRegistry?.DeviceNames?.GetValueOrDefault(id)
        : null;

    private static bool ShowRegistrationOptions(Window owner, HomeAssistantClient source)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow("기기 추가", form, 470, owner);
        var samsung = CalendarDialogs.DialogButton("SAMSUNG 연결하기", () =>
        {
            if (ShowIntegrationSetup(window, "SAMSUNG 연결하기",
                ("처음 연결할 때는 Home Assistant에 삼성 가전 연동을 설치하세요.", "설치 페이지 열기", source.LocalThingsInstallPage),
                ("설치가 끝나면 삼성 가전의 내부 IP를 입력하세요.", "가전 등록 열기", source.LocalThingsRegistrationPage)))
                window.DialogResult = true;
        });
        var miniBig = CalendarDialogs.DialogButton("미니빅 연결하기", () =>
        {
            if (ShowMiniBigSetup(window, source)) window.DialogResult = true;
        });
        var other = CalendarDialogs.DialogButton("기기 연동하기", () =>
        {
            if (TryOpenSetupPage(source.DevicesPage, error)) window.Close();
        });
        DayBoxIcons.SetButtonLabel(other, "기기 연동하기", DayBoxIcons.External);
        samsung.Margin = new Thickness(0, 0, 0, 6);
        miniBig.Margin = samsung.Margin;
        other.Margin = new Thickness(0);
        form.Children.Add(samsung);
        form.Children.Add(miniBig);
        form.Children.Add(other);
        form.Children.Add(error);
        return window.ShowDialog() == true;
    }

    private static bool ShowIntegrationSetup(Window owner, string title, params (string Description, string Caption, Uri Page)[] steps)
    {
        var form = new StackPanel { Margin = new Thickness(18) };
        var (window, error) = CalendarDialogs.CreateWindow(title, form, 470, owner);
        foreach (var (description, caption, page) in steps)
        {
            var step = new StackPanel();
            step.Children.Add(Label(description, true));
            var button = CalendarDialogs.DialogButton(caption, () =>
            {
                if (TryOpenSetupPage(page, error)) error.Text = "";
            });
            button.Margin = new Thickness(0, 6, 0, 0);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            step.Children.Add(button);
            form.Children.Add(TileSurface(step));
        }
        form.Children.Add(error);
        CalendarDialogs.AddActions(form, window, "기기 목록 갱신", () => window.DialogResult = true);
        return window.ShowDialog() == true;
    }

    private static bool TryOpenSetupPage(Uri page, TextBlock error)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            error.Text = "Home Assistant 설정 화면을 열 수 없습니다.";
            return false;
        }
    }

    private void Render()
    {
        if (editor is { } editing)
        {
            if (editorGesture is null) DrawCards(editing.Cards);
            return;
        }
        var selected = selection.Select(tile => (tile, entity: Entity(tile.EntityId))).ToArray();
        var key = JsonSerializer.Serialize(new { wide, available, savedCards, selected = selected.Select(item => new
        {
            item.tile, item.entity.State, attributes = item.entity.Attributes.ValueKind == JsonValueKind.Object ? item.entity.Attributes.GetRawText() : null,
            climate = item.entity.Domain == "climate" ? ReadClimate(item.entity) : null,
            registration = Registration(item.entity), deviceName = DeviceName(item.entity)
        }) });
        add.Visibility = client is null ? Visibility.Collapsed : Visibility.Visible;
        refresh.Visibility = client is null ? Visibility.Collapsed : Visibility.Visible;
        connectButton.Visibility = client is null ? Visibility.Visible : Visibility.Collapsed;
        layout.Visibility = selection.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (status.Text.Length == 0 && client is null) status.Text = "Home Assistant를 연결해 기기를 추가하세요.";
        if (available && selection.Length == 0 && status.Text.Length == 0) status.Text = "위젯에 표시할 기기를 추가하세요.";
        else if (available && status.Text == "위젯에 표시할 기기를 추가하세요.") status.Text = "";
        status.Visibility = status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (renderedState == key) return;
        renderedState = key;
        DrawCards(ResolveCards(selection, savedCards));
        ContentChanged?.Invoke();
    }

    private static bool IsSummary(HomeAssistantTile tile, HomeAssistantEntity entity) => !tile.Wide && !tile.StartRow &&
        entity.Domain == "sensor" && entity.Text("device_class") is "temperature" or "humidity";

    private sealed record ClimateReadings(string? Temperature, string? Humidity, string? TemperatureSensor, string? HumiditySensor);

    private static UniformGrid ClimateMetrics(ClimateReadings readings)
    {
        var metrics = PairedPanel(195);
        metrics.Children.Add(MetricCell("현재 온도", readings.Temperature ?? "—", ThermometerIcon, "WidgetAmberBrush"));
        metrics.Children.Add(MetricCell("현재 습도", readings.Humidity ?? "—", HumidityIcon, "WidgetSkyBrush"));
        return metrics;
    }

    private static UniformGrid PairedPanel(double minimumPairWidth)
    {
        var panel = new UniformGrid { Columns = 1 };
        panel.SizeChanged += (_, args) => panel.Columns = panel.Children.Count > 1 && args.NewSize.Width >= minimumPairWidth ? 2 : 1;
        return panel;
    }

    private static Border MetricCell(string name, string value, string icon, string brush)
    {
        var content = new DockPanel();
        var glyph = DayBoxIcons.Draw(icon, 16, brush); glyph.Margin = new Thickness(0, 0, 7, 0);
        DockPanel.SetDock(glyph, Dock.Left);
        content.Children.Add(glyph);
        var readings = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var label = Label(name, true); label.FontSize = 11;
        var measurement = Label(value); measurement.FontSize = 16; measurement.FontWeight = FontWeights.SemiBold;
        readings.Children.Add(label);
        readings.Children.Add(measurement);
        content.Children.Add(readings);
        var surface = ControlSurface(content);
        surface.Margin = new Thickness(0, 0, 5, 5);
        surface.MinHeight = 48;
        return surface;
    }

    private static Border ControlSurface(FrameworkElement content)
    {
        var border = new Border { Child = content, Padding = new Thickness(8, 4, 8, 4), CornerRadius = new CornerRadius(8) };
        border.SetResourceReference(Border.BackgroundProperty, "CardBrush");
        return border;
    }

    private ClimateReadings ReadClimate(HomeAssistantEntity climate)
    {
        var registrations = deviceRegistry?.Entities;
        var device = registrations?.GetValueOrDefault(climate.Id)?.DeviceId;
        var sensors = device is null ? [] : entities.Values.Where(entity => entity.Domain == "sensor" &&
            registrations!.GetValueOrDefault(entity.Id) is { IsSecondary: false } item && item.DeviceId == device).ToArray();
        var temperature = Sensor("temperature");
        var humidity = Sensor("humidity");
        return new(Reading("current_temperature", temperature, climate.Text("temperature_unit") ?? "°"),
            Reading("current_humidity", humidity, "%"), temperature?.Id, humidity?.Id);

        HomeAssistantEntity? Sensor(string kind) => sensors.Where(sensor => sensor.Text("device_class") == kind).Take(2).ToArray() is [var one] ? one : null;

        string? Reading(string attribute, HomeAssistantEntity? sensor, string fallbackUnit)
        {
            if (!available || climate.State is "unavailable" or "unknown") return null;
            if (climate.Number(attribute) is { } value)
            {
                var unit = sensor?.Text("unit_of_measurement") ?? fallbackUnit;
                return value.ToString("0.##", CultureInfo.CurrentCulture) + (unit is "°" or "%" ? unit : " " + unit);
            }
            return sensor is not null && double.TryParse(sensor.State, NumberStyles.Float, CultureInfo.InvariantCulture, out var reading) &&
                double.IsFinite(reading) ? State(sensor) : null;
        }
    }

    private string State(HomeAssistantEntity entity) => !available || entity.State == "unavailable" ? "연결 끊김" : entity.State switch
    {
        "on" => "켜짐", "off" => "꺼짐", "unknown" => "—", "cool" => "냉방", "heat" => "난방", "dry" => "제습",
        "fan_only" => "송풍", _ => $"{entity.State} {entity.Text("unit_of_measurement")}".TrimEnd()
    };

    private async Task ActAsync(HomeAssistantEntity entity, string action, object? value = null)
    {
        if (!active || editor is not null || acting || !available || client is not { } source || !selection.Any(tile => tile.EntityId == entity.Id)) return;
        acting = true;
        dashboard.IsEnabled = false;
        request?.Cancel();
        try
        {
            await source.ActAsync(entity, action, value, CancellationToken.None);
            if (action == "option") renderedState = null;
            await RefreshAsync(afterAction: true);
        }
        catch (Exception ex) when (ConnectionError(ex))
        {
            status.Text = Message(ex);
            renderedState = null;
            Render();
        }
        finally { acting = false; dashboard.IsEnabled = true; }
    }

    private static Border TileSurface(FrameworkElement child)
    {
        var tile = new Border { Child = child, Padding = new Thickness(8), Margin = new Thickness(0, 0, 6, 6),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9) };
        tile.SetResourceReference(BackgroundProperty, "RaisedBrush"); tile.SetResourceReference(BorderBrushProperty, "OutlineBrush");
        return tile;
    }

    private static Button IconControl(string label, string icon, Action action)
    {
        var button = CalendarDialogs.DialogButton(label, action);
        button.Content = DayBoxIcons.Draw(icon, 12);
        button.ToolTip = label; button.Width = 27; button.Padding = new Thickness(3);
        AutomationProperties.SetName(button, label);
        return button;
    }

    private static TextBlock Label(string text, bool muted = false)
    {
        var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        if (muted) label.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        return label;
    }

    private static bool ConnectionError(Exception ex) => ex is HttpRequestException or OperationCanceledException or IOException or InvalidDataException or
        UnauthorizedAccessException or JsonException or CryptographicException;
    private static string Message(Exception ex) => ex is InvalidDataException ? ex.Message : "Home Assistant에 연결하거나 변경을 저장하지 못했습니다.";
}
