using System;

namespace DayBox;

internal readonly record struct MediaTimeline(double Start, double End, double MinSeek, double MaxSeek,
    double Position, DateTimeOffset Stamp);

internal sealed class MediaProgress
{
    private MediaTimeline? observed;
    private DateTimeOffset anchorTime;
    private double anchorPosition, speed;
    private bool playing, canSeek;

    internal double Duration => observed is { Start: >= 0 } timeline ? Math.Max(0, timeline.End - timeline.Start) : 0;
    internal bool CanSeek => canSeek && Duration > 0 && observed is { } timeline &&
        Math.Min(timeline.End, timeline.MaxSeek) > Math.Max(timeline.Start, timeline.MinSeek);

    internal void Update(MediaTimeline timeline, bool isPlaying, double rate, bool positionEnabled, DateTimeOffset now)
    {
        var positionChanged = observed is not { } last || last.Start != timeline.Start ||
            last.Position != timeline.Position || last.Stamp != timeline.Stamp;
        if (positionChanged)
        {
            anchorPosition = timeline.Position - timeline.Start;
            anchorTime = isPlaying && timeline.Stamp > DateTimeOffset.UnixEpoch && timeline.Stamp <= now ? timeline.Stamp : now;
        }
        else if (isPlaying != playing || rate != speed)
        {
            anchorPosition = Current(now);
            anchorTime = now;
        }
        observed = timeline;
        playing = isPlaying;
        speed = rate;
        canSeek = positionEnabled;
    }

    internal double Current(DateTimeOffset now) =>
        Math.Clamp(anchorPosition + (playing ? Math.Max(0, (now - anchorTime).TotalSeconds) * speed : 0), 0, Duration);

    internal TimeSpan? SeekTarget(double relative) => CanSeek && observed is { } timeline
        ? TimeSpan.FromSeconds(Math.Clamp(timeline.Start + relative, Math.Max(timeline.Start, timeline.MinSeek),
            Math.Min(timeline.End, timeline.MaxSeek))) : null;

    internal void AcceptSeek(TimeSpan absolute, DateTimeOffset now)
    {
        if (observed is not { } timeline) return;
        anchorPosition = absolute.TotalSeconds - timeline.Start;
        anchorTime = now;
    }
}
