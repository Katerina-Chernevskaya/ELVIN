using static Elvin.Core.AnimationId;
using static Elvin.Core.VisualPose;

namespace Elvin.Core;

public enum VisualPose { Recline, Sit, Sleep }

public sealed class VisualCoordinator(IReadOnlyDictionary<AnimationId, Clip> clips, Random random) : IAnimationPlayback
{
    private Clip? active;
    private Clip? displayed;
    private BehaviorState? previous;
    private TimeSpan age;
    private TimeSpan? delay;
    private bool tailNext;
    public AnimationFamily Family { get; private set; }
    private bool Perching => Family == AnimationFamily.WindowPerch;

    public VisualPose Pose { get; private set; }
    public VisualPose Target { get; private set; }
    public AnimationId? Active => active?.Id;
    public event Action<AnimationId>? Completed;
    public event Action<AnimationId?, AnimationId?>? Transitioned;

    public void Stop()
    {
        if (displayed is { } old)
            Transitioned?.Invoke(old.Id, null);
        displayed = active = null;
        previous = null;
        age = TimeSpan.Zero;
        delay = null;
        Pose = Target = Recline;
        Family = AnimationFamily.Standard;
    }

    public AnimationFrame? Update(BehaviorEngine behavior, Facing facing, TimeSpan elapsed, Placement? placement = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        var state = behavior.State;
        if (state == BehaviorState.Paused)
        {
            Stop();
            return null;
        }

        var family = placement is { Source: PlacementSource.WindowAnchor, Family: AnimationFamily.WindowPerch }
            ? AnimationFamily.WindowPerch : AnimationFamily.Standard;
        var nextTarget = state switch
        {
            BehaviorState.Sitting when family == AnimationFamily.Standard => Sit,
            BehaviorState.Sleeping => Sleep,
            _ => Recline
        };
        if (family != Family)
        {
            Family = family;
            active = null;
            previous = null;
            delay = null;
            tailNext = false;
            age = elapsed = TimeSpan.Zero;
            Pose = nextTarget;
        }
        if (Perching)
            facing = Facing.Right;
        bool changed = previous == null || (Perching ? nextTarget != Target : previous != state);
        Target = nextTarget;
        previous = state;
        if (changed)
            delay = null;

        if (Active is ReclineBlink or Rest or PerchBlink or PerchTail or PerchBreathing && changed)
            active = null;
        if (active is { } moving && IsTravel(moving.Id) && Next(Pose, Target) != Destination(moving.Id))
        {
            var destination = Destination(moving.Id);
            var reverse = clips[Route(destination, Pose)];
            age = ReverseAge(moving, reverse, age);
            active = reverse;
            Pose = destination;
            elapsed = TimeSpan.Zero;
        }
        else if (changed && state == BehaviorState.Curious && Pose == Sit && active == null)
        {
            active = clips[SitAlert] with { Duration = behavior.CuriousDuration };
            age = elapsed = TimeSpan.Zero;
        }
        else if (active == null && changed)
            age = elapsed = TimeSpan.Zero;

        age += elapsed;
        while (true)
        {
            if (active is { } shot)
            {
                if (age < shot.Duration)
                    return Show(shot, age / shot.Duration, facing);
                age -= shot.Duration;
                active = null;
                if (IsTravel(shot.Id))
                {
                    Pose = Destination(shot.Id);
                    tailNext = false;
                }
                else if (Perching || shot.Id is ReclineBlink or Rest)
                    delay = Interval(false);
                Completed?.Invoke(shot.Id);
            }

            if (Pose != Target)
            {
                active = clips[Route(Pose, Next(Pose, Target))];
                continue;
            }
            if (!Perching && Pose == Sleep)
            {
                var breathe = clips[Breathe];
                age = TimeSpan.FromTicks(age.Ticks % breathe.Duration.Ticks);
                return Show(breathe, age / breathe.Duration, facing);
            }
            if (Perching || state is BehaviorState.Idle or BehaviorState.Sitting)
            {
                delay ??= Interval(Pose == Recline);
                if (age >= delay.Value)
                {
                    age -= delay.Value;
                    delay = null;
                    active = clips[NextMicro()] with { Loop = false };
                    if (age >= active.Value.Duration)
                    {
                        active = null;
                        delay = Interval(false);
                        age = TimeSpan.Zero;
                    }
                    continue;
                }
            }
            var still = Perching ? (Pose == Sleep ? PerchSleep : PerchRest) : (Pose == Sit ? Rest : Trot);
            return Show(clips[still], 0, facing);
        }
    }

    private AnimationId NextMicro()
    {
        if (!Perching) return Pose == Recline ? ReclineBlink : Rest;
        if (Pose == Sleep) return PerchBreathing;
        var next = tailNext ? PerchTail : PerchBlink;
        tailNext = !tailNext;
        return next;
    }

    private TimeSpan Interval(bool firstBlink) => TimeSpan.FromMilliseconds(Perching && Pose == Sleep
        ? random.Next(900, 2201) : firstBlink
        ? random.Next(600, 1501) : random.Next(4000, 12001));

    private AnimationFrame Show(Clip clip, double progress, Facing facing)
    {
        if (displayed != clip)
            Transitioned?.Invoke(displayed?.Id, clip.Id);
        displayed = clip;
        return new(clip, progress, facing);
    }

    private static bool IsTravel(AnimationId id) => id is ReclineToSit or SitToRecline or ReclineToSleep or SleepToRecline or PerchFallAsleep or PerchWake;
    private static VisualPose Destination(AnimationId id) => id switch
    {
        ReclineToSit => Sit, ReclineToSleep or PerchFallAsleep => Sleep, _ => Recline
    };

    private static VisualPose Next(VisualPose from, VisualPose target) => from == target || from == Recline ? target : Recline;

    private AnimationId Route(VisualPose from, VisualPose to) => (from, to) switch
    {
        (Recline, Sit) => ReclineToSit,
        (Recline, Sleep) => Perching ? PerchFallAsleep : ReclineToSleep,
        (Sit, Recline) => SitToRecline,
        (Sleep, Recline) => Perching ? PerchWake : SleepToRecline,
        _ => throw new InvalidOperationException("Not an adjacent pose.")
    };

    private static TimeSpan ReverseAge(Clip forward, Clip reverse, TimeSpan position)
    {
        long end = reverse.Duration.Ticks;
        var source = forward.FrameMilliseconds!;
        var target = reverse.FrameMilliseconds!;
        for (int index = 0; index < source.Count; index++)
        {
            long width = source[index] * TimeSpan.TicksPerMillisecond;
            long mirrored = target[source.Count - 1 - index] * TimeSpan.TicksPerMillisecond;
            if (position.Ticks < width)
                return TimeSpan.FromTicks(end - 1 - (long)(position.Ticks / (double)width * mirrored));
            position -= TimeSpan.FromTicks(width);
            end -= mirrored;
        }
        return TimeSpan.Zero;
    }
}
