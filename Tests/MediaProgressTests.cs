using DayBox;

internal static class MediaProgressTests
{
    internal static void Verify()
    {
        var now = DateTimeOffset.UnixEpoch.AddHours(10);
        var clock = new MediaProgress();
        var timeline = new MediaTimeline(10, 210, 13, 210, 30, now.AddSeconds(-2));
        clock.Update(timeline, true, 1, true, now);
        Check(clock.Current(now) == 22 && clock.Current(now.AddSeconds(3)) == 25);
        clock.Update(timeline, false, 1, true, now.AddSeconds(3));
        Check(clock.Current(now.AddSeconds(20)) == 25);
        clock.Update(timeline, true, 2, true, now.AddSeconds(20));
        Check(clock.Current(now.AddSeconds(22)) == 29);
        clock.Update(timeline with { Position = 110, Stamp = now.AddSeconds(25) }, false, 1, true, now.AddSeconds(25));
        Check(clock.Current(now.AddSeconds(26)) == 100);
        Check(clock.SeekTarget(0) == TimeSpan.FromSeconds(13));
        Check(clock.SeekTarget(500) == TimeSpan.FromSeconds(210));
        clock.AcceptSeek(TimeSpan.FromSeconds(90), now.AddSeconds(26));
        Check(clock.Current(now.AddSeconds(30)) == 80);
        clock.Update(timeline, true, 1, false, now);
        Check(clock.Duration == 200 && clock.SeekTarget(10) is null);
        clock.Update(timeline with { End = 10, MinSeek = 10, MaxSeek = 10 }, true, 1, true, now);
        Check(clock.Duration == 0 && clock.SeekTarget(10) is null);
        Console.WriteLine("PASS 미디어 진행 시간, 일시정지, 탐색 허용 범위와 길이 없는 세션");
    }

    private static void Check(bool success)
    {
        if (!success) throw new InvalidOperationException("미디어 진행 시간 검증 실패");
    }
}
