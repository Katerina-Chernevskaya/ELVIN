namespace Elvin.Core;

public static class DesktopRuntime
{
    public static TimeSpan Interval(bool hidden, bool moving, BehaviorState state) =>
        state == BehaviorState.Paused ? TimeSpan.Zero : hidden ? WindowAwareness.Interval :
        TimeSpan.FromMilliseconds(moving ? 16 : state is BehaviorState.Sitting or BehaviorState.Sleeping ? 100 : 50);

    public static TimeSpan Elapsed(TimeSpan gap) => gap < TimeSpan.Zero || gap > TimeSpan.FromSeconds(5) ? TimeSpan.Zero : gap;
}

public sealed class ErrorHistory
{
    private readonly Dictionary<string, TimeSpan> reported = new();
    public string? Latest { get; private set; }

    public bool Report(string category, TimeSpan now)
    {
        Latest = category;
        if (reported.TryGetValue(category, out var last) && now - last < TimeSpan.FromMinutes(5))
            return false;
        if (reported.Count >= 16) reported.Clear();
        reported[category] = now;
        return true;
    }
}

public sealed class SampleGate(TimeSpan period)
{
    private TimeSpan? last;
    public bool Due(TimeSpan now)
    {
        if (last is { } previous && now >= previous && now - previous < period)
            return false;
        last = now;
        return true;
    }
}
