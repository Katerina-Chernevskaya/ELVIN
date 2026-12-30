using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Elvin.Core;
using SkiaSharp;

namespace Elvin.Rendering;

public sealed record SpriteClip(int DurationMs, [property: JsonRequired] bool Loop, int FrameCount, int[] FrameDurationsMs, string PathPattern)
{
    public string? Kind { get; init; }
    public string? FromPose { get; init; }
    public string? ToPose { get; init; }

    public int Index(double progress)
    {
        int end = 0;
        for (int index = 0; index < FrameCount - 1; index++)
        {
            end += FrameDurationsMs[index];
            if (progress < end / (double)DurationMs)
                return index;
        }
        return FrameCount - 1;
    }
}

public sealed record CharacterManifest(string Version, Canvas Canvas, Anchor Anchor, string NativeFacing,
    [property: JsonRequired] bool MirrorForLeft, string[] Palettes, Dictionary<string, SpriteClip> Clips)
{
    public string? BaseVersion { get; init; }
    public string? RequiresAnimationAddon { get; init; }
    private static readonly Dictionary<AnimationId, (string Kind, string From, string To)> Perches = new()
    {
        [AnimationId.PerchRest] = ("Loop", "PerchRest", "PerchRest"),
        [AnimationId.PerchSleep] = ("Loop", "PerchSleep", "PerchSleep"),
        [AnimationId.PerchBlink] = ("Micro", "PerchRest", "PerchRest"),
        [AnimationId.PerchTail] = ("Micro", "PerchRest", "PerchRest"),
        [AnimationId.PerchBreathing] = ("Micro", "PerchSleep", "PerchSleep"),
        [AnimationId.PerchWake] = ("Transition", "PerchSleep", "PerchRest"),
        [AnimationId.PerchFallAsleep] = ("Transition", "PerchRest", "PerchSleep")
    };
    private static readonly Dictionary<AnimationId, int> BaseCounts = new()
    {
        [AnimationId.Trot] = 1, [AnimationId.Blink] = 4, [AnimationId.Rest] = 4,
        [AnimationId.Breathe] = 4, [AnimationId.Alert] = 4
    };
    private static readonly Dictionary<AnimationId, (string Kind, string From, string To)> Additions = new()
    {
        [AnimationId.ReclineBlink] = ("Micro", "Recline", "Recline"),
        [AnimationId.SitAlert] = ("Reaction", "Sit", "Sit"),
        [AnimationId.ReclineToSit] = ("Transition", "Recline", "Sit"),
        [AnimationId.SitToRecline] = ("Transition", "Sit", "Recline"),
        [AnimationId.ReclineToSleep] = ("Transition", "Recline", "Sleep"),
        [AnimationId.SleepToRecline] = ("Reaction", "Sleep", "Recline")
    };

    public static CharacterManifest Parse(string json, bool additive = false, bool perch = false)
    {
        var manifest = JsonSerializer.Deserialize<CharacterManifest>(json, JsonSerializerOptions.Web);
        if (manifest is not { Canvas: { Width: 384, Height: 384 },
            Anchor: { X: 192 }, NativeFacing: "Right",
            Palettes: ["Original", "RoyalAmethyst"], Clips: not null } ||
            manifest.MirrorForLeft == perch || manifest.Anchor.Y != PlacementGeometry.AnchorY(perch ? AnimationFamily.WindowPerch : AnimationFamily.Standard) ||
            (perch ? manifest is not { Version: "5C-preview-v1", BaseVersion: "3.0-preview", RequiresAnimationAddon: "4B.1-preview-v2" } :
             additive ? manifest is not { Version: "4B.1-preview-v2", BaseVersion: "3.0-preview" } : manifest.Version != "3.0-preview"))
            throw new InvalidDataException("Incompatible ELVIN version, canvas, anchor, facing or palettes.");

        var metadata = perch ? Perches : Additions;
        IEnumerable<AnimationId> required = additive || perch ? metadata.Keys : BaseCounts.Keys;
        if (manifest.Clips.Count != required.Count())
            throw new InvalidDataException("Unexpected clip set.");
        foreach (var id in required)
        {
            int count = perch ? (metadata[id].Kind == "Loop" ? 1 : 3) :
                additive ? (metadata[id].From == metadata[id].To ? 3 : 5) : BaseCounts[id];
            bool loop = perch ? id is AnimationId.PerchRest or AnimationId.PerchSleep or AnimationId.PerchBreathing :
                !additive && id != AnimationId.Alert;
            if (!manifest.Clips.TryGetValue(id.ToString(), out var clip) || clip is null ||
                clip.Loop != loop || clip.FrameCount != count ||
                ((additive || perch) && (clip.Kind, clip.FromPose, clip.ToPose) != metadata[id]) ||
                clip.PathPattern != $"frames/{{palette}}/{id}/{{index:02}}.png" ||
                clip.FrameDurationsMs?.Length != clip.FrameCount || clip.FrameDurationsMs.Any(ms => ms <= 0) ||
                clip.FrameDurationsMs.Sum(ms => (long)ms) != clip.DurationMs)
                throw new InvalidDataException($"Invalid {id} pose metadata, frame count, timing, loop or path.");
        }
        return manifest;
    }
}

