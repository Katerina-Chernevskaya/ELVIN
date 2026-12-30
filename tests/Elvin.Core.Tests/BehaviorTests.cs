using Elvin.Core;
using Xunit;
using static Elvin.Core.BehaviorState;

namespace Elvin.Core.Tests;

public class BehaviorTests
{
    private readonly BehaviorEngine engine = new(new());
    private readonly AnimationPlayer player = new();

    private AnimationFrame? Step(int milliseconds, bool moved = false)
    {
        var elapsed = TimeSpan.FromMilliseconds(milliseconds);
        engine.Advance(elapsed, moved);
        return player.Update(engine, Facing.Left, elapsed);
    }

    [Fact]
    public void CursorOnlyCountsChangesAndRetainsHorizontalFacing()
    {
        var detector = new CursorActivity();
        Assert.Equal(new Activity(false, Facing.Right), detector.Observe(new(10, -2)));
        Assert.Equal(new Activity(true, Facing.Left), detector.Observe(new(-10, -2)));
        Assert.Equal(new Activity(true, Facing.Left), detector.Observe(new(-10, 0)));
        Assert.Equal(new Activity(false, Facing.Left), detector.Observe(new(-10, 0)));
        Assert.Equal(new Activity(true, Facing.Right), detector.Observe(new(1, 0)));
    }

    [Theory]
    [InlineData(0, Following, AnimationId.Trot)]
    [InlineData(1999, Following, AnimationId.Trot)]
    [InlineData(2000, Idle, AnimationId.Blink)]
    [InlineData(14999, Idle, AnimationId.Blink)]
    [InlineData(15000, Sitting, AnimationId.Rest)]
    [InlineData(119999, Sitting, AnimationId.Rest)]
    [InlineData(120000, Sleeping, AnimationId.Breathe)]
    public void BoundariesAndPauseFromEveryLoop(int milliseconds, BehaviorState state, AnimationId id)
    {
        var frame = Step(milliseconds)!.Value;
        Assert.Equal(state, engine.State);
        Assert.Equal(id, frame.Clip.Id);
        Assert.True(frame.Clip.Loop);
        Assert.Equal(Facing.Left, frame.Facing);
        CheckPause();
    }

    private void CheckPause()
    {
        var age = engine.Age;
        engine.Pause();
        Assert.Null(Step(180000, true));
        Assert.Equal(Paused, engine.State);
        Assert.Equal(age, engine.Age);
        engine.Resume();
        Assert.Equal(AnimationId.Trot, Step(0)!.Value.Clip.Id);
        Assert.Equal(Following, engine.State);
        Assert.Equal(TimeSpan.Zero, engine.Age);
    }

    [Fact]
    public void InactivityIsCumulativeAndIdleMotionResetsIt()
    {
        Step(2000);
        Assert.Equal(Idle, engine.State);
        Step(100, true);
        Assert.Equal(Following, engine.State);
        Step(1999);
        Assert.Equal(Following, engine.State);
        Step(1);
        Assert.Equal(Idle, engine.State);
        Step(13000);
        Assert.Equal(Sitting, engine.State);
        Step(105000);
        Assert.Equal(Sleeping, engine.State);
    }

    [Theory]
    [InlineData(15000)]
    [InlineData(120000)]
    public void WakeDoesNotRestartOnMovementAndCompletesOnce(int rest)
    {
        var completed = new List<AnimationId>();
        var transitions = new List<(AnimationId?, AnimationId?)>();
        player.Completed += completed.Add;
        player.Transitioned += (from, to) => transitions.Add((from, to));
        Step(rest);
        var alert = Step(1, true)!.Value;
        Assert.Equal(Curious, engine.State);
        Assert.Equal(AnimationId.Alert, alert.Clip.Id);
        Assert.False(alert.Clip.Loop);
        Assert.Equal(0, alert.Progress);
        Assert.Equal(.999, Step(999, true)!.Value.Progress, 6);
        Assert.Empty(completed);
        Step(1);
        Assert.Equal(Following, engine.State);
        Assert.Equal((AnimationId.Alert, AnimationId.Trot), transitions.Last());
        Assert.Equal(0, Step(600)!.Value.Progress);
        Assert.Equal(AnimationId.Alert, Assert.Single(completed));
    }

    [Fact]
    public void DelayedSampleFinishesOneShotBeforeNextWake()
    {
        var completed = new List<AnimationId>();
        player.Completed += completed.Add;
        Step(14999, true);
        Assert.Equal(Following, engine.State);
        Step(15000, true);
        Assert.Equal(Curious, engine.State);
        Assert.Equal(0, Step(120000, true)!.Value.Progress);
        Assert.Equal(Curious, engine.State);
        Assert.Single(completed);
        Step(2000);
        Assert.Equal(Idle, engine.State);
        Assert.Equal(2, completed.Count);
    }

    [Fact]
    public void PausingCuriousCancelsRatherThanCompletes()
    {
        player.Completed += _ => Assert.Fail("Interrupted clip completed");
        Step(15000, true);
        Assert.Equal(Curious, engine.State);
        CheckPause();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(17)]
    [InlineData(250)]
    [InlineData(200000)]
    public void SameObservationTimelineGivesSameStateAndPhase(int period)
    {
        void WaitFor(int duration)
        {
            while (duration > period)
            {
                Step(period);
                duration -= period;
            }
            Step(duration);
        }

        WaitFor(120500);
        Assert.Equal(Sleeping, engine.State);
        Assert.Equal(.125, Step(0)!.Value.Progress);
        Step(0, true);
        WaitFor(1150);
        Assert.Equal(Following, engine.State);
        Assert.Equal(.25, Step(0)!.Value.Progress);
        WaitFor(850);
        Assert.Equal(Idle, engine.State);
    }

    [Fact]
    public void CustomTimingAndInvalidFallbackPreserveOffsets()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"OffsetX":7,"Timing":{"SittingSeconds":3,"SleepingSeconds":4,"CuriousSeconds":0.5}}""");
            var custom = new BehaviorEngine(Settings.Load(path).Timing!);
            custom.Advance(TimeSpan.FromSeconds(3), false);
            Assert.Equal(Sitting, custom.State);
            custom.Advance(TimeSpan.FromSeconds(1), false);
            Assert.Equal(Sleeping, custom.State);
            custom.Advance(TimeSpan.Zero, true);
            Assert.Equal(Curious, custom.State);
            custom.Advance(TimeSpan.FromMilliseconds(500), false);
            Assert.Equal(Following, custom.State);
            File.WriteAllText(path, """{"OffsetX":7,"Timing":{"IdleSeconds":15}}""");
            Assert.Equal(new Settings(7), Settings.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
