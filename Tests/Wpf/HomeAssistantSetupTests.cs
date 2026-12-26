using System.Diagnostics;
using System.IO;
using System.Reflection;

internal static class HomeAssistantSetupTests
{
    private const string FixtureDirectory = "DAYBOX_WPF_TEST_VBOX_FIXTURE";
    private const string FixtureId = "00112233-4455-6677-8899-aabbccddeeff";

    internal static bool RunMock(string[] args)
    {
        if (Environment.GetEnvironmentVariable(FixtureDirectory) is not { } folder) return false;
        switch (args)
        {
            case ["list", "vms"]:
                foreach (var name in File.ReadLines(Path.Combine(folder, "machines"))) Console.WriteLine(name);
                break;
            case ["showvminfo", FixtureId, "--machinereadable"]:
                var state = File.Exists(Path.Combine(folder, "running")) ? "running" :
                    File.Exists(Path.Combine(folder, "discarded")) || File.Exists(Path.Combine(folder, "powered-off")) ? "poweroff" :
                    File.Exists(Path.Combine(folder, "damaged")) ? "aborted-saved" : "saved";
                Console.WriteLine($"VMState=\"{state}\"");
                if (state == "running")
                {
                    Console.WriteLine("Forwarding(0)=\"daybox-web,tcp,127.0.0.1,8123,,80\"");
                    Console.WriteLine("VMStateChangeTime=\"2026-01-01T00:00:00.123000000\"");
                }
                else Console.WriteLine($"VMStateChangeTime=\"{(File.Exists(Path.Combine(folder, "changed")) ? "changed" : "original")}\"");
                Console.WriteLine($"LogFldr=\"{folder}\"");
                break;
            case ["controlvm", FixtureId, "poweroff"]:
                File.Delete(Path.Combine(folder, "running"));
                File.WriteAllText(Path.Combine(folder, "reset"), "");
                break;
            case ["startvm", FixtureId, "--type", "headless"]:
                if (File.Exists(Path.Combine(folder, "failed")) && !File.Exists(Path.Combine(folder, "discarded")))
                {
                    if (File.Exists(Path.Combine(folder, "damaged")) && !File.Exists(Path.Combine(folder, "stale")))
                        File.WriteAllText(Path.Combine(folder, "VBox.log"), "The saved state file is invalid (VERR_SSM_INTEGRITY_FOOTER).");
                    Environment.ExitCode = 1;
                    break;
                }
                File.WriteAllText(Path.Combine(folder, "starting"), Environment.ProcessId.ToString());
                File.Move(Path.Combine(folder, "starting"), Path.Combine(folder, "started"));
                if (File.Exists(Path.Combine(folder, "complete-start"))) File.WriteAllText(Path.Combine(folder, "running"), "");
                else Thread.Sleep(TimeSpan.FromSeconds(20));
                break;
            case ["discardstate", FixtureId]:
                File.WriteAllText(Path.Combine(folder, "discarded"), "");
                break;
            default:
                throw new InvalidOperationException("예상과 다른 가상 머신 명령");
        }
        return true;
    }

