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
                Console.WriteLine("VMState=\"saved\"");
                break;
            case ["startvm", FixtureId, "--type", "headless"]:
                File.WriteAllText(Path.Combine(folder, "starting"), Environment.ProcessId.ToString());
                File.Move(Path.Combine(folder, "starting"), Path.Combine(folder, "started"));
                Thread.Sleep(TimeSpan.FromSeconds(20));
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
        var list = Path.Combine(profile.FullName, "machines");
        var marker = Path.Combine(profile.FullName, "started");
        Environment.SetEnvironmentVariable(FixtureDirectory, profile.FullName);
        try
        {
            File.WriteAllText(list, "");
            Check(await Discover() is (null, false), "미등록 가상 머신 판별");
            File.WriteAllText(list, $"\"Home Assistant\" {{{FixtureId}}}\n");
            var (machine, multiple) = await Discover();
            Check(!multiple && machine?.GetType().GetProperty("State")?.GetValue(machine) is "saved", "등록된 가상 머신의 상태 조회");
            File.AppendAllText(list, "\"HAOS\" {11112233-4455-6677-8899-aabbccddeeff}\n");
            Check(await Discover() is (null, true), "여러 VM 등록 상태 판별");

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
            Console.WriteLine("PASS Home Assistant 가상 머신 0·1·여러 대 판별과 시작 명령 취소");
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