public sealed record Canvas(int Width, int Height);
public sealed record Anchor(int X, int Y);

public enum PlaybackMode { Procedural, Legacy, Natural }

public readonly record struct AssetVersions(string? Base, string? Additions, string? Perch = null)
{
    public PlaybackMode Mode => Base == null ? PlaybackMode.Procedural :
        Additions == null ? PlaybackMode.Legacy : PlaybackMode.Natural;
}

public sealed class Character<T> where T : class
{
    private readonly Dictionary<(Appearance, AnimationId), T[]> frames = new();
    private readonly Dictionary<AnimationId, SpriteClip> timing = new();
    private readonly Dictionary<AnimationId, Clip> clips = new();
    public IReadOnlyDictionary<AnimationId, Clip> Clips => clips;
    public AssetVersions Versions { get; private set; }

    private Character() { }

    public int BitmapCount => frames.Values.SelectMany(group => group).Distinct(ReferenceEqualityComparer.Instance).Count();
    public SpriteKey Key(Appearance appearance, AnimationFrame frame) =>
        new(appearance, frame.Clip.Id, timing[frame.Clip.Id].Index(frame.Progress), frame.Facing);
    public T Select(SpriteKey key) => frames[(key.Appearance, key.Clip)][key.Index];
    public T Select(Appearance appearance, AnimationFrame frame) => Select(Key(appearance, frame));

