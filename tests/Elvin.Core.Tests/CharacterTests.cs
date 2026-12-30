using System.Text.Json.Nodes;
using Elvin.Core;
using Elvin.Rendering;
using Xunit;

namespace Elvin.Core.Tests;

public class CharacterTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "assets", "character");
    private static string Manifest => File.ReadAllText(Path.Combine(Root, "manifest.json"));

    [Theory]
    [InlineData("version", "2.0")]
    [InlineData("nativeFacing", "Left")]
    [InlineData("anchor", null)]
    [InlineData("canvas", null)]
    [InlineData("palettes", null)]
    [InlineData("clips", null)]
    public void RejectsIncompatiblePackages(string field, string? value)
    {
        var json = JsonNode.Parse(Manifest)!;
        json[field] = value;
        Assert.Throws<InvalidDataException>(() => CharacterManifest.Parse(json.ToJsonString()));
    }

    [Theory]
    [InlineData("frameCount", "2")]
    [InlineData("frameDurationsMs", "[2400,0,240,360]")]
    [InlineData("durationMs", "2999")]
    [InlineData("loop", "false")]
    [InlineData("pathPattern", "\"../other.png\"")]
    public void RejectsBrokenClip(string field, string value)
    {
        var json = JsonNode.Parse(Manifest)!;
        json["clips"]!["Blink"]![field] = JsonNode.Parse(value);
        Assert.Throws<InvalidDataException>(() => CharacterManifest.Parse(json.ToJsonString()));
    }

    [Fact]
    public void DecodesAllRuntimeFramesWithAlphaAndDistinctRestAndSleep()
    {
        int decoded = 0;
        var character = Character<byte[]>.Load(Root, (size, pixels) =>
        {
            Assert.Equal(384, size);
            Assert.Equal(size * size * 4, pixels.Length);
            bool transparent = false, partial = false;
            for (int index = 3; index < pixels.Length; index += 4)
            {
                transparent |= pixels[index] == 0;
                partial |= pixels[index] is > 0 and < 255;
            }
            Assert.True(transparent && partial);
            decoded++;
            return pixels;
        }, message => Assert.Fail(message));
        Assert.NotNull(character);
        Assert.Equal(34, decoded);
        foreach (var appearance in Enum.GetValues<Appearance>())
        {
            foreach (var clip in character.Clips.Values)
            {
                var pixels = character.Select(appearance, new(clip, 0, Facing.Right));
                int peak = clip.Id is AnimationId.Blink or AnimationId.Rest ? 253 : 255;
                Assert.Equal(peak, pixels.Where((_, index) => index % 4 == 3).Max());
            }
            var rest = character.Select(appearance, new(character.Clips[AnimationId.Rest], 0, Facing.Right));
            var sleep = character.Select(appearance, new(character.Clips[AnimationId.Breathe], 0, Facing.Right));
            Assert.False(rest.AsSpan().SequenceEqual(sleep));
        }
    }

    [Fact]
    public void SwitchesPaletteWithoutRestartingPlaybackAndReusesFrames()
    {
        var character = Character<object>.Load(Root, (_, _) => new object(), message => Assert.Fail(message))!;
        var engine = new BehaviorEngine(new(CuriousSeconds: 1.6));
        var player = new AnimationPlayer(character.Clips);
        int transitions = 0, completions = 0;
        player.Transitioned += (_, _) => transitions++;
        player.Completed += _ => completions++;
        AnimationFrame Step(int milliseconds, bool moved = false)
        {
            var elapsed = TimeSpan.FromMilliseconds(milliseconds);
            engine.Advance(elapsed, moved);
            return player.Update(engine, Facing.Right, elapsed)!.Value;
        }

        object Original(AnimationFrame frame) => character.Select(Appearance.Original, frame);
        var trot = Original(Step(0));
        Assert.Same(trot, Original(Step(599, true)));
        Assert.Same(trot, Original(Step(601, true)));
        var open = Original(Step(2000));
        Assert.Same(open, Original(Step(2399)));
        var blink = Step(1);
        Assert.NotSame(open, Original(blink));
        Assert.NotSame(Original(blink), character.Select(Appearance.RoyalAmethyst, blink));
        Assert.Same(Original(blink), Original(Step(119)));
        Assert.Equal(2, transitions);
        var closed = Original(Step(1));
        Assert.NotSame(Original(blink), closed);
        Assert.NotSame(closed, Original(Step(120)));
        Assert.Same(open, Original(Step(360)));
        Step(10000);
        var alert = Step(0, true);
        Assert.False(alert.Clip.Loop);
        Assert.Equal(TimeSpan.FromSeconds(1.6), alert.Clip.Duration);
        Assert.Same(Original(alert), Original(Step(399)));
        Assert.NotSame(Original(alert), Original(Step(1)));
        var last = Original(Step(1199));
        Assert.Same(last, Original(alert with { Progress = 1 }));
        Assert.Equal(0, completions);
        Assert.Same(trot, Original(Step(1)));
        Assert.Equal(1, completions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IncompletePackLogsAndAllowsStaticFallback(bool corrupt)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "manifest.json"), Manifest);
            if (corrupt)
            {
                var folder = directory.CreateSubdirectory("frames/Original/Trot");
                File.WriteAllText(Path.Combine(folder.FullName, "00.png"), "not a PNG");
            }
            var errors = new List<string>();
            Assert.Null(Character<byte[]>.Load(directory.FullName, (_, pixels) => pixels, errors.Add));
            Assert.Contains("00.png", Assert.Single(errors));
            var frame = new AnimationFrame(new(AnimationId.Trot, TimeSpan.FromSeconds(1)), 0, Facing.Right);
            Assert.Equal(Pose.From(frame), Pose.From(frame with { Progress = .25 }));
            Assert.Equal(128 * 128 * 4, Placeholder.Draw(128, Pose.From(frame)).Length);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    [Theory]
    [InlineData(96)]
    [InlineData(128)]
    [InlineData(160)]
    [InlineData(192)]
    public void PreferencesRoundTripAndScaleWithoutChangingOffsets(int dip)
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"OffsetX":-8,"OffsetY":20,"Timing":{"IdleSeconds":3}}""");
            var legacy = Settings.Load(path);
            Assert.Equal(new Settings(-8, 20, new(3), Appearance.Original, 128), legacy);
            var chosen = legacy with { Appearance = Appearance.RoyalAmethyst, SizeDip = dip };
            chosen.Save(path);
            Assert.Equal(chosen, Settings.Load(path));
            var monitor = new Display(-1920, -300, 0, 780, 1.5, dip);
            Assert.Equal(dip * 1.5, monitor.Size);
            Assert.Equal(new Position(-1012, 30), monitor.Target(new(-1000, 0), chosen));
            var edge = monitor.Target(new(-1, 779), chosen);
            Assert.True(edge.X + monitor.Size <= 0 && edge.Y + monitor.Size <= 780);
            File.WriteAllText(path, """{"OffsetX":-8,"OffsetY":20,"Timing":{"IdleSeconds":3},"Appearance":{},"SizeDip":"big"}""");
            Assert.Equal(legacy, Settings.Load(path));
            File.WriteAllText(path, """{"Appearance":"unknown","SizeDip":-99}""");
            Assert.Equal(new Settings(), Settings.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
