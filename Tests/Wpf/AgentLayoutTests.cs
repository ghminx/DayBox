using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

internal static class AgentLayoutTests
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly Assembly DayBox = Assembly.Load("DayBox");

    [STAThread]
    private static void Main(string[] args)
    {
        if (HomeAssistantSetupTests.RunMock(args)) return;
        HomeAssistantSetupTests.RunAsync().GetAwaiter().GetResult();
        CheckBluetoothBridgeArchive();
        UpdateRegistrationTests.Run();
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var fontPath = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts") + Path.DirectorySeparatorChar);
        application.Resources["DayBoxFont"] = new FontFamily(fontPath, "./#NanumSquare");
        application.Resources["DayBoxSemiBold"] = new FontFamily(fontPath, "./#NanumSquare Bold");
        application.Resources["DayBoxBold"] = new FontFamily(fontPath, "./#NanumSquare ExtraBold");
        application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DayBox;component/Theme.xaml", UriKind.Relative) });
        CheckMiniBigDialog(application);
        CheckMediaTransition();
        CheckMediaLayoutStability();

        var profile = Directory.CreateTempSubdirectory("daybox-wpf-tests-");
        try { CheckLayout(application, Path.Combine(profile.FullName, "daybox.db")); }
        finally { profile.Delete(recursive: true); }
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
