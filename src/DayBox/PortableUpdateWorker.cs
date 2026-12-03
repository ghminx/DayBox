using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace DayBox;

internal sealed record UpdatePlan(string Root, string Database, bool Isolated, string From, string To, int Parent);

internal sealed class PortableUpdateWorker
{
    private const string StagePrefix = ".daybox-update-";
    private static readonly string[] DatabaseSuffixes = ["", "-wal", "-shm", "-journal"];
    private readonly string stage;
    private readonly UpdatePlan plan;
    private string PathInStage(string name) => Path.Combine(stage, name);
    private string DatabaseSnapshot => Path.Combine(Path.GetDirectoryName(plan.Database)!, Path.GetFileName(stage));

    private PortableUpdateWorker(string stage, UpdatePlan plan)
    {
        this.stage = stage;
        this.plan = plan;
    }

    internal static string ExecutablePath => Environment.ProcessPath
        ?? throw new InvalidOperationException("DayBox 실행 경로를 확인할 수 없습니다.");
    internal static string InstallRoot => Path.GetDirectoryName(ExecutablePath)!;

    internal static async Task ArmAsync(PortableUpdateFeed feed, DayBoxRelease release, Version current, string database,
        bool isolated, CancellationToken cancellationToken)
    {
        var root = InstallRoot;
        var name = Path.GetFileName(root);
        if (!Path.GetFileName(ExecutablePath).Equals(PortableUpdatePackage.Executable, StringComparison.OrdinalIgnoreCase) ||
            !(name.Equals("DayBox", StringComparison.OrdinalIgnoreCase) ||
              (name.StartsWith("DayBox-", StringComparison.OrdinalIgnoreCase) && name.EndsWith("-win-x64", StringComparison.OrdinalIgnoreCase))) ||
            PortableUpdatePackage.IsInside(root, database) || new DriveInfo(Path.GetPathRoot(root)!).DriveType != DriveType.Fixed)
            throw new ManualUpdateException("전용 DayBox 폴더와 그 밖의 데이터 폴더가 필요합니다.");

        try { await Task.Run(() => PortableUpdatePackage.Validate(root, current), cancellationToken); }
        catch (UnauthorizedAccessException)
        { throw new ManualUpdateException("현재 DayBox 폴더를 충분히 읽거나 쓸 수 없습니다."); }
        var stage = Path.Combine(Path.GetDirectoryName(root)!, StagePrefix + Guid.NewGuid().ToString("N"));
        try { Directory.CreateDirectory(stage); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        { throw new ManualUpdateException("DayBox 폴더를 교체할 쓰기 권한이나 공간이 없습니다."); }

        var worker = new PortableUpdateWorker(stage, new(root, database, isolated, current.ToString(), release.Version.ToString(), Environment.ProcessId));
        var armed = false;
        try
        {
            var probe = Path.Combine(root, StagePrefix + Guid.NewGuid().ToString("N"));
            try { using var file = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            { throw new ManualUpdateException("현재 DayBox 폴더에 쓸 수 없습니다."); }

            var archive = worker.PathInStage("update.zip");
            await feed.DownloadAsync(release, archive, cancellationToken);
            await Task.Run(() =>
            {
                var candidate = worker.PathInStage("next");
                PortableUpdatePackage.Extract(archive, candidate);
                try { PortableUpdatePackage.Validate(candidate, release.Version); }
                catch (ManualUpdateException ex) { throw new InvalidDataException("새 배포 ZIP의 구성을 확인하지 못했습니다.", ex); }
                PortableUpdatePackage.CopyPackage(root, worker.PathInStage("helper"));
                File.WriteAllText(worker.PathInStage("plan.json"), JsonSerializer.Serialize(worker.plan));
            }, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            using var signal = new EventWaitHandle(false, EventResetMode.ManualReset, worker.EventName("armed"));
            using var helper = Start(Path.Combine(worker.PathInStage("helper"), PortableUpdatePackage.Executable),
                "--apply-update", stage);
            armed = await Task.Run(() => signal.WaitOne(TimeSpan.FromSeconds(8)));
            if (!armed)
            {
                StopChild(helper);
                throw new ManualUpdateException("교체 준비를 완료하지 못했습니다. 다른 DayBox 프로세스나 폴더 권한을 확인하세요.");
            }
        }
        finally { if (!armed) TryRemoveStage(stage); }
    }

    internal static int Apply(string stage)
    {
        var worker = Read(stage);
        if (!SamePath(ExecutablePath, Path.Combine(worker.PathInStage("helper"), PortableUpdatePackage.Executable)))
            throw new InvalidDataException("업데이트 보조 프로세스 경로가 올바르지 않습니다.");
        using var gate = TryEnterStartup(worker.plan.Root, worker.plan.Database)
            ?? throw new ManualUpdateException("다른 DayBox가 업데이트 중입니다.");
        using var parent = Process.GetProcessById(worker.plan.Parent);
        var appPath = Path.Combine(worker.plan.Root, PortableUpdatePackage.Executable);
        if (!SamePath(parent.MainModule?.FileName, appPath))
            throw new InvalidDataException("업데이트 요청 프로세스가 DayBox와 일치하지 않습니다.");
        // 종료 신호를 보내기 전에 부모 핸들을 잡아 PID 재사용과 종료 코드 조회 경쟁 방지
        _ = parent.SafeHandle;
        using var armed = EventWaitHandle.OpenExisting(worker.EventName("armed"));
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, worker.EventName("ready"));
        armed.Set();
        if (!parent.WaitForExit(45_000) || parent.ExitCode != 0) return 1;
        return worker.ReplaceAndStart(appPath, ready);
    }

    private int ReplaceAndStart(string appPath, EventWaitHandle ready)
    {
        var previous = PathInStage("previous");
        var next = PathInStage("next");
        var oldMoved = false;
        var newMoved = false;
        Process? child = null;
        try
        {
            PortableUpdatePackage.Validate(plan.Root, Version.Parse(plan.From));
            PortableUpdatePackage.Validate(next, Version.Parse(plan.To));
            SnapshotDatabase();
            Directory.Move(plan.Root, previous);
            oldMoved = true;
            Directory.Move(next, plan.Root);
            newMoved = true;
            child = Start(appPath, "--update-start", stage);
            if (!WaitForStartup(child, ready)) throw new IOException("새 DayBox가 시작을 완료하지 못했습니다.");
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            try
            {
                if (child is not null)
                {
                    StopChild(child);
                    RestoreDatabase();
                }
                if (newMoved) Directory.Move(plan.Root, PathInStage("failed"));
                if (oldMoved) Directory.Move(previous, plan.Root);
                ready.Reset();
                File.WriteAllText(PathInStage("result.txt"), oldMoved
                    ? "새 버전을 시작하지 못해 이전 버전을 복구했습니다."
                    : "배포 폴더를 교체하지 못했습니다. ZIP을 별도 DayBox 폴더에 풀어 수동으로 업데이트하세요.");
                using var recovered = Start(appPath, "--update-start", stage);
                if (!WaitForStartup(recovered, ready)) return 1;
            }
            catch (Exception rollback) when (IsExpected(rollback))
            {
                throw new IOException($"이전 상태를 복구하지 못했습니다. 배포본: {stage}\n일정 DB 사본: {DatabaseSnapshot}", rollback);
            }
        }
        finally { child?.Dispose(); }

        // 새 프로세스의 시작 확인 뒤에만 이전 배포본과 DB 사본 정리 허용
        File.WriteAllText(PathInStage("finished"), "");
        return 0;
    }

    private static bool WaitForStartup(Process child, EventWaitHandle ready)
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(40))
        {
            if (child.HasExited) return false;
            if (ready.WaitOne(200)) return !child.HasExited;
        }
        return false;
    }

