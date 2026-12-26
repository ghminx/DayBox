using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace DayBox;

internal sealed record HomeAssistantVirtualMachine(string Executable, Guid Id, string Name, string? State)
{
    internal bool HasSavedState => State is "saved" or "aborted-saved";
    internal bool CanStart => HasSavedState || State is "poweroff" or "aborted" or "paused";
}

internal sealed class HomeAssistantSavedStateException(HomeAssistantVirtualMachine machine, string stateChangedAt)
    : IOException("Home Assistant 가상 머신의 저장 상태가 손상됐습니다.")
{
    internal HomeAssistantVirtualMachine Machine { get; } = machine;
    internal string StateChangedAt { get; } = stateChangedAt;
}

internal static class HomeAssistantSetup
{
    private static readonly SemaphoreSlim MachineStart = new(1, 1);
    internal static readonly Uri LocalAddress = new("http://127.0.0.1:8123/");
    internal static readonly Uri NetworkAddress = new("http://homeassistant.local:8123/");
    internal static readonly Uri WindowsGuide = new("https://www.home-assistant.io/installation/windows/");
    internal static readonly Uri VirtualBoxDownloads = new("https://www.oracle.com/virtualization/technologies/vm/downloads/virtualbox-downloads.html");

    internal static async Task<Uri?> FindServerAsync(CancellationToken token)
    {
        if (await IsServerAsync(LocalAddress, token)) return LocalAddress;
        return await IsServerAsync(NetworkAddress, token) ? NetworkAddress : null;
    }

    internal static async Task StartConfiguredMachineAsync(string profilePath, CancellationToken token)
    {
        if (HomeAssistantClient.Load(profilePath)?.BaseUri is not { IsLoopback: true } address ||
            await IsServerAsync(address, token) || VirtualBoxExecutable() is not { } executable) return;
        await StartRegisteredMachineAsync(executable, token);
    }

    internal static async Task StartRegisteredMachineAsync(string executable, CancellationToken token)
    {
        var (machine, _) = await FindVirtualMachineAsync(executable, token);
        if (machine?.CanStart == true) await StartAsync(machine, token);
    }

    internal static async Task<bool> IsServerAsync(Uri address, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        using var socket = new ClientWebSocket();
        if (address.IsLoopback) socket.Options.Proxy = null;
        try
        {
            await socket.ConnectAsync(new UriBuilder(new Uri(address, "api/websocket"))
                { Scheme = address.Scheme == "https" ? "wss" : "ws" }.Uri, deadline.Token);
            var buffer = new byte[1024];
            var count = 0;
            while (count < buffer.Length)
            {
                var part = await socket.ReceiveAsync(buffer.AsMemory(count), deadline.Token);
                if (part.MessageType != WebSocketMessageType.Text) return false;
                count += part.Count;
                if (!part.EndOfMessage) continue;
                using var hello = JsonDocument.Parse(buffer.AsMemory(0, count));
                var root = hello.RootElement;
                return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("type", out var type) &&
                    type.ValueKind == JsonValueKind.String && type.GetString() == "auth_required" &&
                    root.TryGetProperty("ha_version", out var version) && version.ValueKind == JsonValueKind.String;
            }
            return false;
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is (WebSocketException or OperationCanceledException or JsonException))
        {
            return false;
        }
    }

    internal static string? VirtualBoxExecutable()
    {
        var install = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Oracle\VirtualBox", "InstallDir", null) as string;
        var standard = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Oracle", "VirtualBox");
        return new[] { install, standard }.Where(path => Path.IsPathFullyQualified(path ?? ""))
            .Select(path => Path.Combine(path!, "VBoxManage.exe")).FirstOrDefault(File.Exists);
    }

    internal static async Task<(HomeAssistantVirtualMachine? Machine, bool Multiple)> FindVirtualMachineAsync(string executable, CancellationToken token)
    {
        var output = await RunAsync(executable, token, "list", "vms");
        var machines = output.Split('\n').Select(line => Regex.Match(line.Trim(), "^\"(?<name>.+)\" \\{(?<id>[0-9a-fA-F-]+)\\}$"))
            .Where(match => match.Success && Regex.Replace(match.Groups["name"].Value.ToLowerInvariant(), "[ _-]", "")
                is "homeassistant" or "dayboxhomeassistant" or "haos").ToArray();
        if (machines.Length > 1) return (null, true);
        if (machines.Length == 0 || !Guid.TryParse(machines[0].Groups["id"].Value, out var id)) return (null, false);
        return (new(executable, id, machines[0].Groups["name"].Value, await ReadStateAsync(executable, id, token)), false);
    }

    internal static async Task<string> ReadStateAsync(string executable, Guid id, CancellationToken token)
    {
        var details = await RunAsync(executable, token, "showvminfo", id.ToString(), "--machinereadable");
        return MachineField(details, "VMState");
    }

