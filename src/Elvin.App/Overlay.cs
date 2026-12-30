using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Elvin.Core;
using Elvin.Rendering;
using Elvin.Windows;

namespace Elvin.App;

internal sealed class Overlay : Window
{
    private readonly Image image = new() { Stretch = Stretch.Uniform, RenderTransformOrigin = new Point(.5, .5) };
    private readonly ScaleTransform mirror = new(1, 1);
    public Character<BitmapSource>? Character { get; }
    private readonly nint handle;
    private readonly Dictionary<Pose, BitmapSource> frames = new();
    private Pose? lastPose;
    private SpriteKey? previous;
    public long Presentations { get; private set; }
    public int BitmapCount => Character?.BitmapCount ?? frames.Count;
    public void InvalidatePlacement() => last = null;
    private (int Left, int Top, int Size)? last;

    public Overlay(int sizeDip, Action<string> log)
    {
        Character = Character<BitmapSource>.Load(System.IO.Path.Combine(AppContext.BaseDirectory, "assets", "character"), Freeze, log,
            includeAdditions: true, includePerch: true);
        image.RenderTransform = mirror;
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        Title = "ELVIN";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;
        Topmost = true;
        Width = Height = sizeDip;
        Content = image;
        handle = new WindowInteropHelper(this).EnsureHandle();
        Desktop.Configure(handle);
    }

    public bool IsReady => IsVisible && Desktop.HasOverlayStyles(handle) && image.Source != null;

    private static BitmapSource Freeze(int size, byte[] pixels)
    {
        var frame = BitmapSource.Create(size, size, 96, 96, PixelFormats.Pbgra32, null, pixels, size * 4);
        frame.Freeze();
        return frame;
    }

    public bool Present(Position position, int size, AnimationFrame animation, Appearance appearance)
    {
        int left = (int)Math.Round(position.X);
        int top = (int)Math.Round(position.Y);
        bool reposition = !IsVisible || last != (left, top, size);
        bool changed = false;
        if (Character is not null)
        {
            var key = Character.Key(appearance, animation);
            if (previous != key)
            {
                var source = Character.Select(key);
                int direction = animation.Facing == Facing.Left ? -1 : 1;
                changed = image.Source != source || mirror.ScaleX != direction;
                if (image.Source != source) image.Source = source;
                if (mirror.ScaleX != direction) mirror.ScaleX = direction;
                previous = key;
            }
        }
        else
        {
            var old = lastPose;
            ShowFallback(animation);
            changed = old != lastPose;
        }

        if (!reposition)
        {
            if (changed) Presentations++;
            return false;
        }

        if (!IsVisible)
        {
            Desktop.Place(handle, left, top, size);
            Show();
        }

        Desktop.Place(handle, left, top, size);
        last = (left, top, size);
        Presentations++;
        return true;
    }

    private void ShowFallback(AnimationFrame animation)
    {
        var pose = Pose.From(animation);
        if (lastPose == pose)
            return;
        if (!frames.TryGetValue(pose, out var frame))
        {
            frame = Freeze(128, Placeholder.Draw(128, pose));
            frames.Add(pose, frame);
        }
        image.Source = frame;
        lastPose = pose;
    }
}
