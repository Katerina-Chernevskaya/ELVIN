using System.Text.Json.Serialization;

namespace Elvin.Core;

public enum BehaviorState { Following, Idle, Sitting, Sleeping, Curious, Paused }
public enum Facing { Left, Right }
public readonly record struct Activity(bool Moved, Facing Facing);

public sealed class CursorActivity
{
    private Position? previous;
    private Facing facing = Facing.Right;

    public Activity Observe(Position cursor)
    {
        var last = previous ?? cursor;
        previous = cursor;
        if (cursor.X != last.X)
            facing = cursor.X < last.X ? Facing.Left : Facing.Right;
        return new(cursor != last, facing);
    }
}

public sealed record BehaviorTiming(double IdleSeconds = 2, double SittingSeconds = 15,
    double SleepingSeconds = 120, double CuriousSeconds = 1)
{
    [JsonIgnore]
    public bool IsValid => ValidationError is null;

    [JsonIgnore]
    public string? ValidationError => this switch
    {
        _ when !(CuriousSeconds >= 0.001) => "Curious must last at least 0.001 seconds.",
        _ when !(CuriousSeconds < IdleSeconds) => "Idle must be longer than Curious.",
        _ when !(IdleSeconds < SittingSeconds) => "Sitting must start after Idle.",
        _ when !(SittingSeconds < SleepingSeconds) => "Sleeping must start after Sitting.",
        _ when !(SleepingSeconds <= 86400) => "Sleeping cannot exceed 86,400 seconds.",
        _ => null
    };
}

public sealed class BehaviorEngine
{
    private TimeSpan idle, sitting, sleeping, nextCuriousDuration;
    private TimeSpan inactive;
    private TimeSpan age;

    public BehaviorState State { get; private set; } = BehaviorState.Following;
    public TimeSpan Age => age;
    public TimeSpan CuriousDuration { get; private set; }

    public BehaviorEngine(BehaviorTiming timing) => UpdateTiming(timing);

    public void UpdateTiming(BehaviorTiming timing)
    {
        if (!timing.IsValid)
            throw new ArgumentOutOfRangeException(nameof(timing));
        idle = TimeSpan.FromSeconds(timing.IdleSeconds);
        sitting = TimeSpan.FromSeconds(timing.SittingSeconds);
        sleeping = TimeSpan.FromSeconds(timing.SleepingSeconds);
        nextCuriousDuration = TimeSpan.FromSeconds(timing.CuriousSeconds);
        if (State != BehaviorState.Curious)
            CuriousDuration = nextCuriousDuration;
        Advance(TimeSpan.Zero, false);
    }

    public void Pause() => State = BehaviorState.Paused;

    public void Wake()
    {
        if (State is not (BehaviorState.Sleeping or BehaviorState.Sitting))
            return;
        inactive = age = TimeSpan.Zero;
        CuriousDuration = nextCuriousDuration;
        State = BehaviorState.Curious;
    }

    public void Resume()
    {
        State = BehaviorState.Following;
        inactive = age = TimeSpan.Zero;
    }

    public void Advance(TimeSpan elapsed, bool moved)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsed, TimeSpan.Zero);
        if (State == BehaviorState.Paused)
            return;

        var sinceMovement = inactive + elapsed;
        inactive = moved ? TimeSpan.Zero : sinceMovement;
        age += elapsed;

        if (State == BehaviorState.Curious && age < CuriousDuration)
            return;
        if (moved && sinceMovement >= sitting)
        {
            CuriousDuration = nextCuriousDuration;
            State = BehaviorState.Curious;
            age = TimeSpan.Zero;
        }
        else if (inactive >= sleeping)
            (State, age) = (BehaviorState.Sleeping, inactive - sleeping);
        else if (inactive >= sitting)
            (State, age) = (BehaviorState.Sitting, inactive - sitting);
        else if (inactive >= idle)
            (State, age) = (BehaviorState.Idle, inactive - idle);
        else if (moved && sinceMovement >= idle)
            (State, age) = (BehaviorState.Following, TimeSpan.Zero);
        else if (State != BehaviorState.Following)
        {
            age = State == BehaviorState.Curious ? age - CuriousDuration : TimeSpan.Zero;
            State = BehaviorState.Following;
        }
    }
}
