using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Elvin.Core;
using Elvin.Rendering;

namespace Elvin.App;

internal sealed record Choice<T>(string Label, T Value)
{
    public override string ToString() => Label;
}

public partial class SettingsWindow : Window
{
    internal static readonly Choice<PlacementMode>[] Modes =
        [new("Follow Cursor", PlacementMode.FollowCursor), new("Desktop Companion", PlacementMode.DesktopCompanion),
         new("Stay Here", PlacementMode.StayHere)];
    internal static readonly Choice<Appearance>[] Colors =
        [new("Original", Appearance.Original), new("Royal Amethyst", Appearance.RoyalAmethyst)];
    internal static readonly Choice<int>[] Sizes =
        [new("Small (96 DIP)", 96), new("Medium (128 DIP)", 128), new("Large (160 DIP)", 160), new("Extra Large (192 DIP)", 192)];

    private readonly Func<Settings, string?> save;
    private readonly Character<BitmapSource>? character;
    private bool loading = true;
    private readonly StartupRegistration startup;
    private bool startupEdited;
    internal event Action? StartupChanged;
    private SavedLocation? location;

    internal SettingsWindow(Settings current, Character<BitmapSource>? character, Func<Settings, string?> save, StartupRegistration startup)
    {
        this.startup = startup;
        this.save = save;
        this.character = character;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height;
        Palette.ItemsSource = Colors;
        SpriteSize.ItemsSource = Sizes;
        Mode.ItemsSource = Modes;
        Populate(current);
        ReadStartup();
    }

    private void ReadStartup()
    {
        var status = startup.Status();
        StartWindows.IsEnabled = status != StartupStatus.Unavailable;
        StartWindows.IsChecked = status == StartupStatus.OutdatedOrInvalid ? null : status == StartupStatus.Registered;
        StartupHint.Text = status switch
        {
            StartupStatus.OutdatedOrInvalid => "Outdated or invalid entry. Uncheck to remove or check to repair, then Apply.",
            StartupStatus.Unavailable => "Cannot read Windows startup registration.",
            _ => "Uses this executable’s current location for your account. Disable before moving it."
        };
        startupEdited = false;
    }

    private void StartupEdited(object sender, RoutedEventArgs args) => startupEdited = true;
    internal void SetLocation(SavedLocation? value)
    {
        location = value;
        ClearLocation.IsEnabled = value != null;
        ClearLocation.Content = value == null ? "No saved position" : "Reset Saved Position";
    }
    private void Forget(object sender, RoutedEventArgs args) => SetLocation(null);

    internal void SetAppearance(Appearance value) => Palette.SelectedItem = Array.Find(Colors, choice => choice.Value == value);
    internal void SetSize(int value) => SpriteSize.SelectedItem = Array.Find(Sizes, choice => choice.Value == value);
    internal void SetMode(PlacementMode value) => Mode.SelectedItem = Array.Find(Modes, choice => choice.Value == value);

    private void Populate(Settings current)
    {
        loading = true;
        SetAppearance(current.Appearance);
        SetSize(current.SizeDip);
        SetMode(current.Placement);
        SetLocation(current.Location);
        Remember.IsChecked = current.RememberLocation;
        Fullscreen.IsChecked = current.HideFullscreen;
        Obscured.IsChecked = current.HideObscured;
        HorizontalOffset.Text = current.OffsetX.ToString();
        VerticalOffset.Text = current.OffsetY.ToString();
        Response.Value = current.Responsiveness;
        var timing = current.Timing ?? new();
        Idle.Text = timing.IdleSeconds.ToString();
        Sitting.Text = timing.SittingSeconds.ToString();
        Sleeping.Text = timing.SleepingSeconds.ToString();
        Curious.Text = timing.CuriousSeconds.ToString();
        loading = false;
        RefreshDraft();
    }

    private void Edited(object sender, RoutedEventArgs args)
    {
        if (!loading)
            RefreshDraft();
    }

    private void RefreshDraft()
    {
        Delay.Text = $"{Follower.SmoothingMilliseconds((int)Response.Value)} ms";
        if (character != null && Palette.SelectedItem is Choice<Appearance> choice)
            Preview.Source = character.Select(choice.Value, new(character.Clips[AnimationId.Trot], 0, Facing.Right));
        string? error = ReadDraft(out _);
        ApplyButton.IsEnabled = OkButton.IsEnabled = error == null;
        ShowMessage(error);
    }

    private static bool Seconds(TextBox field, out double seconds) =>
        (double.TryParse(field.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out seconds) ||
         double.TryParse(field.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)) && double.IsFinite(seconds);

    internal string? ReadDraft(out Settings draft)
    {
        draft = new();
        if (Mode.SelectedItem is not Choice<PlacementMode> mode)
            return "Choose a placement mode.";
        if (Palette.SelectedItem is not Choice<Appearance> color || SpriteSize.SelectedItem is not Choice<int> size)
            return "Choose an appearance and character size.";
        if (!int.TryParse(HorizontalOffset.Text, out int horizontal))
            return "Enter a whole number for the horizontal offset, such as -28 or 28.";
        if (!int.TryParse(VerticalOffset.Text, out int vertical))
            return "Enter a whole number for the vertical offset, such as -24 or 24.";
        if (!Seconds(Idle, out double idle)) return "Enter a number of seconds for Idle.";
        if (!Seconds(Sitting, out double sitting)) return "Enter a number of seconds for Sitting.";
        if (!Seconds(Sleeping, out double sleeping)) return "Enter a number of seconds for Sleeping.";
        if (!Seconds(Curious, out double curious)) return "Enter a number of seconds for Curious.";
        var timing = new BehaviorTiming(idle, sitting, sleeping, curious);
        draft = new(horizontal, vertical, timing, color.Value, size.Value, (int)Response.Value, mode.Value,
            Remember.IsChecked == true, Fullscreen.IsChecked == true, Obscured.IsChecked == true, location);
        return timing.ValidationError;
    }

    private void ShowMessage(string? message, bool success = false)
    {
        Feedback.Text = message;
        Feedback.Foreground = success ? (Brush)FindResource("Accent") : Brushes.Firebrick;
        Feedback.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private bool Commit()
    {
        string? error = ReadDraft(out var draft) ?? save(draft);
        if (error == null && startupEdited)
        {
            if (!startup.Set(StartWindows.IsChecked == true))
                error = "Other settings saved. Windows startup could not be changed. Check permissions and the executable location.";
            ReadStartup();
            StartupChanged?.Invoke();
        }
        ShowMessage(error ?? "Settings saved.", error == null);
        return error == null;
    }

    private void Apply(object sender, RoutedEventArgs args) => Commit();
    private void Accept(object sender, RoutedEventArgs args)
    {
        if (Commit())
            Close();
    }

    private void Cancel(object sender, RoutedEventArgs args) => Close();
    private void Reset(object sender, RoutedEventArgs args)
    {
        Populate(new());
        StartWindows.IsChecked = false;
        startupEdited = StartWindows.IsEnabled;
    }
}
