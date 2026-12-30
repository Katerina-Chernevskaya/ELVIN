using System.Text.Json.Nodes;
using Elvin.Core;
using Elvin.Rendering;
using Xunit;
using static Elvin.Core.AnimationId;
using static Elvin.Core.VisualPose;

namespace Elvin.Core.Tests;

public class NaturalPlaybackTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "assets", "character");
    private static readonly string Addon = Path.Combine(Root, "manifest-additions.json");
    private static readonly Character<object> Pack = Character<object>.Load(Root, (_, _) => new object(),
        message => Assert.Fail(message), includeAdditions: true)!;
    private readonly BehaviorEngine behavior = new(new());
    private readonly VisualCoordinator visual = new(Pack.Clips, new Random(42));

    private AnimationFrame Step(int milliseconds, bool moved = false, Facing facing = Facing.Right)
    {
        var elapsed = TimeSpan.FromMilliseconds(milliseconds);
        behavior.Advance(elapsed, moved);
        return visual.Update(behavior, facing, elapsed)!.Value;
    }

    [Theory]
    [InlineData("version", "4B.1-preview-v1")]
    [InlineData("baseVersion", "2.0")]
    [InlineData("palettes", null)]
    [InlineData("anchor", null)]
    [InlineData("clips", null)]
    public void RejectsWrongAddOn(string field, string? value)
    {
        var json = JsonNode.Parse(File.ReadAllText(Addon))!;
        json[field] = value;
        Assert.Throws<InvalidDataException>(() => CharacterManifest.Parse(json.ToJsonString(), true));
    }

    [Theory]
    [InlineData("kind", "\"Micro\"")]
    [InlineData("fromPose", "\"Sleep\"")]
    [InlineData("toPose", "\"Recline\"")]
    [InlineData("pathPattern", "\"../SitAlert.png\"")]
    [InlineData("frameCount", "2")]
    [InlineData("loop", "true")]
    [InlineData("durationMs", "651")]
    [InlineData("frameDurationsMs", "[0,550,100]")]
    public void RejectsBadClip(string field, string value)
    {
        var json = JsonNode.Parse(File.ReadAllText(Addon))!;
        json["clips"]!["SitAlert"]![field] = JsonNode.Parse(value);
        Assert.Throws<InvalidDataException>(() => CharacterManifest.Parse(json.ToJsonString(), true));
    }

    [Fact]
    public void RuntimeDecodesOnlyDistinctPngFiles()
    {
        int decoded = 0;
        var pack = Character<object>.Load(Root, (size, pixels) =>
        {
            Assert.Equal(384, size);
            Assert.Equal(size * size * 4, pixels.Length);
            decoded++;
            return new object();
        }, message => Assert.Fail(message), true);
        Assert.NotNull(pack);
        Assert.Equal(46, decoded);
    }

    [Fact]
    public void BothPalettesShareExactEndpointAndReverseFrames()
    {
        var manifest = CharacterManifest.Parse(File.ReadAllText(Addon), true);
        Assert.Equal(52, manifest.Clips.Values.Sum(clip => clip.FrameCount) * manifest.Palettes.Length);
        foreach (var palette in Enum.GetValues<Appearance>())
        {
            object Image(AnimationId id, double phase) => Pack.Select(palette, new(Pack.Clips[id], phase, Facing.Right));
            foreach (var (forward, reverse, destination) in new[] { (ReclineToSit, SitToRecline, Rest), (ReclineToSleep, SleepToRecline, Breathe) })
            {
                Assert.Same(Image(Trot, 0), Image(forward, 0));
                Assert.Same(Image(destination, 0), Image(forward, 1));
                for (int index = 0; index < 5; index++)
                    Assert.Same(Image(forward, index / 4d), Image(reverse, 1 - index / 4d));
            }
            Assert.NotSame(Image(SitAlert, 0), Image(SitAlert, .5));
            Assert.NotSame(Image(ReclineBlink, 0), Image(ReclineBlink, .5));
        }
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("endpoint")]
    [InlineData("corrupt")]
    public void InvalidAdditionKeepsBasePlayback(string problem)
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            {
                if (file == Addon && problem == "missing") continue;
                string destination = Path.Combine(temp.FullName, Path.GetRelativePath(Root, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination);
            }
            string frame = Path.Combine(temp.FullName, "frames/RoyalAmethyst/SitAlert/00.png");
            if (problem == "endpoint") File.Copy(Path.Combine(Root, "frames/Original/Rest/00.png"), frame, true);
            if (problem == "corrupt") File.WriteAllText(frame, "broken");
            var errors = new List<string>();
            var pack = Character<object>.Load(temp.FullName, (_, _) => new object(), errors.Add, true)!;
            Assert.Contains("v3 playback", Assert.Single(errors));
            Assert.DoesNotContain(SitAlert, pack.Clips.Keys);
            Assert.Contains(Blink, pack.Clips.Keys);
            Assert.Contains(Alert, pack.Clips.Keys);
        }
        finally { temp.Delete(true); }
    }

    [Fact]
    public void IdleBlinksOnceThenWaitsWithoutChangingInactivity()
    {
        var seed = new Random(42);
        int initial = seed.Next(600, 1501), repeat = seed.Next(4000, 12001);
        behavior.UpdateTiming(new(2, 30, 60));
        Assert.Equal(Trot, Step(2000).Clip.Id);
        Assert.Equal(Trot, Step(initial - 1).Clip.Id);
        Assert.Equal(ReclineBlink, Step(1).Clip.Id);
        Assert.Equal(Trot, Step(310).Clip.Id);
        Assert.Equal(Trot, Step(repeat - 1).Clip.Id);
        Assert.Equal(ReclineBlink, Step(1).Clip.Id);
        Assert.Equal(TimeSpan.FromMilliseconds(initial + 310 + repeat), behavior.Age);
        Assert.Equal(Trot, Step(1, true).Clip.Id);
    }

    [Fact]
    public void SeatedWakeScalesOnlyEarTwitchAndNeverRepeats()
    {
        var completed = new List<AnimationId>();
        visual.Completed += completed.Add;
        behavior.UpdateTiming(new(CuriousSeconds: .2));
        Assert.Equal(ReclineToSit, Step(15000).Clip.Id);
        Assert.Equal(BehaviorState.Sitting, behavior.State);
        Assert.Equal(Recline, visual.Pose);
        Assert.Equal(Sit, visual.Target);
        Assert.Equal(Rest, Step(740).Clip.Id);
        Assert.Equal(SitAlert, Step(1, true).Clip.Id);
        Assert.Equal(.5, Step(100, true).Progress);
        behavior.UpdateTiming(new(CuriousSeconds: .5));
        Assert.Equal(SitToRecline, Step(100, true).Clip.Id);
        Assert.Equal(SitToRecline, Step(739, true).Clip.Id);
        Assert.Equal(Trot, Step(1, true).Clip.Id);
        Assert.Equal(new[] { ReclineToSit, SitAlert, SitToRecline }, completed);
    }

    [Fact]
    public void TailPlaysOneCycleThenHolds()
    {
        Step(15000);
        Assert.Equal(0, Step(740).Progress);
        int wait = new Random(42).Next(4000, 12001);
        Assert.Null(visual.Active);
        Assert.False(Step(wait).Clip.Loop);
        Assert.Equal(.5, Step(2000).Progress);
        Assert.Equal(0, Step(2000).Progress);
        Assert.Null(visual.Active);
    }

    [Fact]
    public void RoutesBothWaysThroughReclineAndCarriesOvershoot()
    {
        Step(15000);
        Step(740);
        Assert.Equal(SitToRecline, Step(104260).Clip.Id);
        var second = Step(865);
        Assert.Equal(ReclineToSleep, second.Clip.Id);
        Assert.Equal(.1, second.Progress, 6);
        Assert.Equal(Breathe, Step(1125).Clip.Id);
        Assert.Equal(.25, Step(1000).Progress);
        behavior.UpdateTiming(new(SleepingSeconds: 200));
        Assert.Equal(SleepToRecline, Step(0).Clip.Id);
        Assert.Equal(ReclineToSit, Step(740).Clip.Id);
        Assert.Equal(Rest, Step(740).Clip.Id);
    }

    [Fact]
    public void SleepingWakeNeverPlaysSeatedAlert()
    {
        Step(120000);
        Assert.Equal(Breathe, Step(1250).Clip.Id);
        Assert.Equal(SleepToRecline, Step(1, true).Clip.Id);
        Assert.Equal(Trot, Step(740, true).Clip.Id);
        Assert.Equal(BehaviorState.Curious, behavior.State);
    }

    [Theory]
    [InlineData(15000, 100, SitToRecline)]
    [InlineData(15000, 555, SitToRecline)]
    [InlineData(120000, 450, SleepToRecline)]
    [InlineData(120000, 990, SleepToRecline)]
    public void MovementReversesOnIdenticalFrame(int wait, int age, AnimationId reverse)
    {
        Step(wait);
        var before = Step(age);
        var after = Step(16, true);
        Assert.Equal(reverse, after.Clip.Id);
        foreach (var palette in Enum.GetValues<Appearance>())
            Assert.Same(Pack.Select(palette, before), Pack.Select(palette, after));
        Assert.Equal(Trot, Step(740, true).Clip.Id);
    }

    [Fact]
    public void TimingAndGeometryChangesKeepPhaseUntilTargetChanges()
    {
        int changes = 0;
        visual.Transitioned += (_, _) => changes++;
        Step(15000);
        var frame = Step(370);
        behavior.UpdateTiming(new(SittingSeconds: 14));
        foreach (int size in new[] { 96, 128, 160, 192 })
        {
            var display = new Display(0, 0, 1920, 1080, 1.5, size);
            Assert.Equal(size * 1.5, display.Size);
            Assert.NotSame(Pack.Select(Appearance.Original, frame), Pack.Select(Appearance.RoyalAmethyst, frame));
            Assert.Equal(frame.Progress, Step(0, facing: Facing.Left).Progress);
        }
        Assert.Equal(1, changes);
        behavior.UpdateTiming(new(SittingSeconds: 20));
        Assert.Equal(SitToRecline, Step(0).Clip.Id);
        Assert.Equal(Trot, Step(740).Clip.Id);
    }

    [Fact]
    public void RapidShortThresholdsPauseAndResumeWithoutStaleShots()
    {
        behavior.UpdateTiming(new(.01, .02, .03, .005));
        visual.Completed += _ => Assert.Fail("Cancelled transition completed");
        for (int index = 0; index < 20; index++)
        {
            Assert.Equal(ReclineToSit, Step(20).Clip.Id);
            Assert.Equal(SitToRecline, Step(1, true).Clip.Id);
        }
        behavior.Pause();
        Assert.Null(visual.Update(behavior, Facing.Left, TimeSpan.FromDays(1)));
        Assert.Null(visual.Active);
        behavior.Resume();
        Assert.Equal(Trot, Step(0).Clip.Id);
    }
}
