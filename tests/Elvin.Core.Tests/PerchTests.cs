using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Elvin.Core;
using Elvin.Rendering;
using Xunit;
using static Elvin.Core.AnimationId;

namespace Elvin.Core.Tests;

public class PerchTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "assets", "character");
    private static readonly Character<byte[]> Pack = Character<byte[]>.Load(Root, (_, bytes) => bytes, Assert.Fail, true, true)!;
    private static readonly MonitorArea Main = new(new(0, 0, 1920, 1080), new(0, 40, 1920, 1040), 96);
    private static readonly WindowSnapshot Window = new(1, new(100, 300, 900, 800), false, [Main]);
    private static readonly PlacementGeometry Geometry = new(perchAvailable: true);
    private static readonly Placement Edge = Geometry.Edge(Window, 128)!.Value;
    private readonly BehaviorEngine behavior = new(new());
    private readonly VisualCoordinator visual = new(Pack.Clips, new Random(42));

    [Fact]
    public void SpriteKeysSkipRedundantLookupsButRespectFramesFacingAndAppearance()
    {
        var frame = Step(0);
        var key = Pack.Key(Appearance.Original, frame);
        Assert.Equal(key, Pack.Key(Appearance.Original, frame with { Progress = .99 }));
        Assert.NotEqual(key, Pack.Key(Appearance.RoyalAmethyst, frame));
        Assert.NotEqual(key, Pack.Key(Appearance.Original, frame with { Facing = Facing.Left }));
        Assert.Same(Pack.Select(key), Pack.Select(Appearance.Original, frame));
        Assert.Equal(58, Pack.BitmapCount);
        var travel = Step(120000);
        Assert.NotEqual(Pack.Key(Appearance.Original, travel), Pack.Key(Appearance.Original, Step(400)));
    }

    [Fact]
    public void ClockDiscontinuityDoesNotReplayTravelOrAdvanceRest()
    {
        Step(0);
        Step(120000);
        var previous = Step(100);
        var gap = DesktopRuntime.Elapsed(TimeSpan.FromHours(10));
        behavior.Advance(gap, false);
        Assert.Equal(previous, visual.Update(behavior, Facing.Right, gap, Edge));
        Assert.Equal(BehaviorState.Sleeping, behavior.State);
        Assert.Equal(TimeSpan.Zero, DesktopRuntime.Elapsed(TimeSpan.FromSeconds(-1)));
        Assert.Equal(TimeSpan.FromMilliseconds(250), DesktopRuntime.Elapsed(TimeSpan.FromMilliseconds(250)));
    }

    [Theory]
    [InlineData(true, PerchWake)]
    [InlineData(false, SleepToRecline)]
    public void ExplicitWakeUsesActualFamilyWithoutPointerMotion(bool perched, AnimationId expected)
    {
        var location = perched ? Edge : Geometry.Desktop([Main], 128, default, true)!.Value;
        Step(0, location);
        Step(120000, location);
        Step(1500, location);
        behavior.Wake();
        Assert.Equal(expected, Step(0, location).Clip.Id);
        Assert.Equal(BehaviorState.Curious, behavior.State);
        Step(1999, location);
        Assert.Equal(BehaviorState.Following, behavior.State);
        Step(1, location);
        Assert.Equal(BehaviorState.Idle, behavior.State);
        behavior.Pause();
        behavior.Wake();
        Assert.Equal(BehaviorState.Paused, behavior.State);
    }

    private AnimationFrame Step(int milliseconds, Placement? location = null, bool moved = false)
    {
        var elapsed = TimeSpan.FromMilliseconds(milliseconds);
        behavior.Advance(elapsed, moved);
        return visual.Update(behavior, Facing.Left, elapsed, location ?? Edge)!.Value;
    }

    [Fact]
    public void StandardInventoryUnchanged()
    {
        var files = Directory.EnumerateFiles(Root, "*.png", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Where(path => !path.Contains("/Perch")).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(86, files.Length);
        string inventory = string.Join('\n', files.Select(path => $"{path}:{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Root, path))))}"));
        Assert.Equal("C545AD104AE30E2AFFB67A025E43D2783CA07800CC1A03DD2903C1DDE14C6694",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(inventory))));
    }

    [Fact]
    public void BothPalettesShareCanvasAndAllSevenClipsFitMeasuredEnvelope()
    {
        Assert.Equal("5C-preview-v1", Pack.Versions.Perch);
        int left = 384, top = 384, right = 0, bottom = 0, count = 0;
        var unique = new HashSet<byte[]>();
        foreach (var id in new[] { PerchRest, PerchSleep, PerchBlink, PerchTail, PerchBreathing, PerchWake, PerchFallAsleep })
        {
            var clip = Pack.Clips[id];
            var times = clip.FrameMilliseconds!;
            Assert.Equal(id is PerchRest or PerchSleep ? 1 : 3, times.Count);
            Assert.Equal(TimeSpan.FromMilliseconds(times.Sum()), clip.Duration);
            foreach (var palette in Enum.GetValues<Appearance>())
            {
                int start = 0;
                foreach (int duration in times)
                {
                    var frame = new AnimationFrame(clip, start / clip.Duration.TotalMilliseconds, Facing.Right);
                    var pixels = Pack.Select(palette, frame);
                    Assert.Equal(384 * 384 * 4, pixels.Length);
                    count++;
                    start += duration;
                    if (!unique.Add(pixels)) continue;
                    for (int index = 0; index < 384 * 384; index++)
                    {
                        if (pixels[index * 4 + 3] == 0) continue;
                        left = Math.Min(left, index % 384);
                        right = Math.Max(right, index % 384 + 1);
                        top = Math.Min(top, index / 384);
                        bottom = Math.Max(bottom, index / 384 + 1);
                    }
                }
            }
        }
        Assert.Equal(34, count);
        Assert.Equal(12, unique.Count);
        Assert.Equal(PlacementGeometry.PerchSprite, new PixelBounds(left, top, right, bottom));
    }

    [Theory]
    [InlineData("canvas", "width", "383")]
    [InlineData("anchor", "y", "340")]
    [InlineData("clips", "PerchTail", "null")]
    [InlineData("PerchWake", "frameCount", "2")]
    [InlineData("PerchWake", "durationMs", "519")]
    [InlineData("PerchWake", "frameDurationsMs", "[120,400,0]")]
    [InlineData("PerchWake", "fromPose", "\"PerchRest\"")]
    [InlineData("PerchTail", "loop", "true")]
    public void RejectsIncompatibleManifest(string section, string field, string value)
    {
        var json = JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "manifest-perch.json")))!;
        (json[section] ?? json["clips"]![section])![field] = JsonNode.Parse(value);
        Assert.Throws<InvalidDataException>(() => CharacterManifest.Parse(json.ToJsonString(), perch: true));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("invalid")]
    [InlineData("incomplete")]
    [InlineData("swapped")]
    public void PackFailureRetainsCompleteStandardPlayback(string problem)
    {
        var temporary = Directory.CreateTempSubdirectory();
        try
        {
            foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(temporary.FullName, Path.GetRelativePath(Root, file));
                if (file.EndsWith("manifest-perch.json") && problem == "missing") continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                if (file.EndsWith("manifest-perch.json") && problem == "invalid")
                    File.WriteAllText(destination, "{");
                else if (file.Replace('\\', '/').EndsWith("RoyalAmethyst/PerchTail/01.png"))
                {
                    if (problem == "incomplete") continue;
                    File.Copy(problem == "swapped" ? Path.Combine(Root, "frames/Original/PerchTail/01.png") : file, destination);
                }
                else File.Copy(file, destination);
            }
            var errors = new List<string>();
            var pack = Character<object>.Load(temporary.FullName, (_, _) => new object(), errors.Add, true, true)!;
            Assert.Contains("Phase 5B", Assert.Single(errors));
            Assert.Equal(PlaybackMode.Natural, pack.Versions.Mode);
            Assert.Null(pack.Versions.Perch);
            Assert.Equal(11, pack.Clips.Count);
            var edge = new PlacementGeometry(perchAvailable: pack.Versions.Perch != null).Edge(Window, 128)!.Value;
            Assert.Equal(AnimationFamily.Standard, edge.Family);
            Assert.Equal(Trot, new VisualCoordinator(pack.Clips, new Random(1)).Update(behavior, Facing.Right, default, edge)!.Value.Clip.Id);
        }
        finally { temporary.Delete(true); }
    }

    [Theory]
    [InlineData(PlacementSource.Cursor)]
    [InlineData(PlacementSource.FixedLocation)]
    [InlineData(PlacementSource.DesktopFallback)]
    public void OnlyWindowAnchorCanPerch(PlacementSource source)
    {
        Assert.Equal(PerchRest, Step(0).Clip.Id);
        Assert.Equal(Trot, Step(10, Edge with { Source = source }).Clip.Id);
        Assert.Equal(AnimationFamily.Standard, visual.Family);
    }

    [Theory]
    [InlineData(96, 96)]
    [InlineData(128, 120)]
    [InlineData(160, 144)]
    [InlineData(192, 192)]
    public void CommonSupportLineAcrossDpiSizesAndPalettes(int dip, int dpi)
    {
        var left = new MonitorArea(new(-1600, -300, 0, 900), new(-1600, -300, 0, 860), (uint)dpi);
        var spanning = Window with { Bounds = new(-900, 100, 100, 600), Monitors = [Main, left] };
        var location = Geometry.Edge(spanning, dip)!.Value;
        Assert.Equal(left, location.Monitor);
        Assert.Equal(new Position(-450, 100), location.Anchor);
        Assert.Equal(dip * dpi / 96, location.Size);
        Assert.Equal(100 - Math.Round(267d * location.Size / 384), location.Origin.Y);
        Assert.Equal(-450 - Math.Round(192d * location.Size / 384), location.Origin.X);
        var frame = Step(0, location);
        Assert.Equal(Facing.Right, frame.Facing);
        Assert.NotSame(Pack.Select(Appearance.Original, frame), Pack.Select(Appearance.RoyalAmethyst, frame));
        Assert.Equal(location, Geometry.Edge(spanning, dip));
        Assert.Equal(PerchRest, Step(10, Edge).Clip.Id);
        Assert.Equal(340, PlacementGeometry.AnchorY(AnimationFamily.Standard));
        Assert.Equal(267, PlacementGeometry.AnchorY(location.Family));
    }

    [Fact]
    public void RejectsClippedPawAndHeadWithoutTryingStandardEdge()
    {
        Placement? At(int top) => Geometry.Edge(Window with { Bounds = new(100, top, 900, 1080) }, 192);
        Assert.Null(At(169));
        Assert.NotNull(At(170));
        Assert.NotNull(At(986));
        Assert.Null(At(987));
        var fallback = Geometry.Desktop([Main], 192, default, false)!.Value;
        Assert.Equal(AnimationFamily.Standard, fallback.Family);
        Assert.Equal(fallback.Origin.Y + 170, fallback.Anchor.Y);
    }

    [Fact]
    public void IsolatedBlinksAndTailCyclesDoNotResetOnMotion()
    {
        var seed = new Random(42);
        int blink = seed.Next(600, 1501), wait = seed.Next(4000, 12001);
        Step(0);
        Assert.Equal(PerchRest, Step(blink - 1).Clip.Id);
        Assert.Equal(PerchBlink, Step(1).Clip.Id);
        var moving = Edge with { Origin = new(300, 200) };
        var middle = Step(130, moving);
        Assert.Equal(PerchBlink, middle.Clip.Id);
        Assert.Equal(130d / 310, middle.Progress, 6);
        Assert.Equal(PerchRest, Step(180).Clip.Id);
        Assert.Equal(PerchRest, Step(wait - 1).Clip.Id);
        Assert.Equal(PerchTail, Step(1).Clip.Id);
        Assert.Equal(PerchRest, Step(950).Clip.Id);
        Step(15000);
        Assert.Equal(BehaviorState.Sitting, behavior.State);
        Assert.Equal(VisualPose.Recline, visual.Pose);
    }

    [Fact]
    public void SleepStillBreathAndValidWakeUseAuthoredEndpoints()
    {
        var rest = Step(0);
        var falling = Step(120000);
        Assert.Equal(PerchFallAsleep, falling.Clip.Id);
        Assert.Same(Pack.Select(Appearance.Original, rest), Pack.Select(Appearance.Original, falling));
        var sleep = Step(520);
        Assert.Equal(PerchSleep, sleep.Clip.Id);
        for (int index = 0; index < 24 && visual.Active == null; index++) Step(100);
        Assert.Equal(PerchBreathing, visual.Active);
        Assert.Equal(PerchSleep, Step(2800).Clip.Id);
        var wake = Step(10, moved: true);
        Assert.Equal(PerchWake, wake.Clip.Id);
        Assert.Same(Pack.Select(Appearance.Original, sleep), Pack.Select(Appearance.Original, wake));
        Assert.Equal(PerchRest, Step(520).Clip.Id);
    }

    [Fact]
    public void InterruptedTravelMirrorsFrameAndDetachesWithoutCompleting()
    {
        var completions = new List<AnimationId>();
        visual.Completed += completions.Add;
        Step(0);
        Step(120000);
        var middle = Step(220);
        var reverse = Step(0, moved: true);
        Assert.Equal(PerchWake, reverse.Clip.Id);
        Assert.Same(Pack.Select(Appearance.Original, middle), Pack.Select(Appearance.Original, reverse));
        Assert.Equal(Trot, Step(10, Geometry.Desktop([Main], 128, default, false)).Clip.Id);
        Assert.Empty(completions);
    }

    [Fact]
    public void TrackedWindowLosingPawClearanceReleasesAndReacquiresWithoutClockReset()
    {
        var provider = new Tracker();
        var placement = new PlacementCoordinator(provider, Geometry);
        placement.Select(PlacementMode.DesktopCompanion);
        int previous = 0;
        AnimationId Sample(int milliseconds)
        {
            var cursor = new Position(milliseconds, 100);
            var elapsed = TimeSpan.FromMilliseconds(milliseconds - previous);
            previous = milliseconds;
            var input = placement.Observe(cursor);
            behavior.Advance(elapsed, input.Moved);
            var location = placement.Step(TimeSpan.FromMilliseconds(milliseconds), elapsed, cursor, default,
                new Settings(SizeDip: 192, Placement: placement.Mode), WindowSample.From(provider.Current));
            return visual.Update(behavior, input.Facing, elapsed, location)!.Value.Clip.Id;
        }
        Assert.Equal(PerchRest, Sample(0));
        provider.Current = Window with { Bounds = new(120, 450, 910, 850) };
        Sample(15000);
        Assert.Equal(450, placement.Current!.Value.Anchor.Y);
        Assert.Equal(1L, placement.Token);
        provider.Current = Window with { Bounds = new(120, 1000, 910, 1200) };
        Assert.Equal(Rest, Sample(15100));
        Assert.Equal(PlacementSource.DesktopFallback, placement.Current!.Value.Source);
        Assert.Null(placement.Token);
        provider.Current = Window;
        Assert.Equal(Rest, Sample(15599));
        Assert.Equal(PerchRest, Sample(15600));
        Assert.Equal(2L, placement.Token);
        Assert.Equal(PerchFallAsleep, Sample(120000));
    }

    private sealed class Tracker : IPlacementProvider
    {
        private long sequence;
        public WindowSnapshot Current = Window;
        public long? Acquire(long candidate) => ++sequence;
        public WindowSample Track(long token) => WindowSample.From(Current);
        public void Release() { }
        public IReadOnlyList<MonitorArea> Displays() => [Main];
    }

    [Fact]
    public void AttachmentLossAndReacquisitionRespectAccumulatedRest()
    {
        Step(0);
        Step(119900, Edge with { Origin = new(400, 300) });
        Assert.Equal(PerchFallAsleep, Step(100).Clip.Id);
        Assert.Equal(Breathe, Step(100, Geometry.Desktop([Main], 128, default, false)).Clip.Id);
        Assert.Equal(PerchSleep, Step(100).Clip.Id);
        Assert.Equal(TimeSpan.FromMilliseconds(200), behavior.Age);
        behavior.Pause();
        Assert.Null(visual.Update(behavior, Facing.Right, default, Edge));
        Assert.Null(visual.Active);
    }
}