    private void SnapshotDatabase()
    {
        PortableUpdatePackage.EnsurePlainDirectory(Path.GetDirectoryName(plan.Database)!);
        var snapshot = DatabaseSnapshot;
        Directory.CreateDirectory(snapshot);
        foreach (var suffix in DatabaseSuffixes)
            if (File.Exists(plan.Database + suffix))
            {
                if ((File.GetAttributes(plan.Database + suffix) & FileAttributes.ReparsePoint) != 0)
                    throw new ManualUpdateException("일정 데이터가 링크된 파일에 있습니다.");
                File.Copy(plan.Database + suffix, Path.Combine(snapshot, "daybox.db" + suffix));
            }
    }

    private void RestoreDatabase()
    {
        foreach (var suffix in DatabaseSuffixes)
        {
            var original = plan.Database + suffix;
            var snapshot = Path.Combine(DatabaseSnapshot, "daybox.db" + suffix);
            if (File.Exists(snapshot))
            {
                var restore = original + ".daybox-restore-" + Guid.NewGuid().ToString("N");
                File.Copy(snapshot, restore);
                File.Move(restore, original, overwrite: true);
            }
            else File.Delete(original);
        }
    }

    internal static PortableUpdateWorker ReadStartup(string stage)
    {
        var worker = Read(stage);
        if (!SamePath(InstallRoot, worker.plan.Root) || !EventWaitHandle.TryOpenExisting(worker.EventName("ready"), out var eventHandle))
            throw new InvalidDataException("업데이트 재시작 요청을 확인할 수 없습니다.");
        eventHandle.Dispose();
        return worker;
    }

    internal string Database => plan.Database;
    internal bool Isolated => plan.Isolated;
    internal string StartupMessage => File.Exists(PathInStage("result.txt"))
        ? File.ReadAllText(PathInStage("result.txt"))
        : $"DayBox {plan.To} 업데이트를 완료했습니다.";