    public static Character<T>? Load(string root, Func<int, byte[], T> freeze, Action<string> log, bool includeAdditions = false,
        bool includePerch = false)
    {
        var cache = new Dictionary<string, T>();
        var hashes = new Dictionary<(Appearance, AnimationId), string[]>();
        var character = new Character<T>();
        string path = "";
        string ReadPack(Character<T> pack, bool additive, bool perch = false)
        {
            path = Path.Combine(root, perch ? "manifest-perch.json" : additive ? "manifest-additions.json" : "manifest.json");
            var manifest = CharacterManifest.Parse(File.ReadAllText(path), additive, perch);
            foreach (var (name, spec) in manifest.Clips)
            {
                var id = Enum.Parse<AnimationId>(name);
                pack.timing.Add(id, spec);
                pack.clips.Add(id, new(id, TimeSpan.FromMilliseconds(spec.DurationMs), spec.Loop, spec.FrameDurationsMs));
                foreach (var appearance in Enum.GetValues<Appearance>())
                {
                    var images = new T[spec.FrameCount];
                    var digests = hashes[(appearance, id)] = new string[spec.FrameCount];
                    for (int index = 0; index < images.Length; index++)
                    {
                        path = Path.Combine(root, spec.PathPattern.Replace("{palette}", appearance.ToString())
                            .Replace("{index:02}", index.ToString("D2")));
                        using var stream = File.OpenRead(path);
                        string hash = digests[index] = Convert.ToHexString(SHA256.HashData(stream));
                        if (!includeAdditions || !cache.TryGetValue(hash, out var image))
                            image = cache[hash] = Decode(stream, manifest.Canvas, freeze, perch);
                        images[index] = image;
                    }
                    pack.frames.Add((appearance, id), images);
                }
            }
            if (perch)
            {
                var inventory = pack.frames.Keys.SelectMany(key => hashes[key].Select((digest, index) =>
                    $"frames/{key.Item1}/{key.Item2}/{index:D2}.png:{digest}")).Order(StringComparer.Ordinal);
                var bytes = System.Text.Encoding.UTF8.GetBytes(string.Join('\n', inventory));
                if (Convert.ToHexString(SHA256.HashData(bytes)) != "B4ED66DEBAA1182F22786A9D41FABD9B2629852B55634CAAD08B0DE37027DB9E")
                    throw new InvalidDataException("Perch PNG inventory differs from the approved 5C-preview-v1 package.");
            }
            if (additive)
                foreach (var ((appearance, id), _) in pack.frames)
                {
                    var spec = pack.timing[id];
                    var digests = hashes[(appearance, id)];
                    if (digests[0] != BasePose(appearance, spec.FromPose) || digests[^1] != BasePose(appearance, spec.ToPose))
                        throw new InvalidDataException($"Wrong {appearance} {id} endpoint.");
                }
            return manifest.Version;
        }

        string BasePose(Appearance appearance, string? pose) => hashes[(appearance, pose switch
        {
            "PerchRest" => AnimationId.PerchRest, "PerchSleep" => AnimationId.PerchSleep,
            "Sit" => AnimationId.Rest, "Sleep" => AnimationId.Breathe, _ => AnimationId.Trot
        })][0];

        bool baseLoaded = false;
        try
        {
            character.Versions = new(ReadPack(character, false), null);
            baseLoaded = true;
            void AddPack(bool perch)
            {
                var extra = new Character<T>();
                string version = ReadPack(extra, true, perch);
                foreach (var appearance in Enum.GetValues<Appearance>())
                {
                    if (perch)
                        CheckReverse(AnimationId.PerchFallAsleep, AnimationId.PerchWake);
                    else
                    {
                        CheckReverse(AnimationId.ReclineToSit, AnimationId.SitToRecline);
                        CheckReverse(AnimationId.ReclineToSleep, AnimationId.SleepToRecline);
                    }
                    void CheckReverse(AnimationId forward, AnimationId reverse)
                    {
                        if (!hashes[(appearance, forward)].SequenceEqual(hashes[(appearance, reverse)].Reverse()))
                            throw new InvalidDataException($"Mismatched {appearance} reverse frames for {forward}.");
                    }
                }
                foreach (var pair in extra.frames) character.frames.Add(pair.Key, pair.Value);
                foreach (var pair in extra.clips) character.clips.Add(pair.Key, pair.Value);
                foreach (var pair in extra.timing) character.timing.Add(pair.Key, pair.Value);
                character.Versions = perch ? character.Versions with { Perch = version } : character.Versions with { Additions = version };
            }
            if (includeAdditions) AddPack(false);
            if (includeAdditions && includePerch) AddPack(true);
            return character;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or ArgumentException)
        {
            string fallback = character.Versions.Additions != null ? "standard Phase 5B playback" : baseLoaded ? "v3 playback" : "procedural fallback";
            log($"Cannot load {path}: {error.Message} Using {fallback}.");
            return baseLoaded ? character : null;
        }
    }

    private static T Decode(Stream stream, Canvas canvas, Func<int, byte[], T> freeze, bool perch)
    {
        const int pngColorTypeOffset = 25, rgba = 6;
        stream.Position = pngColorTypeOffset;
        if (stream.ReadByte() != rgba)
            throw new InvalidDataException("Expected RGBA PNG color type.");
        stream.Position = 0;
        using var codec = SKCodec.Create(stream);
        if (codec is null || codec.EncodedFormat != SKEncodedImageFormat.Png ||
            codec.Info.Width != canvas.Width || codec.Info.Height != canvas.Height || codec.Info.AlphaType == SKAlphaType.Opaque)
            throw new InvalidDataException("Expected a transparent 384x384 PNG.");
        using var bitmap = new SKBitmap(canvas.Width, canvas.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException("Incomplete or corrupt PNG.");
        byte[] pixels = bitmap.Bytes;
        bool transparent = false, visible = false;
        var bounds = PlacementGeometry.PerchSprite;
        for (int offset = 3; offset < pixels.Length && (perch || !(transparent && visible)); offset += 4)
        {
            if (perch && pixels[offset] != 0)
            {
                int column = offset / 4 % canvas.Width, row = offset / 4 / canvas.Width;
                if (column < bounds.Left || column >= bounds.Right || row < bounds.Top || row >= bounds.Bottom)
                    throw new InvalidDataException("Perch frame outside approved envelope.");
            }
            transparent |= pixels[offset] == 0;
            visible |= pixels[offset] != 0;
        }
        if (!transparent || !visible)
            throw new InvalidDataException("Missing visible or transparent pixels.");
        return freeze(bitmap.Width, pixels);
    }
}