    internal static async Task<bool> StartAsync(HomeAssistantVirtualMachine machine, CancellationToken token)
    {
        await MachineStart.WaitAsync(token);
        try
        {
            var current = machine with { State = await ReadStateAsync(machine.Executable, machine.Id, token) };
            if (!current.CanStart) return false;
            if (current.State == "paused") await RunAsync(current.Executable, token, "controlvm", current.Id.ToString(), "resume");
            else
            {
                var requestedAt = DateTime.UtcNow;
                try { await RunAsync(current.Executable, token, "startvm", current.Id.ToString(), "--type", "headless"); }
                catch (IOException) when (current.HasSavedState && !token.IsCancellationRequested)
                {
                    var details = await RunAsync(current.Executable, token, "showvminfo", current.Id.ToString(), "--machinereadable");
                    var after = current with { State = MachineField(details, "VMState") };
                    var stateChangedAt = MachineField(details, "VMStateChangeTime");
                    if (after.HasSavedState && stateChangedAt.Length != 0 &&
                        HasNewCorruptStateLog(MachineField(details, "LogFldr"), requestedAt))
                        throw new HomeAssistantSavedStateException(after, stateChangedAt);
                    throw;
                }
            }
            return true;
        }
        finally { MachineStart.Release(); }
    }

    internal static async Task<bool> ColdBootAsync(HomeAssistantSavedStateException failedStart, CancellationToken token)
    {
        var vm = failedStart.Machine;
        await MachineStart.WaitAsync(token);
        try
        {
            var details = await RunAsync(vm.Executable, token, "showvminfo", vm.Id.ToString(), "--machinereadable");
            if (MachineField(details, "VMState") != vm.State ||
                MachineField(details, "VMStateChangeTime") != failedStart.StateChangedAt)
                return false;
            token.ThrowIfCancellationRequested();
            // 승인한 저장 상태를 해제한 뒤에는 탭을 바꿔도 시작까지 수행
            await RunAsync(vm.Executable, CancellationToken.None, "discardstate", vm.Id.ToString());
            await RunAsync(vm.Executable, CancellationToken.None, "startvm", vm.Id.ToString(), "--type", "headless");
            return true;
        }
        finally { MachineStart.Release(); }
    }

    internal static async Task<DateTimeOffset?> RunningSinceAsync(HomeAssistantVirtualMachine vm, CancellationToken token)
    {
        var details = await RunAsync(vm.Executable, token, "showvminfo", vm.Id.ToString(), "--machinereadable");
        return MachineField(details, "VMState") == "running" &&
            details.Contains("=\"daybox-web,tcp,127.0.0.1,8123,,80\"", StringComparison.Ordinal) &&
            DateTimeOffset.TryParse(MachineField(details, "VMStateChangeTime"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out var since) ? since : null;
    }

    internal static async Task<bool> RestartAsync(HomeAssistantVirtualMachine vm, DateTimeOffset since, CancellationToken token,
        Func<Uri, CancellationToken, Task<bool>> checkServer)
    {
        await MachineStart.WaitAsync(token);
        try
        {
            if (DateTimeOffset.UtcNow < since.AddMinutes(2) || await checkServer(LocalAddress, token) ||
                await RunningSinceAsync(vm, token) != since) return false;
            token.ThrowIfCancellationRequested();
            // 전원 종료 이후 위젯을 닫아도 다시 켜는 단계까지 진행
            await RunAsync(vm.Executable, CancellationToken.None, "controlvm", vm.Id.ToString(), "poweroff");
            await RunAsync(vm.Executable, CancellationToken.None, "startvm", vm.Id.ToString(), "--type", "headless");
            return true;
        }
        finally { MachineStart.Release(); }
    }

    private static string MachineField(string details, string name) =>
        Regex.Match(details, $"""(?m)^{name}="([^\r\n]*)"\r?$""").Groups[1].Value;

    private static bool HasNewCorruptStateLog(string directory, DateTime requestedAt)
    {
        // VBoxManage가 일반 시작 오류만 반환하는 경우 이번 시작에서 생성된 로그로 손상 여부 확인
        directory = directory.Replace(@"\\", @"\", StringComparison.Ordinal);
        if (!Path.IsPathFullyQualified(directory)) return false;
        var path = Path.Combine(directory, "VBox.log");
        try
        {
            if (File.GetLastWriteTimeUtc(path) < requestedAt) return false;
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            const int logTailLimit = 32 * 1024;
            file.Seek(Math.Max(0, file.Length - logTailLimit), SeekOrigin.Begin);
            using var reader = new StreamReader(file);
            var tail = new char[logTailLimit];
            var read = reader.ReadBlock(tail, 0, tail.Length);
            var log = tail.AsSpan(0, read);
            return log.Contains("The saved state file", StringComparison.Ordinal) &&
                log.Contains("VERR_SSM_INTEGRITY_FOOTER", StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static async Task<string> RunAsync(string executable, CancellationToken token, params string[] arguments)
    {
        token.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(arguments[0] is "startvm" or "controlvm" or "discardstate" ? 30 : 5));
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("VirtualBox를 실행할 수 없습니다.");
        string output;
        try
        {
            output = await process.StandardOutput.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            // VM은 VirtualBox가 관리하므로 이번에 실행한 명령 프로세스만 종료
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) when (process.HasExited) { }
            await process.WaitForExitAsync();
            throw;
        }
        if (process.ExitCode != 0) throw new IOException("VirtualBox가 요청을 완료하지 못했습니다.");
        return output;
    }

    internal static bool IsSetupError(Exception ex) => ex is IOException or Win32Exception or UnauthorizedAccessException or
        System.Security.SecurityException or OperationCanceledException;
}
