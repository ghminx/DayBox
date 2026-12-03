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
        UpdateRegistrationTests.Run();
        var application = new Application();
        var fontPath = new Uri(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts") + Path.DirectorySeparatorChar);
        application.Resources["DayBoxFont"] = new FontFamily(fontPath, "./#NanumSquare");
        application.Resources["DayBoxSemiBold"] = new FontFamily(fontPath, "./#NanumSquare Bold");
        application.Resources["DayBoxBold"] = new FontFamily(fontPath, "./#NanumSquare ExtraBold");
        application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DayBox;component/Theme.xaml", UriKind.Relative) });
        CheckMediaTransition();

        var profile = Directory.CreateTempSubdirectory("daybox-wpf-tests-");
        try { CheckLayout(application, Path.Combine(profile.FullName, "daybox.db")); }
        finally { profile.Delete(recursive: true); }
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
        var frame = new DispatcherFrame();
        var deadline = new DispatcherTimer { Interval = delay.Interval + TimeSpan.FromMilliseconds(250) };
        deadline.Tick += (_, _) => { deadline.Stop(); frame.Continue = false; };
        deadline.Start();
        Dispatcher.PushFrame(frame);
        Check(player.Visibility == Visibility.Collapsed && links.Visibility == Visibility.Visible,
            "대기 이후에도 세션이 없으면 바로가기 표시");
        Console.WriteLine("PASS 미디어 전환 중 재생 카드 유지 및 실제 세션 종료 뒤 바로가기 복귀");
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
