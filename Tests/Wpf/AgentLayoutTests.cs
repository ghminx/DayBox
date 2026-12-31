using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static class AgentLayoutTests
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly Assembly DayBox = Assembly.Load("DayBox");

    [STAThread]
    private static void Main(string[] args)
    {
        if (HomeAssistantSetupTests.RunMock(args)) return;
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var fontPath = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts") + Path.DirectorySeparatorChar);
        application.Resources["DayBoxFont"] = new FontFamily(fontPath, "./#NanumSquare");
        application.Resources["DayBoxSemiBold"] = new FontFamily(fontPath, "./#NanumSquare Bold");
        application.Resources["DayBoxBold"] = new FontFamily(fontPath, "./#NanumSquare ExtraBold");
        application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DayBox;component/Theme.xaml", UriKind.Relative) });
        if (args.Contains("--network-live")) { CheckLiveNetwork(); return; }
        HomeAssistantSetupTests.RunAsync().GetAwaiter().GetResult();
        CheckBluetoothBridgeArchive();
        UpdateRegistrationTests.Run();
        CheckStickyNoteLineSpacing();
        CheckDesktopPlacement();
        CheckMiniBigDialog(application);
        CheckMediaTransition();
        CheckMediaLayoutStability();
        CheckProcessSearch();

        var profile = Directory.CreateTempSubdirectory("daybox-wpf-tests-");
        try
        {
            var database = Path.Combine(profile.FullName, "daybox.db");
            CheckDesktopDisplayLayouts(Path.Combine(profile.FullName, "display-layouts.db"));
            CheckDesktopTheme(Path.Combine(profile.FullName, "theme.db"));
            CheckStartupUpdateDialog(application, database);
            CheckScheduleDrop(Path.Combine(profile.FullName, "drag.db"));
            CheckAgendaLayout(Path.Combine(profile.FullName, "agenda.db"));
            CheckCalendarHolidays(Path.Combine(profile.FullName, "holidays.db"));
            CheckWidgetIsolation(Path.Combine(profile.FullName, "widget-isolation.db"));
            CheckNoteTabs(Path.Combine(profile.FullName, "note-tabs.db"));
            CheckChecklist(Path.Combine(profile.FullName, "checklist.db"));
            CheckSnippetLayout(Path.Combine(profile.FullName, "snippets.db"));
            CheckWidgetInsertion(Path.Combine(profile.FullName, "widget-insertion.db"));
            CheckHomeAssistantReconnect(profile.FullName);
            CheckWeatherLayout(application, database);
            CheckBrightnessRecovery(Path.Combine(profile.FullName, "brightness.db"));
            CheckLayout(application, database);
        }
        finally { profile.Delete(recursive: true); }
    }

    private static void CheckDesktopPlacement()
    {
        var desktop = TypeOf("DesktopTile");
        var fit = desktop.GetMethod("FitPlacement", Members)!;
        var saved = Create("PanelBounds", "right", 12d, 10d, 680d, 668d);
        var primary = new System.Drawing.Rectangle(0, 0, 3840, 2076);
        var portrait = new System.Drawing.Rectangle(3840, 0, 1600, 2560);
        Check(Bounds(primary, 1.75) == new System.Drawing.Rectangle(21, 18, 1190, 1169), "기본 모니터에서 저장 크기 임시 표시");
        Check(Bounds(portrait, 2) == new System.Drawing.Rectangle(3864, 20, 1360, 1336), "세로 모니터 재연결 후 저장 위치와 크기 적용");
        Check(Bounds(new(3840, 0, 640, 900), 2) == new System.Drawing.Rectangle(3840, 0, 640, 900), "작은 작업 영역 안으로 보정");
        Console.WriteLine("PASS WPF 저장된 패널 배치의 모니터별 DPI와 작업 영역 보정");

        System.Drawing.Rectangle Bounds(System.Drawing.Rectangle area, double scale) =>
            (System.Drawing.Rectangle)fit.Invoke(null, [saved, area, scale])!;
    }

    private static void CheckDesktopDisplayLayouts(string database)
    {
        var left = Display("left", -1920, 1920, 1080);
        var center = Display("center", 0, 1920, 1080, primary: true);
        var right = Display("right", 1920, 1200, 1920, scale: 1.5);
        var local = Layout(false, left, center, right);
        var remote = Layout(true, Display("virtual-primary", 0, 1600, 900, primary: true), Display("virtual-right", 1600, 1600, 900));
        var reconnected = Layout(true, Display("virtual-new-right", 1366, 1366, 768), Display("virtual-new-primary", 0, 1366, 768, primary: true));
        var single = Layout(true, Display("virtual-only", 0, 1000, 720, primary: true));
        Check(Key(remote) == Key(reconnected) && Key(remote) != Key(single), "원격 화면 이름과 해상도 변경 시 같은 배열을 복원하고 화면 개수는 구분");
        Check(Key(local) == Key(Layout(false, right, left, center)) && Key(local) != Key(Layout(true, left, center, right)),
            "열거 순서와 무관하게 동일한 구성을 인식하고 직접 접속과 RDP를 구분");

        var legacy = Create("PanelAppearance", Create("PanelBounds", "right", 12d, 10d, 680d, 668d), 100, null);
        var home = new System.Drawing.Rectangle(1938, 15, 1020, 1002);
        Check(Restore(local, legacy) == home && Restore(remote, legacy).X < 1600, "기존 배치는 직접 접속의 기존 모니터에서만 사용");
        var appearance = Save(local, legacy, "slot:2", 12d, 10d, 680d, 668d);
        appearance = Save(remote, appearance, "slot:1", 40d, 30d, 620d, 500d);
        using (var store = (IDisposable)Create("CalendarStore", database))
            Call(store, "SaveAppearance", appearance);
        using var reopened = (IDisposable)Create("CalendarStore", database);
        var saved = Call(reopened, "ReadAppearance")!;
        Check(Restore(single, saved).X == 224 && Restore(local, saved) == home &&
            Restore(reconnected, saved) == new System.Drawing.Rectangle(1406, 30, 620, 500), "임시 이동 뒤 직접 접속과 원격 저장 위치 복원");
        var reset = Call(saved, "WithDisplayPlacement", Key(remote), null!)!;
        Check(Restore(local, reset) == home && Restore(remote, reset).X < 1600, "위치 초기화는 현재 화면 구성에만 적용");
        Console.WriteLine("PASS WPF 직접 3화면 → 원격 2화면 → 원격 1화면 → 직접 접속 복원, 재시작 및 초기화");

        static object Display(string id, int x, int width, int height, bool primary = false, double scale = 1) =>
            Create("DesktopTile+Display", IntPtr.Zero, id, id, new System.Drawing.Point(x, 0),
                new System.Drawing.Rectangle(x, 0, width, height), primary, scale);

        static object Layout(bool remote, params object[] displays)
        {
            var typed = Array.CreateInstance(TypeOf("DesktopTile+Display"), displays.Length);
            Array.Copy(displays, typed, displays.Length);
            return Create("DesktopTile+DisplayLayout", remote, typed);
        }

        static string Key(object layout) => (string)layout.GetType().GetProperty("Key", Members)!.GetValue(layout)!;
        static System.Drawing.Rectangle Restore(object layout, object appearance) =>
            (System.Drawing.Rectangle)Call(layout, "Restore", appearance)!;
        static object Save(object layout, object appearance, string slot, double x, double y, double width, double height) =>
            Call(appearance, "WithDisplayPlacement", Key(layout), Create("PanelBounds", slot, x, y, width, height))!;
    }

    private static void CheckStickyNoteLineSpacing()
    {
        var note = TypeOf("StickyNoteDocument");
        var create = note.GetMethod("Create", Members)!;
        var read = note.GetMethod("Read", Members)!;
        var edited = CreateEditor("첫 줄");
        Enter(edited, "둘째 줄");
        var saved = read.Invoke(null, [edited.Document])!;
        var savedText = (string)saved.GetType().GetField("Item1")!.GetValue(saved)!;
        Check(savedText == "첫 줄\n둘째 줄", $"Enter 한 번이 줄바꿈 한 개로 저장됨 ({savedText.Replace("\n", "↵")})");

        var editedGap = LineGap(edited);
        var savedGap = LineGap(CreateEditor("첫 줄\n둘째 줄"));
        Check(Math.Abs(editedGap - savedGap) <= 1, $"Enter 직후와 저장 후 줄 간격 일치 ({editedGap:F1}, {savedGap:F1})");
        var pasted = CreateEditor("");
        pasted.Selection.Text = "첫 줄\r\n둘째 줄";
        var pastedGap = LineGap(pasted);
        Check(Math.Abs(pastedGap - savedGap) <= 1, $"여러 줄 입력 직후와 저장 후 줄 간격 일치 ({pastedGap:F1}, {savedGap:F1})");
        var newParagraph = CreateEditor("첫 줄");
        newParagraph.Document.Blocks.Add(new Paragraph(new Run("둘째 줄")));
        var newParagraphGap = LineGap(newParagraph);
        Check(Math.Abs(newParagraphGap - savedGap) <= 1, $"새 문단의 기본 여백이 줄 사이에 추가되지 않음 ({newParagraphGap:F1}, {savedGap:F1})");
        var emptyLine = CreateEditor("첫 줄");
        Enter(emptyLine, "");
        Enter(emptyLine, "둘째 줄");
        var withEmptyLine = read.Invoke(null, [emptyLine.Document])!;
        Check((string)withEmptyLine.GetType().GetField("Item1")!.GetValue(withEmptyLine)! == "첫 줄\n\n둘째 줄", "Enter 두 번으로 넣은 빈 줄 유지");
        Console.WriteLine("PASS WPF 스티커 메모 Enter 줄 간격과 의도적인 빈 줄 유지");

        RichTextBox CreateEditor(string text) => new((FlowDocument)create.Invoke(null, [text, null])!) { FontSize = 15 };

        static void Enter(RichTextBox editor, string next)
        {
            var end = editor.Document.ContentEnd.GetInsertionPosition(LogicalDirection.Backward);
            end.InsertParagraphBreak().InsertTextInRun(next);
        }

        static double LineGap(RichTextBox editor)
        {
            var size = new Size(320, 180);
            editor.Measure(size);
            editor.Arrange(new Rect(size));
            editor.UpdateLayout();
            var lines = editor.Document.Blocks.OfType<Paragraph>().ToArray();
            var first = lines[0].ContentStart.GetCharacterRect(LogicalDirection.Forward);
            var second = lines[1].ContentStart.GetCharacterRect(LogicalDirection.Forward);
            Check(!first.IsEmpty && !second.IsEmpty && second.Top > first.Top, "WPF 줄 위치 측정 가능");
            return second.Top - first.Top;
        }
    }

    private static void CheckProcessSearch()
    {
        var widget = (Border)Create("ProcessWidget");
        var sample = Array.CreateInstance(TypeOf("ProcessGroup"), 2);
        sample.SetValue(Group("alpha", "별빛 브라우저", "예제 게시자", Reading(4200, "browser"), Reading(4204, "worker")), 0);
        sample.SetValue(Group("beta", "Other App", "Other Company", Reading(4400, "other")), 1);
        Field(widget, "snapshot").SetValue(widget, sample);
        var size = new Size(276, 192);
        widget.Measure(size);
        widget.Arrange(new Rect(size));
        var search = Elements(widget).OfType<TextBox>().Single();
        var rows = (Panel)Field(widget, "rows").GetValue(widget)!;
        var searchRow = (Grid)search.Parent;
        var hint = searchRow.Children.OfType<TextBlock>().Single();
        var searchIcon = searchRow.Children.OfType<System.Windows.Shapes.Path>().Single();
        foreach (var width in new[] { 690, 276 })
        {
            var available = new Size(width, 192);
            search.Clear();
            widget.Measure(available);
            widget.Arrange(new Rect(available));
            var hintX = hint.TranslatePoint(new Point(), searchRow).X;
            var iconRight = searchIcon.TranslatePoint(new Point(searchIcon.ActualWidth, 0), searchRow).X;
            search.Text = "chrome";
            widget.Measure(available);
            widget.Arrange(new Rect(available));
            var textX = search.TranslatePoint(search.GetRectFromCharacterIndex(0).TopLeft, searchRow).X;
            Check(Math.Abs(textX - hintX) <= 1 && textX - iconRight is >= 4 and <= 8, $"폭 {width}에서 검색어와 안내 문구 위치 정렬");
        }
        search.Clear();
        var usage = Create("PcResourceSnapshot", 14d, 42UL, 100UL, Array.CreateInstance(TypeOf("GraphicsUsage"), 0));
        Call(widget, "ShowUsage", usage);
        Call(widget, "RenderRows");
        Check(rows.Children.Count == 2, "검색 전 프로세스 두 묶음 표시");
        search.Text = "별빛";
        Check(rows.Children.Count == 1 && Buttons().Any(name => name.Contains("별빛 브라우저")), "앱 이름 검색");
        search.Text = "예제 게시자";
        Check(rows.Children.Count == 1, "게시자 검색");
        search.Text = "WORKER.EXE";
        Check(rows.Children.Count == 1 && Buttons().Any(name => name.Contains("별빛 브라우저")), "실행 파일 검색");
        search.Text = "PID 4204";
        Check(rows.Children.Count == 2 && Buttons().Contains("별빛 브라우저 · PID 4204 작업") &&
            !Buttons().Contains("별빛 브라우저 작업") && !Buttons().Any(name => name.Contains("4200")), "검색한 PID만 작업 대상으로 제공");
        Check(Elements(widget).OfType<TextBlock>().Any(text => text.Text == "14%") &&
            Elements(widget).OfType<TextBlock>().Any(text => text.Text == "42%"), "검색 후에도 시스템 전체 CPU와 메모리 사용률 표시");
        search.Text = "일치하지 않는 검색어";
        Check(rows.Children.Count == 1 && rows.Children[0] is TextBlock { Text: "검색 결과가 없습니다." }, "검색 결과 없음 표시");
        var clear = Elements(widget).OfType<Button>().Single(button => AutomationProperties.GetName(button) == "검색 지우기");
        clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(search.Text.Length == 0 && rows.Children.Count == 2, "검색 지우기로 전체 목록 복원");
        Call(widget, "ShowActionStatus", "시험 앱 · 종료 요청 1개", false);
        var status = (TextBlock)Field(widget, "status").GetValue(widget)!;
        var statusTimer = (DispatcherTimer)Field(widget, "actionStatusTimer").GetValue(widget)!;
        Check(status.Visibility == Visibility.Visible && statusTimer.Interval == TimeSpan.FromSeconds(4), "종료 요청 안내 표시");
        var frame = new DispatcherFrame();
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timeout.Tick += (_, _) => frame.Continue = false;
        statusTimer.Tick += (_, _) => frame.Continue = false;
        statusTimer.Interval = TimeSpan.FromMilliseconds(20);
        timeout.Start();
        Dispatcher.PushFrame(frame);
        timeout.Stop();
        Check(status.Visibility == Visibility.Collapsed && status.Text.Length == 0 && !statusTimer.IsEnabled,
            "종료 요청 안내 자동 숨김");
        Console.WriteLine("PASS WPF 프로세스 이름·게시자·실행 파일·PID 검색, PID 작업 범위, 전체 사용률과 검색 지우기");

        string[] Buttons() => Elements(rows).OfType<Button>().Select(AutomationProperties.GetName).ToArray();
        object Reading(int pid, string exe) => Create("ProcessReading", Create("ProcessTarget", pid, 1L, exe,
            $@"C:\DayBox-fixture\{exe}.exe", false, null), 1d, 1024L);
        object Group(string key, string name, string publisher, params object[] readings)
        {
            var processes = Array.CreateInstance(TypeOf("ProcessReading"), readings.Length);
            Array.Copy(readings, processes, readings.Length);
            return Create("ProcessGroup", key, name, null, null, processes, publisher);
        }
    }

    private static void CheckStartupUpdateDialog(Application application, string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        using var updates = (IDisposable)Create("PortableUpdateController", database, true, (Action)(() => { }));
        var release = Create("DayBoxRelease", new Version(9, 0, 0), false, new Uri("https://example.org/release"), null, 0L, null);
        updates.GetType().GetProperty("Release", Members)!.SetValue(updates, release);
        var panel = Create("ProductPanel", store);
        panel.GetType().GetProperty("Updates", Members)!.SetValue(panel, updates);
        Window? Offer() => application.Windows.OfType<Window>()
            .SingleOrDefault(window => window.Title == "DayBox · 업데이트가 있습니다");

        var overlapped = false;
        OpenSettings(() =>
        {
            // 이전 구현에서 중첩된 업데이트 창까지 닫아 설정 창의 테스트를 계속 진행
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (!application.Windows.OfType<Window>().Any(window => window is { Title: "DayBox · 설정", IsVisible: true })) return;
                if (Offer() is not { IsVisible: true } overlapping) return;
                overlapped = true;
                overlapping.Close();
            }));
            Call(panel, "ShowStartupUpdate");
        });
        Pump();
        Check(!overlapped, "설정 창 위에 자동 업데이트 창을 띄움");
        var popup = Offer();
        Check(popup is { IsVisible: true }, "설정 창을 닫은 뒤 자동 업데이트 창 표시");
        OpenSettings(() => Check(popup is { IsVisible: false }, "설정 창을 다시 열면 자동 업데이트 창을 가림"));
        Pump();
        Check(popup is { IsVisible: true }, "설정 창을 닫으면 자동 업데이트 창 복귀");
        var apply = Elements(popup!).OfType<Button>().Single(button => AutomationProperties.GetName(button) == "업데이트");
        var later = Elements(popup!).OfType<Button>().Single(button => AutomationProperties.GetName(button) == "나중에");
        var buttonSize = apply.RenderSize;
        var popupSize = popup!.RenderSize;
        SetInstallState(true, "새 버전 9.0.0");
        CheckSpinner(apply);
        Check(apply.RenderSize == buttonSize && popup.RenderSize == popupSize && !later.IsEnabled &&
            !Elements(popup).OfType<TextBlock>().Any(text => text.IsVisible && text.Text.Contains("SHA-256")),
            "업데이트 진행 시 창과 버튼 크기를 유지하고 기술 문구를 감춤");
        popup.Close();
        Check(popup.IsVisible, "업데이트 진행 중 닫기 제한");
        SetInstallState(false, "업데이트 준비에 실패했습니다.");
        Check(apply.IsEnabled && later.IsEnabled && !Elements(apply).OfType<ProgressBar>().Any() &&
            Elements(popup).OfType<TextBlock>().Any(text => text.IsVisible && text.Text == "업데이트 준비에 실패했습니다."),
            "실패하면 스피너가 사라지고 오류 안내와 버튼 복구");
        later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump();
        Check(Offer() is null, "닫은 업데이트 창을 다시 띄우지 않음");
        Console.WriteLine("PASS 자동 업데이트 창과 설정 창을 여는 두 순서에서 겹침 방지");

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            var about = application.Windows.OfType<Window>().Single(window => window.Title == "DayBox · About DayBox");
            try
            {
                var buttons = Elements(about).OfType<Button>().ToArray();
                var releasePage = buttons.Single(button => Equals(button.Content, "릴리스 보기"));
                var install = buttons.Single(button => AutomationProperties.GetName(button) == "업데이트하고 다시 시작");
                Check(releasePage.TranslatePoint(new Point(), about).Y == install.TranslatePoint(new Point(), about).Y &&
                    releasePage.ActualHeight == install.ActualHeight && install.IsEnabled,
                    "About 업데이트 버튼의 상단 위치와 높이를 릴리스 보기 버튼에 맞춤");
                SetInstallState(false, "새 버전 9.0.0");
                var bounds = (install.TranslatePoint(new Point(), about), install.RenderSize);
                SetInstallState(true, "새 버전 9.0.0");
                CheckSpinner(install);
                Check((install.TranslatePoint(new Point(), about), install.RenderSize) == bounds, "About 버튼 위치와 크기 유지");
            }
            finally { SetInstallState(false, ""); about.Close(); }
        }));
        Call(panel, "OpenAbout");
        Console.WriteLine("PASS About 업데이트 버튼과 릴리스 보기 버튼 정렬");
        Console.WriteLine("PASS 두 업데이트 버튼의 스피너, 창·버튼 크기 유지와 실패 표시 복구");

        void SetInstallState(bool installing, string status)
        {
            updates.GetType().GetProperty("Busy", Members)!.SetValue(updates, installing);
            updates.GetType().GetProperty("Installing", Members)!.SetValue(updates, installing);
            Call(updates, "SetStartupMessage", status);
            ((Action)Field(updates, "Changed").GetValue(updates)!).Invoke();
            Pump();
        }

        static void CheckSpinner(Button button)
        {
            var spinner = Elements(button).OfType<ProgressBar>().Single();
            Check(spinner.IsVisible && spinner.IsIndeterminate && !button.IsEnabled &&
                AutomationProperties.GetName(button) == "업데이트 중", "버튼 안에서 스피너와 진행 상태 표시");
            var ring = Elements(spinner).OfType<System.Windows.Shapes.Path>().Single();
            Check(ring.RenderTransform is RotateTransform rotation &&
                (!SystemParameters.ClientAreaAnimation || rotation.HasAnimatedProperties), "시스템 애니메이션 설정에 맞춰 회전");
        }

        void OpenSettings(Action duringSettings)
        {
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                var settings = application.Windows.OfType<Window>().Single(window => window.Title == "DayBox · 설정");
                try { duringSettings(); }
                finally { settings.Close(); }
            }));
            Call(panel, "Settings_Click", panel, new RoutedEventArgs());
        }

        static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static void CheckMiniBigDialog(Application application)
    {
        var client = Create("HomeAssistantClient", new Uri("http://127.0.0.1:8123/"), "fixture");
        var setup = TypeOf("HomeAssistantWidget").GetMethod("ShowMiniBigSetup", Members)!;
        var bridge = TypeOf("WindowsBluetoothBridge");
        var installed = (bool)bridge.GetProperty("IsInstalled", Members)!.GetValue(null)!;
        var visible = false;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var dialog = application.Windows.OfType<Window>().Single(window => window.Title == "DayBox · 미니빅 연결하기");
            var buttons = Elements(dialog).OfType<Button>().Where(button => button.IsVisible).ToArray();
            visible = buttons.Any(button => button.Content is string text && (installed
                    ? text is "Bluetooth 브리지 실행" or "로그인 시 시작 설정 적용"
                    : text == "Bluetooth 브리지 설치 및 실행")) &&
                buttons.Any(button => Equals(button.Content, "기기 등록 열기"));
            dialog.Close();
        };
        timer.Start();
        setup.Invoke(null, [null, client]);
        Check(visible, "미니빅 등록 화면에서 Bluetooth 브리지 설치와 기기 등록을 표시함");
        Console.WriteLine("PASS Windows 미니빅 연결 화면과 브리지 설치 진입점");
    }

    private static void CheckBluetoothBridgeArchive()
    {
        var install = TypeOf("WindowsBluetoothBridge").GetMethod("InstallArchive", Members)!;
        var folder = Directory.CreateTempSubdirectory("daybox-bridge-package-");
        var destination = Path.Combine(folder.FullName, "bridge");
        try
        {
            try
            {
                install.Invoke(null, [new byte[] { 1, 2, 3 }, destination]);
                throw new InvalidOperationException("Bluetooth 브리지가 검증되지 않은 파일을 설치함");
            }
            catch (TargetInvocationException ex) when (ex.InnerException is InvalidDataException) { }
            Check(!Directory.Exists(destination), "변조된 Bluetooth 브리지 패키지에 파일을 쓰지 않음");
            Console.WriteLine("PASS 변조된 Bluetooth 브리지 패키지 차단");

            if (Environment.GetEnvironmentVariable("DAYBOX_BRIDGE_TEST_ARCHIVE") is not { } path) return;
            install.Invoke(null, [File.ReadAllBytes(path), destination]);
            Check(File.Exists(Path.Combine(destination, "btproxy.exe")) && File.Exists(Path.Combine(destination, "LICENSE")),
                "공식 Bluetooth 브리지 실행 파일과 라이선스 설치");
            Console.WriteLine("PASS 공식 Bluetooth 브리지 패키지 검증 후 지정 경로에 설치");
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void CheckMediaTransition()
    {
        var media = Create("MediaWidget");
        var player = (StackPanel)Field(media, "player").GetValue(media)!;
        var links = (StackPanel)Field(media, "links").GetValue(media)!;
        Check(links.Visibility == Visibility.Visible, "처음에 재생 세션이 없으면 바로가기 표시");

        player.Visibility = Visibility.Visible;
        links.Visibility = Visibility.Collapsed;
        Call(media, "ShowEmptyAfterTransition", true);
        Check(player.Visibility == Visibility.Visible && links.Visibility == Visibility.Collapsed,
            "곡 정보가 잠깐 비면 현재 카드 유지");
        var delay = (DispatcherTimer)Field(media, "emptyDelay").GetValue(media)!;
        var gap = TimeSpan.FromMilliseconds(2100);
        Pump(gap);
        Check(player.Visibility == Visibility.Visible && links.Visibility == Visibility.Collapsed,
            "다음 곡을 받는 동안 2초 넘게 정보가 비어도 바로가기 숨김");
        Pump(delay.Interval - gap + TimeSpan.FromMilliseconds(250));
        Check(player.Visibility == Visibility.Collapsed && links.Visibility == Visibility.Visible,
            "대기 이후에도 세션이 없으면 바로가기 표시");
        Console.WriteLine("PASS 미디어 전환 중 재생 카드 유지 및 실제 세션 종료 뒤 바로가기 복귀");

        static void Pump(TimeSpan duration)
        {
            var frame = new DispatcherFrame();
            var deadline = new DispatcherTimer { Interval = duration };
            deadline.Tick += (_, _) => { deadline.Stop(); frame.Continue = false; };
            deadline.Start();
            Dispatcher.PushFrame(frame);
        }
    }

    private static void CheckMediaLayoutStability()
    {
        foreach (var (width, height) in new[] { (350d, 184d), (350d, 300d), (252d, 184d) })
        {
            var media = Create("MediaWidget");
            var player = (StackPanel)Field(media, "player").GetValue(media)!;
            var art = (Image)Field(media, "art").GetValue(media)!;
            var title = (TextBlock)Field(media, "title").GetValue(media)!;
            var artist = (TextBlock)Field(media, "artist").GetValue(media)!;
            title.Text = "이전 곡";
            artist.Text = "가수";
            art.Source = new DrawingImage(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 1, 1))));
            Field(media, "trackReady").SetValue(media, true);
            var progress = Field(media, "progress").GetValue(media)!;
            var now = DateTimeOffset.UtcNow;
            var timeline = Create("MediaTimeline", 0d, 180d, 0d, 180d, 15d, now);
            Call(progress, "Update", timeline, true, 1d, true, now);
            Call(media, "RenderPosition");
            player.Visibility = Visibility.Visible;
            var playing = Measure();

            Call(media, "ShowEmptyAfterTransition", true);
            Check(Measure() == playing, $"{width}×{height} 곡 전환 중 높이와 제목 위치 유지");

            title.Text = "새 곡";
            artist.Text = "";
            art.Source = null;
            Field(media, "trackReady").SetValue(media, true);
            Field(media, "progress").SetValue(media, Create("MediaProgress"));
            Call(media, "RenderPosition");
            Check(Measure() == playing, $"{width}×{height} 새 곡의 표지와 길이 지연 중 배치 유지");
            Call(media, "ShowEmpty");

            (double Height, Point Title) Measure()
            {
                Call(media, "ApplySize", width, height, false);
                player.Measure(new Size(width - 20, double.PositiveInfinity));
                player.Arrange(new Rect(0, 0, width - 20, player.DesiredSize.Height));
                return (player.DesiredSize.Height, title.TranslatePoint(new Point(), player));
            }
        }
        Console.WriteLine("PASS 미디어 전환에서 카드 높이 및 곡 제목 위치 유지");
    }

    private static void CheckChecklist(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var ctor = TypeOf("HomeWidget").GetConstructors().Single();
        var settings = ctor.GetParameters().Select(parameter => parameter.DefaultValue).ToArray();
        settings[0] = Enum.Parse(TypeOf("HomeWidgetKind"), "Checklist");
        var widget = ctor.Invoke(settings);
        var widgets = Array.CreateInstance(TypeOf("HomeWidget"), 1);
        widgets.SetValue(widget, 0);
        Call(store, "SaveHomeWidgets", widgets);
        var panel = Create("ProductPanel", store);
        var card = (Border)Call(panel, "ChecklistCard", null!, widget)!;
        Fit(157);
        var input = Elements(card).OfType<TextBox>().Single();
        foreach (var title in new[] { "연구노트 작성", "회의 확인", "보고서 전달", "자료 정리" })
        {
            input.Text = title;
            Click("할 일 추가");
        }
        Check(Elements(card).OfType<CheckBox>().Any(box => AutomationProperties.GetName(box) == "자료 정리"),
            "추가한 항목의 마지막 페이지를 표시함");
        Click("이전 페이지");
        Check(Button("다음 페이지").IsEnabled, "이전 페이지에서 다음으로 이동 가능");
        Fit(192);
        var rows = Elements(card).OfType<CheckBox>().ToArray();
        Check(rows.Length == 3 && Button("다음 페이지").IsEnabled, "기본 5칸 높이에서 세 항목 표시");
        var last = (Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(rows.Last()));
        Check(last.TranslatePoint(new Point(0, last.ActualHeight), card).Y <= input.TranslatePoint(new Point(), card).Y - 5,
            "세 번째 행과 입력창 사이 여백 유지");
        Click("다음 페이지");
        Check(Elements(card).OfType<CheckBox>().Count() == 1, "네 번째 항목부터 다음 페이지");
        Click("이전 페이지");
        Fit(280);
        Check(VisualTreeHelper.GetParent(Button("다음 페이지")) is StackPanel { Visibility: Visibility.Collapsed },
            "전체 항목이 들어갈 때 페이지 탐색을 숨김");
        var done = Elements(card).OfType<CheckBox>().Single(box => AutomationProperties.GetName(box) == "연구노트 작성");
        done.IsChecked = true;
        done.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        using var source = new HwndSource(new HwndSourceParameters("DayBox.ChecklistTest") { WindowStyle = 0 });
        var host = Elements(card).OfType<ContentControl>().Single(c => c.Content is TextBlock { Text: "연구노트 작성" });
        void Edit(string value, System.Windows.Input.Key? key)
        {
            host.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,
                0, System.Windows.Input.MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent });
            var editor = (TextBox)host.Content;
            editor.Text = value;
            if (key is { } pressed)
                editor.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                    source, 0, pressed) { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent });
            else editor.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(
                System.Windows.Input.Keyboard.PrimaryDevice, 0, editor, input)
                { RoutedEvent = System.Windows.Input.Keyboard.LostKeyboardFocusEvent });
        }
        Edit("연구노트 수정", System.Windows.Input.Key.Enter);
        Check(AutomationProperties.GetName(done) == "연구노트 수정" && done.IsChecked == true, "수정 시 완료 상태 유지");
        Edit("취소할 내용", System.Windows.Input.Key.Escape);
        Edit("  ", null);
        Check(host.Content is TextBlock { Text: "연구노트 수정" }, "취소 및 빈 입력 시 원문 유지");
        Edit("한글 검토 완료", null);
        Check(!Elements(card).OfType<Button>().Any(b => AutomationProperties.GetName(b).EndsWith(" 삭제")), "행 삭제 버튼 제거");
        var row = Elements(card).OfType<Border>().Single(b => b.ContextMenu is not null &&
            Elements(b).OfType<CheckBox>().Any(c => AutomationProperties.GetName(c) == "회의 확인"));
        var delete = row.ContextMenu.Items.OfType<MenuItem>().Single(m => Equals(m.Header, "삭제"));
        delete.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Fit(192);
        Check(Elements(card).OfType<CheckBox>().Count() == 3 &&
            VisualTreeHelper.GetParent(Button("다음 페이지")) is StackPanel { Visibility: Visibility.Collapsed },
            "세 항목이면 기본 5칸 높이에서 한 페이지에 표시");
        using var reopened = (IDisposable)Create("CalendarStore", database);
        var restored = ((Array)Call(reopened, "ReadHomeWidgets")!).GetValue(0)!;
        var items = (Array)restored.GetType().GetProperty("ChecklistItems")!.GetValue(restored)!;
        Check(items.Length == 3 && (bool)items.GetValue(0)!.GetType().GetProperty("Done")!.GetValue(items.GetValue(0))!,
            "추가, 완료 및 삭제를 DB에서 복원함");
        Check(Equals(items.GetValue(0)!.GetType().GetProperty("Text")!.GetValue(items.GetValue(0)), "한글 검토 완료"),
            "포커스 이동으로 저장한 한글 본문 재실행 복원");
        Console.WriteLine("PASS WPF 체크리스트 추가·완료·더블클릭 수정·우클릭 삭제, 크기별 페이지 및 재실행 복원");

        Button Button(string name) => Elements(card).OfType<Button>().Single(button => AutomationProperties.GetName(button) == name);
        void Click(string name) => Button(name).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        void Fit(int height)
        {
            var size = new Size(330, height);
            card.Measure(size);
            card.Arrange(new Rect(size));
            card.UpdateLayout();
        }
    }

    private static void CheckWidgetIsolation(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        const string data = """
            [{"Kind":17},{"Kind":3,"NoteId":"12345678-1234-1234-1234-123456789123","NoteText":"첫 본문",
              "Tabs":{"FirstName":"첫 메모","More":[{"Name":"둘째 메모","Text":"둘째 본문"}],"Selected":0}}]
            """;
        var widgets = System.Text.Json.JsonSerializer.Deserialize(data, TypeOf("HomeWidget").MakeArrayType())!;
        Call(store, "SaveHomeWidgets", widgets);
        var file = Path.ChangeExtension(database, ".daybox");
        Call(store, "ExportBackup", file);
        using var backup = (IDisposable)Call(store, "OpenBackup", file)!;
        var panel = Create("ProductPanel", store);
        Call(panel, "RenderHome");
        var cards = (Grid)Field(panel, "HomeCards").GetValue(panel)!;
        void Fit()
        {
            cards.Measure(new Size(720, 900));
            cards.Arrange(new Rect(0, 0, 720, 900));
            cards.UpdateLayout();
        }
        Fit();
        TextBox Entry() => Elements(cards).OfType<TextBox>().Single(x => Equals(x.ToolTip, "할 일 입력"));
        var entry = Entry();
        entry.Text = "작성 중";
        Elements(cards).OfType<Button>().Single(b => AutomationProperties.GetName(b) == "둘째 메모")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Fit();
        Check(Entry() == entry && entry.Text == "작성 중", "메모 전환 중 체크리스트 입력 유지");
        var editor = Elements(cards).OfType<RichTextBox>().Single();
        Check(new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd).Text.TrimEnd() == "둘째 본문",
            "같은 카드의 메모 본문 전환");
        bool Valid(string value) => (bool)TypeOf("NoteTabs").GetMethod("ValidName", Members)!.Invoke(null, [value])!;
        Check(!Valid("A\tB") && !Valid(" ") && Valid(new string('가', 32)) && !Valid(new string('가', 33)),
            "메모 탭 이름 제어 문자와 길이 제한");

        var drafts = (System.Collections.IDictionary)Field(panel, "unsavedStickyNotes").GetValue(panel)!;
        var noteId = Guid.Parse("12345678-1234-1234-1234-123456789123");
        drafts.Add(((Guid?)null, noteId), Activator.CreateInstance(drafts.GetType().GetGenericArguments()[1], "초안", null));
        try
        {
            Call(panel, "RestorePanelBackup", backup, true);
            throw new Exception("저장 실패 초안이 있는 상태에서 전체 복원이 실행됨");
        }
        catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException cause &&
            cause.Message.Contains("스티커 메모")) { }
        Call(panel, "RestorePanelBackup", backup, false);
        int Selected()
        {
            var note = ((Array)Call(store, "ReadHomeWidgets")!).GetValue(1)!;
            var tabs = note.GetType().GetProperty("Tabs")!.GetValue(note)!;
            return (int)tabs.GetType().GetProperty("Selected")!.GetValue(tabs)!;
        }
        Check(drafts.Count == 1 && Selected() == 1, "일정만 복원 시 메모와 초안 보존");
        drafts.Clear();
        Call(panel, "RestorePanelBackup", backup, true);
        Check(Selected() == 0, "초안 해결 후 전체 복원 허용");
        Console.WriteLine("PASS 메모 전환 시 체크리스트 입력 보존, 이름 검증, 미저장 초안 복원 보호");
    }

    private static void CheckNoteTabs(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var ctor = TypeOf("HomeWidget").GetConstructors().Single();
        var args = ctor.GetParameters().Select(p => p.DefaultValue).ToArray();
        args[0] = Enum.Parse(TypeOf("HomeWidgetKind"), "Note");
        args[2] = Guid.NewGuid();
        args[3] = "기존 본문";
        var widgets = Array.CreateInstance(TypeOf("HomeWidget"), 1);
        widgets.SetValue(ctor.Invoke(args), 0);
        Call(store, "SaveHomeWidgets", widgets);
        var panel = Create("ProductPanel", store);
        Border Card(double width = 230)
        {
            var widget = ((Array)Call(store, "ReadHomeWidgets")!).GetValue(0)!;
            var card = (Border)Call(panel, "StickyNoteCard", null!, widget, "스티커 메모 1")!;
            card.Measure(new Size(width, 160));
            card.Arrange(new Rect(0, 0, width, 160));
            card.UpdateLayout();
            return card;
        }
        void Click(string title) => Elements(Card()).OfType<Button>().Single(b => AutomationProperties.GetName(b) == title)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        string Read()
        {
            var input = Elements(Card()).OfType<RichTextBox>().Single();
            return new TextRange(input.Document.ContentStart, input.Document.ContentEnd).Text.TrimEnd();
        }
        Check(Read() == "기존 본문", "기존 메모 표시");
        Click("메모 추가");
        Check(Read() == "", "신규 탭은 빈 상태");
        var editing = Card();
        var editor = Elements(editing).OfType<RichTextBox>().Single();
        editor.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(
            System.Windows.Input.Keyboard.PrimaryDevice, 0, null, editor)
            { RoutedEvent = System.Windows.Input.Keyboard.GotKeyboardFocusEvent });
        editor.Document.Blocks.Clear();
        editor.Document.Blocks.Add(new Paragraph(new Bold(new Run("두 번째 한글 메모"))));
        Elements(editing).OfType<Button>().Single(b => AutomationProperties.GetName(b) == "메모 1")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(Read() == "기존 본문", "첫 탭 원문 유지");
        Click("메모 2");
        Check(Read() == "두 번째 한글 메모", "탭 이동 시 한글 편집 자동 저장");
        var restored = Elements(Card()).OfType<RichTextBox>().Single().Document;
        var first = restored.ContentStart.GetNextInsertionPosition(LogicalDirection.Forward)!;
        Check(new TextRange(first, first.GetPositionAtOffset(1)!).GetPropertyValue(TextElement.FontWeightProperty) is FontWeight weight &&
            weight == FontWeights.Bold, "두 번째 탭 굵게 서식 복원");
        foreach (var width in new[] { 188, 230, 360, 740 })
        {
            var layout = Card(width);
            Button Find(string name) => Elements(layout).OfType<Button>().Single(b => AutomationProperties.GetName(b) == name);
            double Top(FrameworkElement element) => element.TranslatePoint(new Point(), layout).Y;
            var body = Elements(layout).OfType<RichTextBox>().Single();
            Check(Math.Abs(Top(Find("메모 2")) - Top(Find("메모 추가"))) < 5 && Top(body) < 55,
                $"메모 탭 한 줄 배치와 본문 시작 위치 {width}");
        }
        Click("메모 추가");
        Click("메모 추가");
        var overflow = Elements(Card(188)).OfType<Button>().Single(b => AutomationProperties.GetName(b) == "메모 목록");
        Check(overflow.Visibility == Visibility.Visible, "좁은 카드에 메모 목록 표시");
        var saved = ((Array)Call(store, "ReadHomeWidgets")!).GetValue(0)!;
        var pages = (Array)Call(saved, "Pages")!;
        var moved = (System.Runtime.CompilerServices.ITuple)Call(panel, "MoveNotePage", pages, 3, 1, 0)!;
        Call(panel, "ChangeStickyNote", null!, args[2]!, moved[0]!, moved[1]!);
        using var reopened = (IDisposable)Create("CalendarStore", database);
        var loaded = ((Array)Call(reopened, "ReadHomeWidgets")!).GetValue(0)!;
        var restoredPages = (Array)Call(loaded, "Pages")!;
        var expected = new[] { 1, 0, 2, 3 }.Select(i => pages.GetValue(i));
        Check(System.Text.Json.JsonSerializer.Serialize(restoredPages) == System.Text.Json.JsonSerializer.Serialize(expected),
            "메모 순서 변경 후 DB 재열기 시 탭별 제목·한글 본문·굵은 서식 유지");
        var tabs = loaded.GetType().GetProperty("Tabs")!.GetValue(loaded)!;
        Check(Equals(tabs.GetType().GetProperty("Selected")!.GetValue(tabs), 3), "선택된 다른 탭 유지");
        var back = (System.Runtime.CompilerServices.ITuple)Call(panel, "MoveNotePage", restoredPages, 0, 0, 3)!;
        Check(Equals(back[1], 3) && ReferenceEquals(((Array)back[0]!).GetValue(3), restoredPages.GetValue(0)),
            "선택된 메모를 끝으로 옮겨도 선택 유지");
        Console.WriteLine("PASS WPF 메모 탭 전환·편집·한 줄 배치 및 순서·서식 재실행 복원");
    }

    private static void CheckLiveNetwork()
    {
        var card = (Border)Create("NetworkWidget");
        card.Measure(new Size(260, 172));
        card.Arrange(new Rect(0, 0, 260, 172));
        card.UpdateLayout();
        card.Dispatcher.InvokeAsync(() => Call(card, "SetActive", true));
        string Value(string key) => ((TextBlock)Field(card, key).GetValue(card)!).Text;
        try
        {
            for (int i = 0; i < 12; i++)
            {
                var frame = new DispatcherFrame();
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
                timer.Start();
                Dispatcher.PushFrame(frame);
                Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {Value("status")} {Value("down")}{Value("downUnit")} {Value("up")}{Value("upUnit")} {Value("delay")}");
            }
            Check(Value("down") != "—" && Value("up") != "—", "실제 어댑터 전송량 수신");
            Check(Elements(card).OfType<System.Windows.Shapes.Polyline>().Count(p => p.Points.Count >= 5) == 2, "실시간 그래프 누적");
        }
        finally { card.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent)); }
    }

    private static void CheckSnippetLayout(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var constructor = TypeOf("HomeWidget").GetConstructors().Single();
        var settings = constructor.GetParameters().Select(parameter => parameter.DefaultValue).ToArray();
        settings[0] = Enum.Parse(TypeOf("HomeWidgetKind"), "Snippets");
        var index = Array.FindIndex(constructor.GetParameters(), parameter => parameter.Name == "Snippets");
        var items = Array.CreateInstance(TypeOf("SavedSnippet"), 3);
        for (var i = 0; i < items.Length; i++) items.SetValue(Create("SavedSnippet", $"문구 {i}", "첫 줄\r\n다음 줄"), i);
        settings[index] = items;
        var widget = constructor.Invoke(settings);
        var widgets = Array.CreateInstance(TypeOf("HomeWidget"), 1);
        widgets.SetValue(widget, 0);
        Call(store, "SaveHomeWidgets", widgets);
        var panel = Create("ProductPanel", store);
        var card = (Border)Call(panel, "SnippetsCard", null!, widget)!;
        Check(Fit(300, 210) == 1 && Fit(470, 126) == 2 && Fit(700, 126) == 3 && Fit(700, 245) == 2,
            "문구 카드가 너비와 높이에 따라 열을 조정함");
        var list = Elements(card).OfType<ScrollViewer>().Single(viewer => viewer.Content is System.Windows.Controls.Primitives.UniformGrid);
        Check(list.ScrollableHeight == 0, "높은 카드에서 문구가 잘리지 않음");
        var longText = string.Join("\r\n", Enumerable.Range(1, 140).Select(line => $"문구 회귀 시험 {line:D3} · 한글 공백과 줄바꿈"));
        var copy = Elements(card).OfType<Button>().Single(button => AutomationProperties.GetName(button) == "문구 0 복사");
        var menu = copy.ContextMenu.Items.OfType<MenuItem>().ToArray();
        Check(menu.Select(item => item.Header).SequenceEqual(new[] { "수정", "삭제" }),
            "문구 버튼 우클릭에 수정·삭제 메뉴 제공");
        DuringDialog("문구 편집", window =>
        {
            var text = Elements(window).OfType<TextBox>().Single(input => AutomationProperties.GetName(input) == "문구");
            text.Text = longText;
            window.UpdateLayout();
            var scroll = (ScrollViewer)text.Template.FindName("PART_ContentHost", text);
            Check(scroll.ScrollableHeight > 0, "긴 문구를 입력 칸에서 스크롤 가능");
            scroll.ScrollToBottom();
            window.UpdateLayout();
            Check(scroll.VerticalOffset > 0, "입력 칸 마지막 줄까지 스크롤 가능");
            var actions = Elements(window).OfType<Button>().Where(button => button.IsCancel || button.IsDefault).ToArray();
            Check(actions.Any(button => button.IsDefault) && actions.Any(button => button.IsCancel) &&
                actions.All(button => button.TranslatePoint(new Point(0, button.ActualHeight), window).Y <= window.ActualHeight),
                "긴 문구에서도 취소·저장 버튼이 창 안에 유지됨");
            actions.Single(button => button.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }, () => menu[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        using var reopened = (IDisposable)Create("CalendarStore", database);
        var saved = ((Array)Call(reopened, "ReadHomeWidgets")!).GetValue(0)!;
        var entry = ((Array)saved.GetType().GetProperty("Snippets")!.GetValue(saved)!).GetValue(0)!;
        Check(Equals(entry.GetType().GetProperty("Text")!.GetValue(entry), longText), "재실행 시 긴 문구와 줄바꿈 보존");
        Console.WriteLine("PASS WPF 문구 크기별 배열, 우클릭 메뉴, 긴 문구 스크롤·저장·재실행 복원");

        static void DuringDialog(string name, Action<Window> check, Action open)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            Exception? error = null;
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                var window = Application.Current.Windows.OfType<Window>().Single(item => item.Title == $"DayBox · {name}");
                try { check(window); }
                catch (Exception ex) { error = ex; }
                finally { if (window.IsVisible) window.Close(); }
            };
            timer.Start();
            try { open(); }
            finally { timer.Stop(); }
            if (error is not null) throw new InvalidOperationException(name, error);
        }

        int Fit(int width, int height)
        {
            var size = new Size(width, height);
            card.Measure(size);
            card.Arrange(new Rect(size));
            card.UpdateLayout();
            return Elements(card).OfType<System.Windows.Controls.Primitives.UniformGrid>().Single().Columns;
        }
    }

    private static void CheckWidgetInsertion(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var widgetType = TypeOf("HomeWidget");
        var constructor = widgetType.GetConstructors().Single();
        var parameters = constructor.GetParameters();
        var widgets = Array.CreateInstance(widgetType, 3);
        widgets.SetValue(Widget("Agenda", 0, 4), 0);
        widgets.SetValue(Widget("Note", 4, 5), 1);
        widgets.SetValue(Widget("Snippets", 9, 3), 2);
        Call(store, "SaveHomeWidgets", widgets);
        var panel = (FrameworkElement)Create("ProductPanel", store);
        Field(panel, "panelVisible").SetValue(panel, false);
        var window = new Window { Width = 960, Height = 690, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            Call(panel, "SelectPanelTab", Enum.Parse(TypeOf("PanelTab"), "Home"));
            Call(panel, "StartWidgetEditing");
            window.UpdateLayout();
            var grip = new Point(24, 16);
            var dragPosition = new TranslateTransform(35, 48);
            var source = ((Border[])Field(panel, "renderedWidgetCards").GetValue(panel)!)[2];
            var ghost = (Border)panel.GetType().GetMethod("CreateWidgetDragGhost", Members)!
                .Invoke(null, [source, grip, dragPosition])!;
            var snapshot = (BitmapSource)((Image)ghost.Child).Source;
            var pixel = new byte[4];
            snapshot.CopyPixels(new Int32Rect(snapshot.PixelWidth / 2, snapshot.PixelHeight / 2, 1, 1), pixel, 4, 0);
            Check(pixel[3] > 0 && ghost.Width == source.ActualWidth && ghost.Height == source.ActualHeight,
                "드래그 카드에 원본 크기와 내용이 표시됨");
            Check(ghost.RenderTransform.Transform(grip) == grip + new Vector(35, 48), "카드를 잡은 위치가 확대 후에도 유지됨");
            MoveUp();
            MoveUp();
            Check(RenderedRows().SequenceEqual(new[] { 3, 7, 0 }), "아래 위젯을 위로 옮기면 기존 카드가 밀려남");
            Call(panel, "CancelWidgetSettings_Click", panel, new RoutedEventArgs());
            Check(RenderedRows().SequenceEqual(new[] { 0, 4, 9 }), "취소 시 원래 배치를 복원함");
            Call(panel, "StartWidgetEditing");
            MoveUp();
            MoveUp();
            Call(panel, "ApplyWidgetSettings_Click", panel, new RoutedEventArgs());
            var saved = ((Array)Call(store, "ReadHomeWidgets")!).Cast<object>()
                .Select(widget => Row(widget.GetType().GetProperty("WideCell")!.GetValue(widget)!));
            Check(saved.SequenceEqual(new[] { 3, 7, 0 }), "적용 시 밀린 위젯 위치도 저장함");
            Console.WriteLine("PASS WPF 위젯 이동 핸들의 위로 삽입, 취소 및 적용");
        }
        finally { window.Close(); }

        object Widget(string kind, int y, int height)
        {
            var arguments = parameters.Select(parameter => parameter.DefaultValue).ToArray();
            arguments[0] = Enum.Parse(TypeOf("HomeWidgetKind"), kind);
            if (kind == "Note")
            {
                arguments[Array.FindIndex(parameters, parameter => parameter.Name == "NoteId")] = Guid.NewGuid();
                arguments[Array.FindIndex(parameters, parameter => parameter.Name == "NoteText")] = "";
            }
            arguments[Array.FindIndex(parameters, parameter => parameter.Name == "WideCell")] =
                Create("WidgetCell", 0, y, 6, height, false, false, false);
            return constructor.Invoke(arguments);
        }

        void MoveUp()
        {
            window.UpdateLayout();
            var handle = Elements(panel).OfType<System.Windows.Controls.Primitives.Thumb>()
                .Single(thumb => AutomationProperties.GetName(thumb) == "자주 쓰는 문구 이동");
            handle.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(window)!, 0, System.Windows.Input.Key.Up)
                { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
        }

        IEnumerable<int> RenderedRows() => ((Array)Field(panel, "renderedWidgetCells").GetValue(panel)!).Cast<object>().Select(Row);
        static int Row(object cell) => (int)cell.GetType().GetProperty("Y")!.GetValue(cell)!;
    }

    private static void CheckHomeAssistantReconnect(string folder)
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        var widget = Create("HomeAssistantWidget", Path.Combine(folder, "test-ha.dat"));
        var client = Create("HomeAssistantClient", new Uri($"http://127.0.0.1:{port}/"), "test-token");
        Field(widget, "client").SetValue(widget, client);
        Field(widget, "active").SetValue(widget, true);
        var tileType = TypeOf("HomeAssistantTile");
        var tileConstructor = tileType.GetConstructors().Single();
        var tileArguments = tileConstructor.GetParameters().Select(parameter => parameter.DefaultValue).ToArray();
        tileArguments[0] = "switch.fixture";
        var selection = Array.CreateInstance(tileType, 1);
        selection.SetValue(tileConstructor.Invoke(tileArguments), 0);
        Field(widget, "selection").SetValue(widget, selection);
        Field(widget, "registryRequested").SetValue(widget, true);
        var card = (Border)widget;
        var dashboard = (Grid)Field(widget, "dashboard").GetValue(widget)!;
        var spinner = (ProgressBar)Field(widget, "refreshSpinner").GetValue(widget)!;

        Check(Refresh("503 Service Unavailable", "{}") is string failure && failure.Contains("503"),
            "서버 오류를 카드에 표시함");
        Check(!(bool)Field(widget, "available").GetValue(widget)!, "서버 오류 후 제어 불가 상태");
        var disconnectedTop = DashboardTop();
        Field(widget, "bootingUntil").SetValue(widget, DateTime.UtcNow.AddMinutes(2));
        Check(Equals(Refresh("200 OK", """[{"entity_id":"switch.fixture","state":"unavailable","attributes":{}}]"""),
            "서버 연결됨 · 기기 응답 기다리는 중…") && spinner.Visibility == Visibility.Visible,
            "서버만 연결되면 기기 상태를 기다리는 동안 진행 표시 유지");
        Check(Equals(Refresh("200 OK", """[{"entity_id":"switch.fixture","state":"on","attributes":{}}]"""), "서버 연결됨"),
            "새로고침 후 서버 응답 확인");
        Check(spinner.Visibility == Visibility.Collapsed, "기기 응답 후 새로고침 아이콘 복귀");
        var entities = (System.Collections.IDictionary)Field(widget, "entities").GetValue(widget)!;
        Check((bool)Field(widget, "available").GetValue(widget)! && entities.Contains("switch.fixture"), "재연결 후 기기 상태 복원");
        Check(DashboardTop() == disconnectedTop, "연결 상태가 기기 목록 시작 위치를 바꾸지 않음");
        Console.WriteLine("PASS WPF Home Assistant 새로고침과 상태 툴팁, 기기 목록 위치 유지");

        double DashboardTop()
        {
            var size = new Size(700, 340);
            card.Measure(size);
            card.Arrange(new Rect(size));
            card.UpdateLayout();
            return dashboard.TranslatePoint(new Point(), card).Y;
        }

        object Refresh(string status, string body)
        {
            var server = Task.Run(async () =>
            {
                using var connection = await listener.AcceptTcpClientAsync();
                using var stream = connection.GetStream();
                using var reader = new StreamReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);
                while (await reader.ReadLineAsync() is { Length: > 0 }) { }
                await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 {status}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}"));
            });
            var refresh = Dispatcher.CurrentDispatcher.Invoke(
                () => (Task)Call(widget, "RefreshAsync", false, true)!, DispatcherPriority.Normal);
            Check(spinner.Visibility == Visibility.Visible, "조회 중 새로고침 자리에서 진행 표시");
            var done = Task.WhenAll(refresh, server)
                .WaitAsync(TimeSpan.FromSeconds(16));
            var frame = new DispatcherFrame();
            _ = done.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            Dispatcher.PushFrame(frame);
            done.GetAwaiter().GetResult();
            var details = (string)((Border)Field(widget, "connectionStatus").GetValue(widget)!).ToolTip;
            Check(details.Contains("가상 머신") && details.Contains("미니빅 브리지"), "상세 확인은 툴팁에서 제공함");
            return details.Split('\n')[0];
        }
    }

    private static void CheckDesktopTheme(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var dark = Enum.Parse(TypeOf("DayBoxTheme"), "Dark");
        Call(store, "SaveTheme", Create("ThemePreference", dark));
        TypeOf("App").GetMethod("ApplyTheme", Members)!.Invoke(null, [dark]);
        var panel = (UserControl)Create("ProductPanel", store);
        Field(panel, "panelVisible").SetValue(panel, false);
        using var host = new HwndSource(new HwndSourceParameters("DayBox.ThemeTest") { Width = 900, Height = 690 });
        host.RootVisual = panel;
        var brand = (TextBlock)Field(panel, "BrandName").GetValue(panel)!;
        var menu = (Button)Field(panel, "PanelMenuButton").GetValue(panel)!;
        var strip = (Border)Field(panel, "WeekdayStrip").GetValue(panel)!;
        panel.UpdateLayout();
        menu.ApplyTemplate();
        var frame = (Border)menu.Template.FindName("Frame", menu);
        CheckColors("시작 다크");
        Apply("Light");
        CheckColors("화이트 전환");
        foreach (var (tab, title) in new[] { ("Home", "HomeHeading"), ("Deck", "DeckTitle"), ("Calendar", "MonthTitle") })
        {
            Call(panel, "SelectPanelTab", Enum.Parse(TypeOf("PanelTab"), tab));
            var heading = (TextBlock)Field(panel, title).GetValue(panel)!;
            Check(heading.Visibility == Visibility.Visible && BrushColor(heading.Foreground) == BrushColor("TextBrush"),
                $"{tab} 제목에 화이트 모드 본문색 적용");
        }
        Call(panel, "OpenSettings");
        var settingsTitle = (TextBlock)Field(panel, "SettingsPageTitle").GetValue(panel)!;
        Check(BrushColor(settingsTitle.Foreground) == BrushColor("TextBrush"), "설정 제목에 화이트 모드 본문색 적용");
        Apply("Dark");
        CheckColors("다크 복귀");
        Console.WriteLine("PASS WPF 바탕화면 호스트의 테마 전환과 Home·Deck·Calendar·설정의 공통 팔레트");

        void Apply(string mode)
        {
            Call(store, "SaveTheme", Create("ThemePreference", Enum.Parse(TypeOf("DayBoxTheme"), mode)));
            Call(panel, "RefreshTheme");
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }

        void CheckColors(string state)
        {
            Check(BrushColor(brand.Foreground) == BrushColor("TextBrush") &&
                BrushColor(frame.Background) == BrushColor("CardBrush") &&
                BrushColor(strip.Background) == BrushColor("RaisedBrush"), state);
        }

        static Color BrushColor(object brush) =>
            ((SolidColorBrush)(brush is string key ? Application.Current.FindResource(key) : brush)).Color;
    }

    private static void CheckScheduleDrop(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var panel = Create("ProductPanel", store);
        var options = Field(panel, "options").GetValue(panel)!;
        var days = (Grid)Field(panel, "Days").GetValue(panel)!;
        var day = new DateTime(2027, 2, 10);
        Field(panel, "anchor").SetValue(panel, day);
        Call(store, "SaveSchedule", Create("Schedule", 0L, "이동 확인", false, day.AddHours(9), day.AddHours(10),
            false, Enum.Parse(TypeOf("ScheduleReminder"), "None"), false, null));
        foreach (var copy in new[] { false, true })
        {
            options.GetType().GetProperty("MonthView")!.SetValue(options, copy);
            Call(panel, "RenderCalendar");
            var cell = days.Children.OfType<Button>().Single(b => Equals(b.Tag, day));
            Check(((StackPanel)cell.Content).IsHitTestVisible, "일정 마우스 입력 활성화");
            Call(panel, "DropSchedule", Call(store, "FindSchedule", 1L)!, day, day.AddDays(1), copy);
            var original = days.Children.OfType<Button>().Single(b => Equals(b.Tag, day));
            var target = days.Children.OfType<Button>().Single(b => Equals(b.Tag, day.AddDays(1)));
            Check(AutomationProperties.GetName(original).Contains(copy ? "일정 1건" : "일정 0건") &&
                AutomationProperties.GetName(target).Contains("일정 1건"), "이동 및 복사 후 날짜별 일정 표시");
            day = day.AddDays(1);
        }
        Console.WriteLine("PASS 이어 보기 이동 및 월간 보기 복사");
    }

    private static void CheckCalendarHolidays(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var panel = Create("ProductPanel", store);
        var options = Field(panel, "options").GetValue(panel)!;
        var holiday = new DateTime(2027, 2, 9);
        var days = (Grid)Field(panel, "Days").GetValue(panel)!;
        var holidayLookup = TypeOf("KoreanPublicHolidays").GetMethod("NameOn", Members)!;
        Check((string?)holidayLookup.Invoke(null, [new DateTime(2026, 2, 17)]) == "설날" &&
            (string?)holidayLookup.Invoke(null, [new DateTime(2027, 9, 15)]) == "추석" &&
            holidayLookup.Invoke(null, [new DateTime(2028, 1, 1)]) is null, "공휴일 데이터와 제공 연도 확인");

        Field(panel, "anchor").SetValue(panel, holiday);
        foreach (var monthView in new[] { false, true })
        {
            options.GetType().GetProperty("MonthView")!.SetValue(options, monthView);
            Call(panel, "RenderCalendar");
            var cell = days.Children.OfType<Button>().Single(button => Equals(button.Tag, holiday));
            Check(AutomationProperties.GetName(cell).Contains("대체공휴일 일정 0건") &&
                ((StackPanel)cell.Content).Children[0] is DockPanel heading &&
                heading.Children.OfType<TextBlock>().Any(text => text.Text == "대체공휴일"), "날짜 머리말만 공휴일 표시");
        }

        Field(panel, "compact").SetValue(panel, true);
        Call(panel, "RenderCalendar");
        var narrow = days.Children.OfType<Button>().Single(button => Equals(button.Tag, holiday));
        var narrowHeading = (DockPanel)((StackPanel)narrow.Content).Children[0];
        Check(DockPanel.GetDock(narrowHeading.Children[0]) == Dock.Top, "좁은 달력에서 날짜 아래에 공휴일 표시");

        var setting = options.GetType().GetProperty("ShowKoreanHolidays")!;
        setting.SetValue(options, false);
        Call(store, "SaveOptions", options);
        var saved = Call(store, "ReadOptions")!;
        Check(setting.GetValue(saved) is false, "공휴일 표시 끄기 저장");
        Field(panel, "options").SetValue(panel, saved);
        Call(panel, "RenderCalendar");
        var disabled = days.Children.OfType<Button>().Single(button => Equals(button.Tag, holiday));
        Check(AutomationProperties.GetName(disabled) == "2027-02-09 일정 0건", "끄면 날짜에 공휴일 이름 생략");
        var saturday = Cell(new DateTime(2027, 2, 13));
        var sunday = Cell(new DateTime(2027, 2, 14));
        Check(!Equals(saturday.Background, disabled.Background) && Equals(saturday.Background, sunday.Background) &&
            !Equals(DateLabel(saturday).Foreground, DateLabel(sunday).Foreground), "주말 칸 배경과 날짜색 구분");
        saved.GetType().GetProperty("DateColor")!.SetValue(saved, "#123456");
        Call(panel, "RenderCalendar");
        Check(DateLabel(Cell(new DateTime(2027, 2, 13))).Foreground.ToString() == "#FF123456", "사용자 날짜색 유지");
        saved.GetType().GetProperty("HighlightWeekend")!.SetValue(saved, false);
        Call(panel, "RenderCalendar");
        Check(Equals(Cell(new DateTime(2027, 2, 13)).Background, Cell(holiday).Background), "주말 강조 끄기");
        Console.WriteLine("PASS WPF 공휴일 날짜 칸, 일정 건수 분리, 주말 강조와 날짜색 설정");

        Button Cell(DateTime date) => days.Children.OfType<Button>().Single(button => Equals(button.Tag, date));
        static TextBlock DateLabel(Button cell) => (TextBlock)((StackPanel)cell.Content).Children[0];
    }

    private static void CheckAgendaLayout(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var today = DateTime.Today;
        var noReminder = Enum.Parse(TypeOf("ScheduleReminder"), "None");
        Save("종일 일정", true, today, today.AddDays(1));
        Save("오전 일정", false, today.AddHours(9), today.AddHours(10));
        Save(new string('A', 180), false, today.AddHours(15), today.AddHours(16));
        Save("내일 일정", false, today.AddDays(1).AddHours(9), today.AddDays(1).AddHours(10));
        var panel = Create("ProductPanel", store);
        Field(panel, "panelVisible").SetValue(panel, false);
        Call(panel, "SelectPanelTab", Enum.Parse(TypeOf("PanelTab"), "Home"));
        var card = (Border)Field(panel, "HomeAgendaCard").GetValue(panel)!;
        var rows = (StackPanel)Field(panel, "HomeAgenda").GetValue(panel)!;
        var heading = (ContentControl)Field(panel, "WidgetAgendaTitle").GetValue(panel)!;
        var listButton = (Button)Field(panel, "TodayAgendaButton").GetValue(panel)!;
        var kind = Enum.Parse(TypeOf("HomeWidgetKind"), "Agenda");
        card.Height = double.NaN;
        card.Margin = new Thickness(0);
        CheckSize(374, 152, 3, "일정 보기");
        CheckSize(204, 112, 1, "일정 보기");
        Check(Elements(rows).OfType<TextBlock>().Any(text => text.Text == "15:00 · 25분 남음") &&
            Elements(rows).OfType<TextBlock>().All(text => text.Text != "오전 일정" && text.Text != "종일 일정"),
            "작은 카드에서 지나간 일정 대신 다음 일정과 남은 시간을 표시");
        Call(panel, "RenderHomeAgenda", today.AddHours(16));
        Check(listButton.Tag is DateTime date && date == today.AddDays(1) &&
            Elements(rows).OfType<TextBlock>().Any(text => text.Text == "내일 일정"),
            "오늘 일정이 끝나면 다음 날 일정과 해당 날짜 목록을 표시");
        CheckSize(204, 132, 2, "외 1건");
        Save("네 번째 일정", false, today.AddHours(17), today.AddHours(18));
        CheckSize(204, 152, 3, "외 1건");
        Console.WriteLine("PASS WPF 오늘 일정의 크기별 표시 개수와 행 간격, 전체 목록 버튼");
        var formatUptime = panel.GetType().GetMethod("FormatUptime", Members)!;
        Check((string?)formatUptime.Invoke(null, [TimeSpan.FromHours(54)]) == "Uptime 2d 6h" &&
            (string?)formatUptime.Invoke(null, [TimeSpan.FromMinutes(42)]) == "Uptime 42m",
            "PC 가동 시간의 일·시간 및 분 표기");
        Console.WriteLine("PASS PC Status Uptime 표시 형식");

        void Save(string text, bool allDay, DateTime start, DateTime end) =>
            Call(store, "SaveSchedule", Create("Schedule", 0L, text, allDay, start, end, false, noReminder, false, null));

        void CheckSize(int width, int height, int visible, string label)
        {
            var density = Call(panel, "WidgetDensity", kind, (double)width, (double)height, false)!;
            Call(panel, "ApplyWidgetDensity", kind, density, true);
            Call(panel, "RenderHomeAgenda", today.AddHours(14).AddMinutes(35));
            // 연결되지 않은 테스트 카드에서도 크기 변경 후 새 행의 배치 반영
            card.UpdateLayout();
            card.Measure(new Size(width, double.PositiveInfinity));
            Check(card.DesiredSize.Height <= height, $"{width}×{height}에서 전체 내용 높이 {card.DesiredSize.Height}");
            card.Arrange(new Rect(0, 0, width, height));
            Check(rows.Children.Count == visible && (string)listButton.Content == label,
                $"{width}×{height}의 오늘 일정 수와 목록 버튼 문구");
            var first = (Border)rows.Children[0];
            var buttonPosition = listButton.TranslatePoint(new Point(), card);
            Check(buttonPosition.X >= heading.TranslatePoint(new Point(heading.ActualWidth, 0), card).X &&
                buttonPosition.Y + listButton.ActualHeight <= first.TranslatePoint(new Point(), card).Y,
                "일정 목록 버튼을 제목 오른쪽과 일정 행 위에 표시");
            Check(first.ActualHeight >= 25, "일정 행 높이 확보");
            if (visible == 3)
            {
                var second = (Border)rows.Children[1];
                var gap = second.TranslatePoint(new Point(), rows).Y - first.TranslatePoint(new Point(0, first.ActualHeight), rows).Y;
                var roundingTolerance = 1 / VisualTreeHelper.GetDpi(rows).DpiScaleY;
                Check(second.Margin.Top == 5 && gap >= 5 - roundingTolerance, "일정 세 건 표시 시 행 간격 확보");
            }
        }
    }

    private static void CheckWeatherLayout(Application application, string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var panel = Create("ProductPanel", store);
        var now = DateTimeOffset.UtcNow;
        var current = Create("WeatherReading", now.UtcDateTime, 4d, 0, null, null, null);
        var hours = Array.CreateInstance(TypeOf("WeatherReading"), 6);
        for (var index = 0; index < hours.Length; index++)
            hours.SetValue(Create("WeatherReading", now.UtcDateTime.AddHours(index + 1), 3d, 0, 10, null, null), index);
        Field(panel, "lastWeatherSuccess").SetValue(panel, now);
        Field(panel, "forecast").SetValue(panel, Create("WeatherForecast", current, hours,
            Array.CreateInstance(TypeOf("WeatherReading"), 0), 0));
        var card = (Border)Call(panel, "CreateWeatherCard", Enum.Parse(TypeOf("WidgetSize"), "Medium"))!;
        TextElement.SetFontFamily(card, (FontFamily)application.Resources["DayBoxFont"]);
        TextElement.SetFontSize(card, 13);

        foreach (var (width, height, range) in new[] { (364, 154, "앞으로 6시간"), (225, 178, "앞으로 3시간"), (205, 152, "") })
        {
            var size = new Size(width, height);
            Call(panel, "FitWeather", (double)width, (double)height, false);
            card.Measure(size);
            card.Arrange(new Rect(size));
            var texts = Elements(card).OfType<TextBlock>().ToArray();
            var reference = texts.Single(text => text.Text.EndsWith(" 기준"));
            var refresh = Elements(card).OfType<Button>().Single();
            var location = texts.Single(text => text.Text == "현재 위치");
            var attribution = texts.Single(text => text.Inlines.OfType<Hyperlink>().Any());
            var rangeLabel = texts.SingleOrDefault(text => text.Text.StartsWith("앞으로 "));
            Check((rangeLabel?.Text ?? "") == range, $"{width}×{height}에 맞는 예보 범위 표시");
            Check(Right(reference) <= Left(refresh) && Top(reference) < Top(location), "기준 시각은 새로고침 왼쪽 상단에 표시");
            Check(Right(attribution) <= width - card.Padding.Right, "좁은 카드에서 출처 링크가 잘리지 않음");
            if (width == 364)
            {
                Check(rangeLabel is not null && Top(location) == Top(rangeLabel) && Top(location) == Top(attribution) &&
                    Right(location) < Left(rangeLabel) && Right(rangeLabel) < Left(attribution), "넓은 카드의 위치·예보 범위·출처를 한 줄에 표시");
                var hoursGrid = Elements(card).OfType<System.Windows.Controls.Primitives.UniformGrid>().Single();
                var bottomGap = height - Top(hoursGrid) - hoursGrid.ActualHeight;
                Check(bottomGap is >= 6 and <= 24, "기본 높이에서 시간별 예보 아래 여백 분산");
            }
        }

        var days = Array.CreateInstance(TypeOf("WeatherReading"), 7);
        for (var index = 0; index < days.Length; index++)
            days.SetValue(Create("WeatherReading", now.UtcDateTime.Date.AddDays(index), null, 0, 10, 2d, 16d), index);
        Field(panel, "forecast").SetValue(panel, Create("WeatherForecast", current, hours, days, 0));
        foreach (var (width, height, hourCount, showDays) in new[]
        {
            (205, 218, 3, false), (205, 236, 6, false), (350, 204, 0, true), (350, 250, 0, true), (350, 258, 6, true),
            (205, 277, 0, true), (205, 365, 0, true), (205, 392, 6, true), (364, 154, 6, false)
        })
        {
            var size = new Size(width, height);
            Call(panel, "FitWeather", (double)width, (double)height, false);
            card.Measure(size);
            card.Arrange(new Rect(size));
            card.UpdateLayout();
            var texts = Elements(card).OfType<TextBlock>().ToArray();
            Check(texts.Count(text => DateTime.TryParseExact(text.Text, "HH:mm", null, System.Globalization.DateTimeStyles.None, out _)) == hourCount,
                $"{width}×{height}에서 시간별 예보 개수");
            Check(texts.Any(text => text.Text.StartsWith("7일 예보")) == showDays, $"{width}×{height}에서 7일 예보 전환");
            Check(((ScrollViewer)card.Child).ScrollableHeight <= 1, $"{width}×{height}에서 날씨 예보 전체 표시");
        }
        Console.WriteLine("PASS WPF 날씨 카드의 크기별 예보 범위, 기준 시각, 출처 및 남는 높이 배분");

        double Left(FrameworkElement element) => element.TranslatePoint(new Point(), card).X;
        double Right(FrameworkElement element) => Left(element) + element.ActualWidth;
        double Top(FrameworkElement element) => element.TranslatePoint(new Point(), card).Y;
    }

    private static void CheckBrightnessRecovery(string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var widgets = (Array)System.Text.Json.JsonSerializer.Deserialize(
            """[{"Kind":11}]""", TypeOf("HomeWidget").MakeArrayType())!;
        Call(store, "SaveHomeWidgets", widgets);
        var panel = (FrameworkElement)Create("ProductPanel", store);
        Field(panel, "panelVisible").SetValue(panel, false);
        Call(panel, "SelectPanelTab", Enum.Parse(TypeOf("PanelTab"), "Home"));
        var size = new Size(1050, 900);
        panel.Measure(size);
        panel.Arrange(new Rect(size));
        panel.UpdateLayout();
        var card = (Border)Field(panel, "brightnessWidget").GetValue(panel)!;
        var controller = Field(panel, "brightness").GetValue(panel)!;
        var rows = (StackPanel)Field(card, "rows").GetValue(card)!;
        var retry = (DispatcherTimer)Field(card, "retry").GetValue(card)!;
        var emptyHeight = card.Height;
        Field(panel, "panelVisible").SetValue(panel, true);
        Publish(3);
        var availableHeight = card.Height;
        Check(availableHeight > emptyHeight && rows.Children.Count == 3, "밝기 응답으로 자동 높이 갱신");
        Publish(0);
        Check(card.Height == availableHeight && rows.Children[0] is TextBlock && retry.IsEnabled,
            "밝기 조회가 비어도 높이 유지와 재조회 예약");
        Publish(3);
        Check(card.Height == availableHeight && rows.Children.Count == 3 && !retry.IsEnabled,
            "편집 없이 밝기 슬라이더 복원 및 재조회 종료");
        Call(card, "SetActive", false);
        Console.WriteLine("PASS WPF 밝기 조회 중단 시 높이 유지, 편집 없이 목록 복원");

        void Publish(int count)
        {
            var monitors = Array.CreateInstance(TypeOf("BrightnessMonitor"), count);
            for (var i = 0; i < count; i++)
                monitors.SetValue(Create("BrightnessMonitor", $"test{i}", $"화면 {i}", 50), i);
            card.GetType().GetProperty("Active", Members)!.SetValue(card, true);
            controller.GetType().GetProperty("Monitors", Members)!.SetValue(controller, monitors);
            ((Action)Field(controller, "Changed").GetValue(controller)!).Invoke();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }

    private static void CheckLayout(Application application, string database)
    {
        using var store = (IDisposable)Create("CalendarStore", database);
        var panel = Create("ProductPanel", store);
        Field(panel, "panelVisible").SetValue(panel, false);
        var now = DateTimeOffset.UtcNow;
        var sessions = Array.CreateInstance(TypeOf("AgentSession"), 3);
        sessions.SetValue(Create("AgentSession", "active", new string('A', 140), @"C:\QA", now, true, null), 0);
        sessions.SetValue(Create("AgentSession", "complete", "완료", @"C:\QA", now.AddMinutes(-3), false, now.AddMinutes(-2)), 1);
        sessions.SetValue(Create("AgentSession", "other", "최근 세션", @"C:\QA", now.AddMinutes(-9), false, null), 2);
        var limits = Array.CreateInstance(TypeOf("AgentLimit"), 2);
        limits.SetValue(Create("AgentLimit", 10080, 15d, now.AddDays(6), now), 0);
        limits.SetValue(Create("AgentLimit", 300, 38d, now.AddHours(3), now), 1);
        var reading = Create("AgentReading", limits, sessions, now, null);
        Field(panel, "lastCodex").SetValue(panel, reading);
        Field(panel, "lastClaude").SetValue(panel, reading);
        var all = Enum.Parse(TypeOf("AgentProvider"), "All");
        var card = (Border)Call(panel, "CreateAgentCard", all)!;
        TextElement.SetFontFamily(card, (FontFamily)application.Resources["DayBoxFont"]);
        TextElement.SetFontSize(card, 13);

        foreach (var (width, boundary) in new[] { (208, 312), (364, 312), (380, 272), (500, 272) })
        {
            Check(Fit(width, 112) == 0, $"{width}×112에 세션 표시");
            Check(Fit(width, boundary - 1) == 3, $"{width}×{boundary - 1}에서 세션 3개 확인");
            Check(Fit(width, boundary) == 3, $"{width}×{boundary}에서 세션 수 감소");
            Check(Fit(width, 380) == 3, $"{width}×380에서 최대 세션 수 확인");
            Check(Elements(card).OfType<TextBlock>().Any(text => text.Text == "최근 세션"), "충분한 높이에서 상세 제목 표시");
        }
        Console.WriteLine("PASS WPF AI Usage의 최소 크기, 두 제공자의 높이 전환, 상세 모드 및 세션 버튼");

        int Fit(int width, int height)
        {
            var size = new Size(width, height);
            Call(panel, "FitAgents", (double)width, (double)height, false);
            card.Measure(size);
            card.Arrange(new Rect(size));
            var resets = Elements(card).OfType<TextBlock>()
                .Where(text => text.Inlines.FirstInline is Run { Text: "Reset " }).ToArray();
            Check(resets.Length >= 2, $"{width}×{height}에서 두 제공자의 리셋 정보 표시");
            foreach (var deadline in new[] { now.AddDays(6), now.AddHours(3) })
            {
                var date = deadline.ToLocalTime().ToString("M'/'d HH':'mm", System.Globalization.CultureInfo.InvariantCulture);
                Check(resets.Any(text => text.Inlines.LastInline is Run run && run.Text == date),
                    $"{width}×{height}에서 현지 리셋 시각 표시");
            }
            foreach (var reset in resets)
            {
                var origin = reset.TranslatePoint(new Point(0, 0), card);
                Check(reset.DesiredSize.Width - reset.Margin.Left - reset.Margin.Right <= reset.ActualWidth + 1 &&
                    origin.X + reset.ActualWidth <= width + 1 && origin.Y + reset.ActualHeight <= height + 1,
                    $"{width}×{height}에서 리셋 정보 잘림");
            }
            var buttons = Elements(card).OfType<Button>().ToArray();
            Check(buttons.Where(button => button.ToolTip is "세션 열기 옵션").All(button => button.ActualWidth >= 32), "세션 옵션 버튼 최소 폭");
            return buttons.Count(button => AutomationProperties.GetName(button) is { } name &&
                (name.StartsWith("Codex ", StringComparison.Ordinal) || name.StartsWith("Claude Code ", StringComparison.Ordinal)));
        }
    }

    private static Type TypeOf(string name) => DayBox.GetType($"DayBox.{name}", throwOnError: true)!;
    private static object Create(string name, params object?[] args) => Activator.CreateInstance(TypeOf(name), Members, null, args, null)!;
    private static FieldInfo Field(object target, string name) => target.GetType().GetField(name, Members)!;
    private static object? Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Members)!.Invoke(target, args);

    private static IEnumerable<DependencyObject> Elements(DependencyObject parent)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Elements(child)) yield return descendant;
        }
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
