using Elvin.Core;
using SkiaSharp;

namespace Elvin.Rendering;

public readonly record struct Pose(AnimationId Id, int Phase, Facing Facing)
{
    public static Pose From(AnimationFrame frame)
    {
        double wave = Math.Sin(frame.Progress * Math.Tau);
        int phase = frame.Clip.Id switch
        {
            AnimationId.Blink => frame.Progress < .06 ? 1 : 0,
            AnimationId.Breathe => (int)Math.Round(2 * wave),
            AnimationId.Alert => (int)Math.Round(3 * Math.Sin(Math.PI * frame.Progress)),
            _ => 0
        };
        return new(frame.Clip.Id, phase, frame.Facing);
    }
}

public static class Placeholder
{
    public static byte[] Draw(int size, Pose pose = default)
    {
        using var bitmap = new SKBitmap(size, size, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(size / 48f);
        if (pose.Facing == Facing.Left)
        {
            canvas.Translate(48, 0);
            canvas.Scale(-1, 1);
        }
        switch (pose.Id)
        {
            case AnimationId.Trot:
                canvas.Translate(0, pose.Phase);
                break;
            case AnimationId.Rest:
                canvas.Translate(0, 9);
                canvas.Scale(1, .8f);
                break;
            case AnimationId.Breathe:
                canvas.Translate(0, 17 - pose.Phase);
                canvas.Scale(1, .61f + pose.Phase / 44f);
                break;
            case AnimationId.Alert:
                canvas.Translate(0, -pose.Phase);
                break;
        }
        using var paint = new SKPaint { IsAntialias = true, Color = new SKColor(242, 130, 45) };
        using var ears = new SKPath();
        ears.MoveTo(5, 26);
        ears.LineTo(4, 4);
        ears.LineTo(24, 17);
        ears.LineTo(44, 4);
        ears.LineTo(43, 26);
        ears.Close();
        canvas.DrawPath(ears, paint);
        canvas.DrawOval(24, 27, 21, 17, paint);
        paint.Color = new SKColor(61, 34, 23);
        bool closed = pose.Id == AnimationId.Breathe || (pose.Id == AnimationId.Blink && pose.Phase == 1);
        float height = closed ? 1 : pose.Id switch
        {
            AnimationId.Rest => 1.6f,
            AnimationId.Alert => 4.5f,
            _ => 2.5f
        };
        float width = closed || pose.Id == AnimationId.Alert ? 4 : 2.5f;
        canvas.DrawOval(17, 25, width, height, paint);
        canvas.DrawOval(35, 25, width, height, paint);
        canvas.DrawOval(26, 32, 3, 2, paint);
        if (pose.Id == AnimationId.Rest)
        {
            paint.Color = new SKColor(255, 202, 142);
            canvas.DrawOval(14, 42, 7, 4, paint);
            canvas.DrawOval(34, 42, 7, 4, paint);
        }
        return bitmap.Bytes;
    }
}