    internal static async Task RunAsync()
    {
        CheckTransportPolicy();
        var profile = Directory.CreateTempSubdirectory("daybox-vbox-tests-");
        var executable = Path.Combine(AppContext.BaseDirectory, "DayBox.WpfTests.exe");
        var setup = Assembly.Load("DayBox").GetType("DayBox.HomeAssistantSetup", throwOnError: true)!;
        var find = setup.GetMethod("FindVirtualMachineAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        var start = setup.GetMethod("StartAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        var autoStart = setup.GetMethod("StartRegisteredMachineAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        var list = Path.Combine(profile.FullName, "machines");
        var marker = Path.Combine(profile.FullName, "started");
        Environment.SetEnvironmentVariable(FixtureDirectory, profile.FullName);
        try
        {
            File.WriteAllText(list, "");
            Check(await Discover() is (null, false), "미등록 가상 머신 판별");
            await StartRegistered();
            Check(!File.Exists(marker), "미등록 가상 머신 자동 시작 제외");
            File.WriteAllText(list, $"\"Home Assistant\" {{{FixtureId}}}\n");
            var (machine, multiple) = await Discover();
            Check(!multiple && machine?.GetType().GetProperty("State")?.GetValue(machine) is "saved", "등록된 가상 머신의 상태 조회");
            File.AppendAllText(list, "\"HAOS\" {11112233-4455-6677-8899-aabbccddeeff}\n");
            Check(await Discover() is (null, true), "여러 VM 등록 상태 판별");
            await StartRegistered();
            Check(!File.Exists(marker), "여러 대 등록 시 자동 시작 제외");

            using var cancel = new CancellationTokenSource();
            var pending = (Task)start.Invoke(null, [machine, cancel.Token])!;
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                while (!File.Exists(marker)) await Task.Delay(25, deadline.Token);
                var processId = int.Parse(File.ReadAllText(marker));
                cancel.Cancel();
                try
                {
                    await pending;
                    throw new InvalidOperationException("가상 머신 시작 명령의 취소 누락");
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
                try
                {
                    using var process = Process.GetProcessById(processId);
                    Check(process.HasExited, "취소 후 명령 프로세스 잔류");
                }
                catch (ArgumentException) { }
            }
            finally
            {
                cancel.Cancel();
                try { await pending; }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
            }
            File.Delete(marker);
            File.WriteAllText(list, $"\"Home Assistant\" {{{FixtureId}}}\n");
            File.WriteAllText(Path.Combine(profile.FullName, "complete-start"), "");
            await StartRegistered();
            Check(File.Exists(marker), "저장된 가상 머신 자동 시작");
            File.Delete(marker);
            await StartRegistered();
            Check(!File.Exists(marker), "실행 중인 가상 머신 중복 시작 제외");
            var running = (await Discover()).Item1;
            var since = await (Task<DateTimeOffset?>)setup.GetMethod("RunningSinceAsync", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [running, CancellationToken.None])!;
            Check(since == DateTimeOffset.Parse("2026-01-01T00:00:00.123Z"), "가상 머신 부팅 시각 판별");
            var restart = setup.GetMethod("RestartAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
            Task<bool> Restart(DateTimeOffset started, bool online = false)
            {
                Func<Uri, CancellationToken, Task<bool>> probe = (_, _) => Task.FromResult(online);
                return (Task<bool>)restart.Invoke(null, [running, started, CancellationToken.None, probe])!;
            }
            var reset = Path.Combine(profile.FullName, "reset");
            Check(!await Restart(since!.Value, true), "확인 중 서버 복구 시 재시작 제외");
            Check(!await Restart(since!.Value.AddSeconds(-5)), "다른 부팅 세션 재시작 제외");
            Check(!await Restart(DateTimeOffset.UtcNow) && !File.Exists(reset),
                "부팅 직후 재시작 차단");
            Check(await Restart(since!.Value) && File.Exists(reset) && File.Exists(marker), "무응답 가상 머신 재시작");
            File.Delete(marker);
            File.Delete(Path.Combine(profile.FullName, "running"));
            File.WriteAllText(Path.Combine(profile.FullName, "powered-off"), "");
            var off = (await Discover()).Item1;
            await (Task)start.Invoke(null, [off, CancellationToken.None])!;
            Check(File.Exists(marker) && !File.Exists(Path.Combine(profile.FullName, "discarded")), "꺼진 VM은 저장 상태 변경 없이 시작함");
            File.Delete(marker);
            File.Delete(Path.Combine(profile.FullName, "powered-off"));
            File.Delete(Path.Combine(profile.FullName, "running"));
            File.WriteAllText(Path.Combine(profile.FullName, "damaged"), "");
            File.WriteAllText(Path.Combine(profile.FullName, "failed"), "");
            var recovery = await FailedStart();
            Check(recovery.GetType().Name == "HomeAssistantSavedStateException" &&
                !File.Exists(Path.Combine(profile.FullName, "discarded")), "새 손상 로그로 진단하되 아직 저장 상태는 유지함");
            var coldBoot = setup.GetMethod("ColdBootAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
            File.WriteAllText(Path.Combine(profile.FullName, "changed"), "");
            Check(!await (Task<bool>)coldBoot.Invoke(null, [recovery, CancellationToken.None])! &&
                !File.Exists(Path.Combine(profile.FullName, "discarded")), "확인 이후 상태가 바뀌었으면 해제하지 않음");
            File.Delete(Path.Combine(profile.FullName, "changed"));
            File.WriteAllText(Path.Combine(profile.FullName, "stale"), "");
            File.SetLastWriteTimeUtc(Path.Combine(profile.FullName, "VBox.log"), DateTime.UtcNow.AddMinutes(-5));
            Check((await FailedStart()).GetType() == typeof(IOException), "이전 손상 로그로 이번 시작 실패를 판정하지 않음");
            Check(await (Task<bool>)coldBoot.Invoke(null, [recovery, CancellationToken.None])! && File.Exists(marker) &&
                File.Exists(Path.Combine(profile.FullName, "discarded")), "승인한 저장 상태 해제 후 처음부터 부팅");
            Console.WriteLine("PASS Home Assistant 가상 머신 0·1·여러 대 판별과 시작 명령 취소");
            Console.WriteLine("PASS Home Assistant 자동 시작과 미등록·여러 대·이미 실행 중일 때 제외");
            Console.WriteLine("PASS Home Assistant 저장 상태 손상 확인, 오래된 로그 제외, 상태 변경 보호 및 복구 시작");
        }
        finally
        {
            Environment.SetEnvironmentVariable(FixtureDirectory, null);
            profile.Delete(recursive: true);
        }

        async Task<(object?, bool)> Discover()
        {
            var pending = (Task)find.Invoke(null, [executable, CancellationToken.None])!;
            await pending;
            var result = pending.GetType().GetProperty("Result")!.GetValue(pending)!;
            return (result.GetType().GetField("Item1")!.GetValue(result), (bool)result.GetType().GetField("Item2")!.GetValue(result)!);
        }

        Task StartRegistered() => (Task)autoStart.Invoke(null, [executable, CancellationToken.None])!;

        async Task<IOException> FailedStart()
        {
            var found = (await Discover()).Item1;
            try { await (Task)start.Invoke(null, [found, CancellationToken.None])!; }
            catch (IOException ex) { return ex; }
            throw new InvalidOperationException("시작 실패가 보고되지 않음");
        }
    }

    private static void CheckTransportPolicy()
    {
        var client = Assembly.Load("DayBox").GetType("DayBox.HomeAssistantClient", throwOnError: true)!;
        var parse = client.GetMethod("ParseAddress", BindingFlags.NonPublic | BindingFlags.Static)!;
        var input = client.GetMethod("FromInput", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (var address in new[] { "http://127.0.0.1:8123/", "http://[::1]:8123/", "http://localhost:8123/", "https://homeassistant.example/" })
            Check(parse.Invoke(null, [address]) is Uri, "안전한 Home Assistant 주소 허용");
        foreach (var address in new[] { "http://192.168.1.20:8123/", "http://homeassistant.local:8123/", "http://127.example/" })
        {
            try
            {
                input.Invoke(null, [address, "fixture-token"]);
                throw new InvalidOperationException("다른 기기의 HTTP 주소에 토큰 사용을 허용함");
            }
            catch (TargetInvocationException ex) when (ex.InnerException is InvalidDataException) { }
        }
        Console.WriteLine("PASS Home Assistant 원격 HTTP 거부, 로컬 HTTP 및 HTTPS 허용");
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
