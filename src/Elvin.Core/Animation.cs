namespace Elvin.Core;

public enum AnimationId
{
    Trot, Blink, Rest, Breathe, Alert, ReclineBlink, SitAlert, ReclineToSit, SitToRecline, ReclineToSleep, SleepToRecline,
    PerchRest, PerchBlink, PerchTail, PerchSleep, PerchBreathing, PerchWake, PerchFallAsleep
}

public enum AnimationFamily { Standard, WindowPerch }
public readonly record struct Clip(AnimationId Id, TimeSpan Duration, bool Loop = true, IReadOnlyList<int>? FrameMilliseconds = null);
public readonly record struct AnimationFrame(Clip Clip, double Progress, Facing Facing);

public interface IAnimationPlayback
{
    void Stop();
    AnimationFrame? Update(BehaviorEngine behavior, Facing facing, TimeSpan elapsed, Placement? placement = null);
}

public sealed class AnimationPlayer(IReadOnlyDictionary<AnimationId, Clip>? clips = null) : IAnimationPlayback
{
    private Clip? current;
    private TimeSpan previousAge;

    public event Action<AnimationId>? Completed;
    public event Action<AnimationId?, AnimationId?>? Transitioned;

    public void Stop()
    {
        if (current is not { } old)
            return;
        current = null;
        previousAge = TimeSpan.Zero;
        Transitioned?.Invoke(old.Id, null);
    }

    public AnimationFrame? Update(BehaviorEngine behavior, Facing facing, TimeSpan elapsed, Placement? placement = null)
    {
        if (behavior.State == BehaviorState.Paused)
        {
            Stop();
            return null;
        }

        AnimationId id = behavior.State switch
        {
            BehaviorState.Following => AnimationId.Trot,
            BehaviorState.Idle => AnimationId.Blink,
            BehaviorState.Sitting => AnimationId.Rest,
            BehaviorState.Sleeping => AnimationId.Breathe,
            BehaviorState.Curious => AnimationId.Alert,
            _ => throw new ArgumentOutOfRangeException(nameof(behavior))
        };
        Clip next = clips?[id] ?? new Clip(id, TimeSpan.FromMilliseconds(id switch
        {
            AnimationId.Trot => 600,
            AnimationId.Blink => 3000,
            _ => 4000
        }), id != AnimationId.Alert);
        if (id == AnimationId.Alert)
            next = next with { Duration = behavior.CuriousDuration };

        bool finished = current is { Loop: false } old && previousAge < old.Duration &&
            previousAge + elapsed >= old.Duration;
        if (finished)
            Completed?.Invoke(current!.Value.Id);
        if (current != next || finished)
            Transitioned?.Invoke(current?.Id, next.Id);
        current = next;
        previousAge = behavior.Age;
        double progress = next.Loop
            ? behavior.Age.Ticks % next.Duration.Ticks / (double)next.Duration.Ticks
            : Math.Min(1, behavior.Age / next.Duration);
        return new(next, progress, facing);
    }
}
