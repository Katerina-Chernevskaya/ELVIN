namespace Elvin.Core;

public readonly record struct Position(double X, double Y);

public readonly record struct Display(int Left, int Top, int Right, int Bottom, double Scale, int SizeDip = 48)
{
    public int Size => (int)Math.Round(SizeDip * Scale);

    public Position Target(Position cursor, Settings settings) => new(
        Place(cursor.X, settings.OffsetX, Left, Right),
        Place(cursor.Y, settings.OffsetY, Top, Bottom));

    private double Place(double cursor, int offset, int start, int end)
    {
        double origin = cursor + offset * Scale;
        if (origin < start || origin + Size > end)
            origin = cursor - offset * Scale - Size;

        return Math.Clamp(origin, start, Math.Max(start, end - Size));
    }
}

public sealed class Follower
{
    private Display? previous;
    private Position current;

    public static int SmoothingMilliseconds(int responsiveness) => 125 - Math.Clamp(responsiveness, 0, 100);

    public Position Step(Display display, Position target, double seconds, int responsiveness = 50)
    {
        if (previous != display)
        {
            previous = display;
            return current = target;
        }

        double decay = Math.Exp(-Math.Max(0, seconds) / (SmoothingMilliseconds(responsiveness) / 1000d));
        double remainingX = (current.X - target.X) * decay;
        double remainingY = (current.Y - target.Y) * decay;
        return current = remainingX * remainingX + remainingY * remainingY < 0.25
            ? target
            : new Position(target.X + remainingX, target.Y + remainingY);
    }
}