    internal void AcknowledgeStartup()
    {
        using var ready = EventWaitHandle.OpenExisting(EventName("ready"));
        ready.Set();
        _ = Task.Run(async () =>
        {
            var finished = false;
            for (var attempt = 0; attempt < 40; attempt++)
            {
                await Task.Delay(500);
                if (!finished)
                {
                    if (!File.Exists(PathInStage("finished"))) continue;
                    finished = true;
                    if (!plan.Isolated && !File.Exists(PathInStage("result.txt"))) UpdateRegisteredVersion();
                }
                if (Directory.Exists(DatabaseSnapshot) && !TryRemoveStage(DatabaseSnapshot)) continue;
                if (TryRemoveStage(stage)) return;
            }
        });
    }

    private void UpdateRegisteredVersion()
    {
        try
        {
            using var registration = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DayBox", writable: true);
            if (registration is not null) WriteRegisteredVersion(registration, plan.Root, Version.Parse(plan.To));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Trace.TraceWarning("DayBox 설치 버전 정보 갱신 실패: {0}", ex.Message);
        }
    }

    internal static void WriteRegisteredVersion(RegistryKey registration, string appPath, Version version)
    {
        if (registration.GetValue("InstallLocation") is string folder && SamePath(Path.Combine(folder, "DayBox"), appPath))
            registration.SetValue("DisplayVersion", version.ToString(), RegistryValueKind.String);
    }

    private static PortableUpdateWorker Read(string stage)
    {
        stage = Path.GetFullPath(stage);
        var name = Path.GetFileName(stage);
        PortableUpdatePackage.EnsurePlainDirectory(stage);
        if (!name.StartsWith(StagePrefix, StringComparison.Ordinal) || !Guid.TryParseExact(name[StagePrefix.Length..], "N", out _))
            throw new InvalidDataException("업데이트 작업 폴더 이름이 올바르지 않습니다.");
        var planPath = Path.Combine(stage, "plan.json");
        if (new FileInfo(planPath).Length > 16 * 1024) throw new InvalidDataException("업데이트 작업 정보가 너무 큽니다.");
        var plan = JsonSerializer.Deserialize<UpdatePlan>(File.ReadAllText(planPath));
        if (plan is null || plan.Root != Path.GetFullPath(plan.Root) || plan.Database != Path.GetFullPath(plan.Database) ||
            !SamePath(Path.GetDirectoryName(stage), Path.GetDirectoryName(plan.Root)) ||
            SamePath(stage, plan.Root) || PortableUpdatePackage.IsInside(plan.Root, plan.Database) ||
            PortableUpdatePackage.IsInside(stage, plan.Database) || Path.GetFileName(plan.Database) != "daybox.db" ||
            !Version.TryParse(plan.From, out var from) || !Version.TryParse(plan.To, out var to) || to <= from)
            throw new InvalidDataException("업데이트 작업 정보가 올바르지 않습니다.");
        return new(stage, plan);
    }

    private string EventName(string purpose) => $@"Local\DayBox.Update.{Path.GetFileName(stage)}.{purpose}";

    internal static IDisposable? TryEnterStartup(string root, string database)
    {
        var install = Gate.TryEnter(root);
        if (install is null) return null;
        var profile = Gate.TryEnter(database);
        if (profile is not null) return new Gates(install, profile);
        install.Dispose();
        return null;
    }

    private sealed class Gates(Gate install, Gate profile) : IDisposable
    {
        public void Dispose() { profile.Dispose(); install.Dispose(); }
    }

    private sealed class Gate(Mutex mutex) : IDisposable
    {
        internal static Gate? TryEnter(string path)
        {
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(path.ToUpperInvariant())));
            var handle = new Mutex(false, $@"Local\DayBox.UpdateGate.{key}");
            try { if (handle.WaitOne(0)) return new(handle); }
            catch (AbandonedMutexException) { return new(handle); }
            handle.Dispose();
            return null;
        }

        public void Dispose() { mutex.ReleaseMutex(); mutex.Dispose(); }
    }

    private static bool TryRemoveStage(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static Process Start(string executable, params string[] arguments)
    {
        var info = new ProcessStartInfo(executable) { WorkingDirectory = Path.GetDirectoryName(executable)!, UseShellExecute = false };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        return Process.Start(info) ?? throw new IOException("DayBox 프로세스를 시작하지 못했습니다.");
    }

    private static void StopChild(Process process)
    {
        if (process.HasExited) return;
        process.Kill();
        if (!process.WaitForExit(10_000)) throw new IOException("시험 실행한 DayBox가 종료되지 않았습니다.");
    }

    internal static bool IsExpected(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or
            ArgumentException or JsonException or BadImageFormatException;

    private static bool SamePath(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
