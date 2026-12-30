using System.Text.Json;
using System.Text.Json.Serialization;

namespace Elvin.Core;

[JsonConverter(typeof(JsonStringEnumConverter<Appearance>))]
public enum Appearance { Original, RoyalAmethyst }

[JsonConverter(typeof(JsonStringEnumConverter<PlacementMode>))]
public enum PlacementMode { FollowCursor, DesktopCompanion, StayHere }

public sealed record Settings(int OffsetX = 28, int OffsetY = 24, BehaviorTiming? Timing = null,
    Appearance Appearance = Appearance.Original, int SizeDip = 128, int Responsiveness = 50,
    PlacementMode Placement = PlacementMode.FollowCursor, bool RememberLocation = true,
    bool HideFullscreen = true, bool HideObscured = true, SavedLocation? Location = null)
{
    [JsonIgnore]
    public SavedLocation? RestorePoint => RememberLocation && Placement == PlacementMode.StayHere ? Location : null;

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public static Settings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                using var stream = File.Open(path, FileMode.CreateNew, FileAccess.Write);
                JsonSerializer.Serialize(stream, new Settings(Timing: new()));
                return new();
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var json = document.RootElement;
            if (json.ValueKind != JsonValueKind.Object)
                return new();

            int Integer(string key, int fallback) => json.TryGetProperty(key, out var field) &&
                field.ValueKind == JsonValueKind.Number && field.TryGetInt32(out int value) ? value : fallback;

            var defaults = new Settings();
            bool Option(string key) => !json.TryGetProperty(key, out var field) || field.ValueKind != JsonValueKind.False;
            SavedLocation? saved = null;
            if (json.TryGetProperty(nameof(Location), out var location) && location.ValueKind == JsonValueKind.Object)
            {
                try { saved = location.Deserialize<SavedLocation>(); }
                catch (JsonException) { saved = null; }
            }
            int size = Integer(nameof(SizeDip), defaults.SizeDip);
            int response = Integer(nameof(Responsiveness), defaults.Responsiveness);
            bool royal = json.TryGetProperty(nameof(Appearance), out var palette) &&
                palette.ValueKind == JsonValueKind.String && palette.GetString() == nameof(Appearance.RoyalAmethyst);
            BehaviorTiming? timing = null;
            if (json.TryGetProperty(nameof(Timing), out var group) && group.ValueKind == JsonValueKind.Object)
            {
                try
                {
                    timing = group.Deserialize<BehaviorTiming>();
                }
                catch (JsonException)
                {
                    timing = null;
                }
            }
            var mode = json.TryGetProperty(nameof(Placement), out var placement) && placement.ValueKind == JsonValueKind.String
                ? placement.GetString() switch
                {
                    nameof(PlacementMode.DesktopCompanion) => PlacementMode.DesktopCompanion,
                    nameof(PlacementMode.StayHere) => PlacementMode.StayHere,
                    _ => defaults.Placement
                } : defaults.Placement;
            return new(Integer(nameof(OffsetX), defaults.OffsetX), Integer(nameof(OffsetY), defaults.OffsetY),
                timing is { IsValid: true } ? timing : null, royal ? Appearance.RoyalAmethyst : Appearance.Original,
                size is 96 or 128 or 160 or 192 ? size : defaults.SizeDip,
                response is >= 0 and <= 100 ? response : defaults.Responsiveness, mode,
                Option(nameof(RememberLocation)), Option(nameof(HideFullscreen)), Option(nameof(HideObscured)),
                saved is { Valid: true } ? saved : null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            return new();
        }
    }
}
