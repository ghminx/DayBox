using System.Diagnostics;

namespace DayBox;

internal static class ProcessWidgetTests
{
    internal static void RestoreWidget(string folder)
    {
        var path = Path.Combine(folder, "processes.db");
        var widget = new HomeWidget(HomeWidgetKind.Processes);
        var tab = new UserTab(Guid.NewGuid(), "프로세스", [widget]);
        using (var store = new CalendarStore(path))
        {
            store.SaveHomeWidgets([widget]);
            store.SaveUserTabsAndPanelState([tab], new(PanelTab.Home, CustomTabId: tab.Id));
        }
        using var reopened = new CalendarStore(path);
        Check(reopened.ReadHomeWidgets() is [{ Kind: HomeWidgetKind.Processes }], "홈 프로세스 위젯 복원");
        Check(reopened.ReadPanelConfiguration().Item2 is [{ Widgets: [{ Kind: HomeWidgetKind.Processes }] }], "사용자 탭 프로세스 위젯 복원");
        Check(WidgetGrid.Arrange([widget], true) is [{ Width: 6, Height: 8 }], "넓은 초기 크기");
        Check(WidgetGrid.Arrange([widget], false) is [{ Width: 3, Height: 8 }], "좁은 초기 크기");
    }

    internal static void GroupByVerifiedApp()
    {
        var readings = new ProcessReading[]
        {
            new(new(101, 1, "Main", null, true, "Sample!App"), 4, 100),
            new(new(102, 2, "Worker", null, false, "sample!app"), 3, 200),
            new(new(103, 3, "msedgewebview2", null, false), 2, 150),
            new(new(104, 4, "msedgewebview2", null, false), 1, 50),
            new(new(105, 5, "Other", null, true, "Sample!OtherApp"), 0, null),
            new(new(106, 1, "msedgewebview2", null, false), 2, 60)
        };
        var parents = new Dictionary<int, int> { [103] = 101, [104] = 103, [106] = 105 };
        var groups = new WindowsProcessSampler().Group(readings, parents);
        var app = groups.Single(group => group.AppId == "Sample!App");
        Check(app.Processes.Select(process => process.Target.Id).SequenceEqual([101, 102, 103, 104]), "앱 식별자와 확인된 WebView 부모로 묶기");
        Check(app.Memory == 500 && app.Cpu == 10, "묶음의 CPU·전용 메모리 합산");
        Check(groups.Single(group => group.AppId == "Sample!OtherApp").Memory is null,
            "재사용된 부모 PID 제외 및 조회 불가 메모리를 0으로 표시하지 않음");
        Check(groups.Single(group => group.AppId is null).Processes is [{ Target.Id: 106 }], "소유 앱을 확인할 수 없는 WebView 분리");
    }

    internal static void ControlOnlyTheSelectedProcess()
    {
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var start = new ProcessStartInfo(powershell) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { "-NoProfile", "-STA", "-Command",
            "Add-Type -AssemblyName System.Windows.Forms; $form = New-Object System.Windows.Forms.Form; $form.Text = 'DayBox process test'; [void]$form.ShowDialog()" })
            start.ArgumentList.Add(argument);
        using var child = Process.Start(start) ?? throw new InvalidOperationException("시험 프로세스 실행 실패");
        try
        {
            var sampler = new WindowsProcessSampler();
            ProcessReading? selected = null;
            for (var attempt = 0; attempt < 100 && !child.HasExited; attempt++)
            {
                var current = sampler.Read().SelectMany(group => group.Processes).FirstOrDefault(item => item.Target.Id == child.Id);
                if (current is { Target.HasWindow: true, Cpu: not null }) { selected = current; break; }
                Thread.Sleep(100);
            }
            if (selected?.Target is not { } target) throw new InvalidOperationException("시험 창과 두 번째 샘플을 찾을 수 없습니다.");
            Check(selected.Memory is > 0 && selected.Memory <= child.WorkingSet64 && target.Path is not null,
                "공유 페이지를 제외한 전용 작업 집합 및 실행 파일 경로");
            Check(WindowsProcessSampler.Act(target with { Started = target.Started - 1 }, true) == ProcessActionResult.Exited && !child.HasExited,
                "시작 시각이 바뀐 대상 보호");
            Check(WindowsProcessSampler.Act(target with { Name = "explorer" }, true) == ProcessActionResult.Protected && !child.HasExited,
                "Windows 핵심 프로세스 보호");
            Check(WindowsProcessSampler.Act(target with { Id = Environment.ProcessId }, true) == ProcessActionResult.Protected,
                "자체 프로세스 보호");
            Check(WindowsProcessSampler.Act(target, false) == ProcessActionResult.Requested && child.WaitForExit(5000), "정상 닫기");
        }
        finally { if (!child.HasExited) child.Kill(); }

        var background = new ProcessStartInfo(powershell) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { "-NoProfile", "-Command", "Start-Sleep -Seconds 30" }) background.ArgumentList.Add(argument);
        using var worker = Process.Start(background) ?? throw new InvalidOperationException("시험 작업 실행 실패");
        try
        {
            var sampler = new WindowsProcessSampler();
            var target = sampler.Read().SelectMany(group => group.Processes).Single(item => item.Target.Id == worker.Id).Target;
            Check(WindowsProcessSampler.Act(target, false) == ProcessActionResult.NoWindow && !worker.HasExited, "창 없는 프로세스 닫기 거부");
            Check(WindowsProcessSampler.Act(target, true) == ProcessActionResult.Requested && worker.WaitForExit(5000), "선택한 시험 작업 강제 종료");
        }
        finally { if (!worker.HasExited) worker.Kill(); }
        Console.WriteLine("프로세스 위젯 저장, 보호, 정상 닫기 및 강제 종료 확인");
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException($"프로세스 위젯 시험 실패 · {label}");
    }
}
