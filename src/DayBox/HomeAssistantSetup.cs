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
    internal bool CanStart => State is "poweroff" or "saved" or "aborted" or "paused";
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

    private static async Task<bool> IsServerAsync(Uri address, CancellationToken token)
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
        var state = Regex.Match(details, "(?m)^VMState=\"(?<state>[a-z]+)\"\\r?$");
        return state.Groups["state"].Value;
    }

    internal static async Task StartAsync(HomeAssistantVirtualMachine machine, CancellationToken token)
    {
        await MachineStart.WaitAsync(token);
        try
        {
            var current = machine with { State = await ReadStateAsync(machine.Executable, machine.Id, token) };
            if (!current.CanStart) return;
            if (current.State == "paused") await RunAsync(current.Executable, token, "controlvm", current.Id.ToString(), "resume");
            else await RunAsync(current.Executable, token, "startvm", current.Id.ToString(), "--type", "headless");
        }
        finally { MachineStart.Release(); }
    }

    private static async Task<string> RunAsync(string executable, CancellationToken token, params string[] arguments)
    {
        token.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(arguments[0] is "startvm" or "controlvm" ? 30 : 5));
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
