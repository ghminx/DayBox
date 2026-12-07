using System;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace DayBox;

internal sealed class PortableUpdateController(string database, bool isolated, Action restart) : IDisposable
{
    private readonly HttpClient client = PortableUpdateFeed.CreateClient();
    private readonly CancellationTokenSource lifetime = new();

    internal static string VersionText { get; } =
        typeof(PortableUpdateController).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(PortableUpdateController).Assembly.GetName().Version!.ToString(3);
    internal static Version CurrentVersion { get; } =
        Version.TryParse(VersionText, out var version) ? version :
            typeof(PortableUpdateController).Assembly.GetName().Version!;

    internal event Action? Changed;
    internal event Action<DayBoxRelease>? AutomaticOffer;
    internal DayBoxRelease? Release { get; private set; }
    internal string Status { get; private set; } = "";
    internal bool Busy { get; private set; }
    internal bool Installing { get; private set; }
    internal bool ManualRequired { get; private set; }

    internal void SetStartupMessage(string message) => Status = message;

    internal async Task CheckAsync(bool manual)
    {
        if (Busy) return;
        Busy = true;
        if (manual) Status = "업데이트를 확인하는 중…";
        Changed?.Invoke();
        try
        {
            Release = await new PortableUpdateFeed(client).CheckAsync(CurrentVersion, lifetime.Token);
            ManualRequired = Release is { Download: null };
            Status = Release switch
            {
                null => manual ? "최신 버전을 사용하고 있습니다." : Status,
                { } release => AvailableVersion(release) +
                    (ManualRequired ? "\n검증 가능한 ZIP을 찾지 못했습니다. 릴리스 페이지를 확인하세요." : "")
            };
            if (!manual && Release is { } available) AutomaticOffer?.Invoke(available);
        }
        catch (Exception ex) when (IsUpdateError(ex))
        {
            if (manual && !lifetime.IsCancellationRequested)
                Status = "GitHub에서 업데이트를 확인하지 못했습니다. 연결 상태를 확인하고 다시 시도해 주세요.";
        }
        finally
        {
            Busy = false;
            Changed?.Invoke();
        }
    }

    internal async Task InstallAsync()
    {
        if (Busy || ManualRequired || Release is not { } release) return;
        Busy = Installing = true;
        Status = AvailableVersion(release);
        Changed?.Invoke();
        try
        {
            await PortableUpdateWorker.ArmAsync(new PortableUpdateFeed(client), release, CurrentVersion, database, isolated, lifetime.Token);
            Status = "";
        }
        catch (ManualUpdateException ex)
        {
            ManualRequired = true;
            Status = $"{ex.Message}\n릴리스 페이지에서 ZIP을 받아 별도 DayBox 폴더에 풀어 주세요.";
            return;
        }
        catch (Exception ex) when (IsUpdateError(ex))
        {
            if (!lifetime.IsCancellationRequested)
                Status = $"업데이트 준비에 실패했습니다. 현재 버전을 계속 사용할 수 있습니다.\n{ex.Message}";
            return;
        }
        finally
        {
            Busy = Installing = false;
            Changed?.Invoke();
        }
        restart();
    }

    private static string AvailableVersion(DayBoxRelease release) => $"새 버전 {release.Version}{(release.Preview ? " · 프리뷰" : "")}";

    private static bool IsUpdateError(Exception error) =>
        PortableUpdateWorker.IsExpected(error) || error is HttpRequestException or OperationCanceledException;

    public void Dispose()
    {
        lifetime.Cancel();
        client.Dispose();
        lifetime.Dispose();
    }
}
