using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace DayBox;

internal static class WindowsBluetoothBridge
{
    private const string Version = "v0.9.2";
    private const string PackageUrl = "https://github.com/yuzi-co/btproxy/releases/download/v0.9.2/btproxy-windows-amd64.zip";
    private const string PackageHash = "AF8A2AB4A4E867D0206A34E757F74BC0E7282B8501E7C964CC7AA03AED8EE142";
    private const string ExecutableHash = "67D82BA3B9337BB14C5910D1E050EE4F9F37018054F8F8B925ACADFE40A5FA62";
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static readonly object StartLock = new();
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(40), MaxResponseContentBufferSize = 5 * 1024 * 1024 };
    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static string ProgramFolder => Path.Combine(RegisteredInstallRoot() ?? Path.Combine(LocalAppData, "Programs", "DayBox Bluetooth Bridge"), "BluetoothBridge");
    private static string ProgramVersion => Path.Combine(ProgramFolder, Version);
    private static string Executable => Path.Combine(ProgramVersion, "btproxy.exe");
    private static string DataFolder => Path.Combine(LocalAppData, "DayBox", "BluetoothBridge");
    private static string KeyFile => Path.Combine(DataFolder, "esphome.key");
    private static string StatusFile => Path.Combine(DataFolder, "status.json");
    private static string ConfigFile => Path.Combine(DataFolder, "daybox-btproxy.json");
    private static string FirewallFile => Path.Combine(DataFolder, "firewall-approved.txt");
    private static string MigratedShortcut => Path.Combine(ProgramFolder, "Start Bluetooth Bridge.lnk");

    internal static string HostName => $"daybox-bt-{Environment.MachineName.ToLowerInvariant()}.local";
    internal static string LocalAddresses()
    {
        try
        {
            return string.Join(", ", NetworkInterface.GetAllNetworkInterfaces()
                .Where(nic => nic.OperationalStatus == OperationalStatus.Up && nic.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
                .Select(nic => nic.GetIPProperties()).Where(properties => properties.GatewayAddresses.Count > 0)
                .SelectMany(properties => properties.UnicastAddresses).Select(address => address.Address)
                .Where(address => address.AddressFamily == AddressFamily.InterNetwork && !address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                .Select(address => address.ToString()).Distinct().Take(3));
        }
        catch (NetworkInformationException) { return ""; }
    }
    internal static bool IsInstalled => File.Exists(Executable);
    internal static bool UsesExistingConfiguration => File.Exists(MigratedShortcut);
    internal static bool StartsAtLogin => string.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\" + StartupKey, "DayBoxBluetoothBridge", null) as string,
        StartupCommand, StringComparison.OrdinalIgnoreCase);
    // btproxy의 암호화 키 파일과 상태 파일은 명령행 옵션으로만 지원
    private static string LaunchArguments => $"-config \"{ConfigFile}\" -backend winrt -tray=true -ui= " +
        $"-encryption-key-file \"{KeyFile}\" -status-file \"{StatusFile}\" -log-file \"{Path.Combine(DataFolder, "btproxy.log")}\"";
    private static string StartupCommand => $"\"{Executable}\" {LaunchArguments}";

    internal static string ReadKey() => File.ReadAllText(KeyFile).Trim();

    internal static (bool Running, bool Connected, bool ProcessRunning) ReadStatus()
    {
        if (!ReadProcesses().Managed) return (false, false, false);
        if (!File.Exists(StatusFile)) return (false, false, true);
        try
        {
            using var file = File.Open(StatusFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = JsonDocument.Parse(file);
            var running = false;
            var connected = false;
            foreach (var row in document.RootElement.GetProperty("status").EnumerateArray())
            {
                var key = row.GetProperty("key").GetString();
                var value = row.GetProperty("value").GetString();
                // API가 열리면 상태 파일 생성, Bluetooth 검색은 Home Assistant 구독 이후 시작 가능
                if (key == "Version") running = value == Version[1..];
                if (key == "Home Assistant" && value is { Length: > 0 }) connected = value[0] is >= '1' and <= '9';
            }
            return (running, connected, true);
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return (false, false, true);
        }
    }

    internal static async Task InstallAndStartAsync(bool startAtLogin, CancellationToken token)
    {
        var processes = ReadProcesses();
        if (processes.Other && !processes.Managed)
            throw new IOException("다른 경로에서 Bluetooth 브리지가 실행 중입니다. 기존 연결을 사용하거나 그 브리지를 종료하세요.");

        if (!IsInstalled)
        {
            var bytes = await Http.GetByteArrayAsync(PackageUrl, token);
            InstallArchive(bytes, ProgramVersion);
        }
        VerifyExecutable();

        if (!UsesExistingConfiguration)
        {
            PrepareConfiguration();
            if (!HasFirewallApproval())
            {
                token.ThrowIfCancellationRequested();
                await ConfigureFirewallAsync();
                File.WriteAllText(FirewallFile, Executable);
            }
        }
        StartExisting(token);

        for (var attempt = 0; attempt < 28; attempt++)
        {
            if (ReadStatus().Running)
            {
                if (!UsesExistingConfiguration) SaveStartup(startAtLogin);
                return;
            }
            await Task.Delay(500, token);
        }
        throw new IOException("Bluetooth 브리지가 준비되지 않았습니다. Windows Bluetooth를 켜고 다시 시도하세요.");
    }

    internal static void StartExisting(CancellationToken token)
    {
        lock (StartLock)
        {
            token.ThrowIfCancellationRequested();
            if (!IsInstalled) return;
            var migrated = UsesExistingConfiguration;
            if (!migrated && (!File.Exists(KeyFile) || !File.Exists(ConfigFile) || !HasFirewallApproval())) return;
            var (managed, other) = ReadProcesses();
            if (managed) return;
            if (other)
                throw new IOException("다른 경로에서 Bluetooth 브리지가 실행 중입니다. 기존 연결을 사용하거나 그 브리지를 종료하세요.");

            VerifyExecutable();
            var arguments = LaunchArguments;
            if (migrated)
            {
                if (WindowsShortcut.Read(MigratedShortcut) is not { } shortcut ||
                    !string.Equals(shortcut.Executable, Executable, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("기존 Bluetooth 브리지 바로가기의 설치 경로를 확인할 수 없습니다.");
                arguments = shortcut.Arguments;
            }
            token.ThrowIfCancellationRequested();
            if (!migrated) File.Delete(StatusFile);
            var start = new ProcessStartInfo(Executable, arguments)
            {
                WorkingDirectory = ProgramVersion, UseShellExecute = false, CreateNoWindow = true
            };
            using var launched = Process.Start(start) ?? throw new IOException("Bluetooth 브리지를 실행할 수 없습니다.");
        }
    }

    private static bool HasFirewallApproval() => File.Exists(FirewallFile) && File.ReadAllText(FirewallFile) == Executable;

    private static void VerifyExecutable()
    {
        using var executable = File.OpenRead(Executable);
        if (Convert.ToHexString(SHA256.HashData(executable)) != ExecutableHash)
            throw new InvalidDataException("설치된 Bluetooth 브리지 파일을 확인할 수 없습니다.");
    }

    private static void InstallArchive(byte[] bytes, string destination)
    {
        if (Convert.ToHexString(SHA256.HashData(bytes)) != PackageHash)
            throw new InvalidDataException("Bluetooth 브리지 다운로드 파일이 공식 배포본과 일치하지 않습니다.");

        using var bytesStream = new MemoryStream(bytes);
        using var archive = new ZipArchive(bytesStream, ZipArchiveMode.Read);
        var stage = destination + "-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(stage);
        try
        {
            foreach (var name in new[] { "btproxy.exe", "LICENSE", "README.md" })
            {
                var file = archive.GetEntry(name) ?? throw new InvalidDataException("Bluetooth 브리지 배포 파일이 누락됐습니다.");
                file.ExtractToFile(Path.Combine(stage, name));
            }
            Directory.Move(stage, destination);
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    private static void PrepareConfiguration()
    {
        Directory.CreateDirectory(DataFolder);
        if (!File.Exists(KeyFile)) File.WriteAllText(KeyFile, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        if (File.Exists(ConfigFile)) return;
        File.WriteAllText(ConfigFile, JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["name"] = HostName[..^6], ["friendly-name"] = "DayBox Windows Bluetooth", ["listen"] = ":6053", ["mdns"] = true
        }));
    }

    internal static async Task RemoveInstalledAsync()
    {
        var root = RegisteredInstallRoot() ?? throw new InvalidOperationException("등록된 DayBox 설치 위치를 찾을 수 없습니다.");
        if (!string.Equals(PortableUpdateWorker.InstallRoot, Path.Combine(root, "DayBox"), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("등록된 DayBox 설치본에서만 Bluetooth 브리지를 제거할 수 있습니다.");
        if (!IsInstalled || UsesExistingConfiguration) return;
        PortableUpdatePackage.EnsurePlainDirectory(ProgramVersion);
        if ((File.GetAttributes(Executable) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("Bluetooth 브리지의 설치 경로를 확인할 수 없습니다.");
        using (var executable = File.OpenRead(Executable))
            if (Convert.ToHexString(SHA256.HashData(executable)) != ExecutableHash)
                throw new InvalidDataException("DayBox가 설치한 Bluetooth 브리지 파일을 확인할 수 없습니다.");

        await ConfigureFirewallAsync(remove: true);
        SaveStartup(start: false);
        foreach (var process in Process.GetProcessesByName("btproxy"))
        {
            using (process)
            {
                string? image;
                try { image = process.MainModule?.FileName; }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { continue; }
                if (!string.Equals(image, Executable, StringComparison.OrdinalIgnoreCase)) continue;
                try { process.Kill(); }
                catch (InvalidOperationException) when (process.HasExited) { continue; }
                if (!process.WaitForExit(5000)) throw new IOException("DayBox Bluetooth 브리지가 아직 실행 중입니다.");
            }
        }
        foreach (var name in new[] { "btproxy.exe", "LICENSE", "README.md" })
            File.Delete(Path.Combine(ProgramVersion, name));
        if (!Directory.EnumerateFileSystemEntries(ProgramVersion).Any()) Directory.Delete(ProgramVersion);
        if (!Directory.EnumerateFileSystemEntries(ProgramFolder).Any()) Directory.Delete(ProgramFolder);
        File.Delete(FirewallFile);
    }

    private static async Task ConfigureFirewallAsync(bool remove = false)
    {
        var path = Executable.Replace("'", "''", StringComparison.Ordinal);
        var removing = remove ? "$true" : "$false";
        // 실행은 일반 사용자 권한으로 유지하고 방화벽 변경만 관리자에게 요청
        var command = $$"""
            $ErrorActionPreference='Stop'
            $program='{{path}}'
            $removing={{removing}}
            $created=@()
            try {
              foreach($rule in @(@{Name='DayBoxBluetoothBridge.Api'; Protocol='TCP'; Port=6053}, @{Name='DayBoxBluetoothBridge.Discovery'; Protocol='UDP'; Port=5353})) {
                $existing=Get-NetFirewallRule -PolicyStore PersistentStore -Name $rule.Name -ErrorAction SilentlyContinue
                if($removing){
                  $existing | Where-Object { ($_ | Get-NetFirewallApplicationFilter).Program -eq $program } | Remove-NetFirewallRule
                  continue
                }
                if($existing){ $existing | Remove-NetFirewallRule }
                New-NetFirewallRule -PolicyStore PersistentStore -Name $rule.Name -DisplayName $rule.Name -Program $program -Direction Inbound -Action Allow -Profile Private,Domain -RemoteAddress LocalSubnet -Protocol $rule.Protocol -LocalPort $rule.Port | Out-Null
                $created+=$rule.Name
              }
            } catch {
              foreach($name in $created){ Remove-NetFirewallRule -PolicyStore PersistentStore -Name $name -ErrorAction SilentlyContinue }
              exit 1
            }
            """;
        var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var arguments = "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(command));
        using var process = Process.Start(new ProcessStartInfo(powershell, arguments)
        {
            UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden
        }) ?? throw new IOException("Windows 방화벽 설정을 열 수 없습니다.");
        await process.WaitForExitAsync();
        if (process.ExitCode != 0) throw new IOException("Bluetooth 브리지 방화벽 규칙을 설정할 수 없습니다.");
    }

    internal static void SaveStartup(bool start)
    {
        using var key = Registry.CurrentUser.CreateSubKey(StartupKey);
        if (start) key.SetValue("DayBoxBluetoothBridge", StartupCommand);
        else if (string.Equals(key.GetValue("DayBoxBluetoothBridge") as string, StartupCommand, StringComparison.OrdinalIgnoreCase))
            key.DeleteValue("DayBoxBluetoothBridge", throwOnMissingValue: false);
    }

    private static string? RegisteredInstallRoot()
    {
        var root = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\DayBox", "InstallLocation", null) as string;
        return root is not null && File.Exists(Path.Combine(root, "DayBox", "DayBox.exe")) ? root : null;
    }

    private static (bool Managed, bool Other) ReadProcesses()
    {
        var managed = false;
        var other = false;
        foreach (var process in Process.GetProcessesByName("btproxy"))
        {
            using (process)
            {
                try
                {
                    if (string.Equals(process.MainModule?.FileName, Executable, StringComparison.OrdinalIgnoreCase)) managed = true;
                    else if (!process.HasExited) other = true;
                }
                catch (Win32Exception) { other = true; }
                catch (InvalidOperationException) { }
            }
        }
        return (managed, other);
    }
}
