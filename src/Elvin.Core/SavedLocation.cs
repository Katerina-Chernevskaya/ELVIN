using System.Text.Json.Serialization;

namespace Elvin.Core;

public sealed record SavedLocation(int Version, string? Device, [property: JsonRequired] double X, [property: JsonRequired] double Y)
{
    [JsonIgnore]
    public bool Valid => Version == 1 && X is >= 0 and <= 1 && Y is >= 0 and <= 1 && Device is not { Length: > 128 };

    public static SavedLocation Capture(Placement placement)
    {
        var work = placement.Monitor.WorkArea;
        return new(1, placement.Monitor.Device, Math.Clamp((placement.Anchor.X - work.Left) / work.Width, 0, 1),
            Math.Clamp((placement.Anchor.Y - work.Top) / work.Height, 0, 1));
    }

    public Placement? Restore(PlacementGeometry geometry, IReadOnlyList<MonitorArea> monitors, int dip)
    {
        if (!Valid)
            return null;
        foreach (var area in monitors.Where(area => area.IsValid).OrderByDescending(area => Device != null && area.Device == Device))
        {
            var work = area.WorkArea;
            var anchor = new Position(work.Left + X * work.Width, work.Top + Y * work.Height);
            if (geometry.Desktop([area], dip, anchor, true) is { } result)
                return result;
        }
        return null;
    }
}
