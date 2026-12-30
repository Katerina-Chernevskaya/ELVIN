using Elvin.Core;
using Xunit;

namespace Elvin.Core.Tests;

public class RuntimeTests
{
    [Theory]
    [InlineData(false, true, BehaviorState.Following, 16)]
    [InlineData(false, false, BehaviorState.Following, 50)]
    [InlineData(false, false, BehaviorState.Sitting, 100)]
    [InlineData(false, false, BehaviorState.Sleeping, 100)]
    [InlineData(true, true, BehaviorState.Following, 250)]
    [InlineData(true, false, BehaviorState.Paused, 0)]
    public void Scheduling(bool hidden, bool moving, BehaviorState state, int milliseconds) =>
        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), DesktopRuntime.Interval(hidden, moving, state));

    [Fact]
    public void DiagnosticsAndDisplayGatesSkipBacklog()
    {
        var gate = new SampleGate(TimeSpan.FromSeconds(1));
        Assert.True(gate.Due(TimeSpan.Zero));
        Assert.False(gate.Due(TimeSpan.FromMilliseconds(999)));
        Assert.True(gate.Due(TimeSpan.FromSeconds(1)));
        Assert.True(gate.Due(TimeSpan.FromHours(6)));
        Assert.False(gate.Due(TimeSpan.FromHours(6)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OverlappingSystemSignalsAreIdempotentAndPreserveIntent(bool paused)
    {
        var policy = new VisibilityPolicy { Manual = true };
        if (paused) policy.Pause();
        for (int cycle = 0; cycle < 100; cycle++)
        {
            Assert.True(policy.SetSystem(Suppression.Suspended, true));
            Assert.False(policy.SetSystem(Suppression.Suspended, true));
            Assert.True(policy.SetSystem(Suppression.Locked, true));
            Assert.True(policy.SetSystem(Suppression.Suspended, false));
            Assert.True(policy.Blocked);
            Assert.False(policy.ShouldRender);
            Assert.True(policy.SetSystem(Suppression.Locked, false));
            Assert.False(policy.SetSystem(Suppression.Locked, false));
            Assert.False(policy.Blocked);
            Assert.Equal(paused, policy.Paused);
            Assert.True(policy.Manual);
        }
    }

    [Fact]
    public void RepeatedErrorsAreThrottledPerCategory()
    {
        var errors = new ErrorHistory();
        Assert.True(errors.Report("display", TimeSpan.Zero));
        Assert.True(errors.Report("window", TimeSpan.FromSeconds(1)));
        Assert.False(errors.Report("display", TimeSpan.FromSeconds(299)));
        Assert.Equal("display", errors.Latest);
        Assert.True(errors.Report("display", TimeSpan.FromSeconds(300)));
    }
}
