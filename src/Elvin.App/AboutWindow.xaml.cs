using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Elvin.App;

public partial class AboutWindow : Window
{
    private static readonly string[] Notices = ["LICENSE", "ARTWORK-LICENSE.md", "THIRD-PARTY-NOTICES.txt"];

    public AboutWindow()
    {
        InitializeComponent();
        var info = FileVersionInfo.GetVersionInfo(typeof(AboutWindow).Assembly.Location);
        var parts = (info.ProductVersion ?? "Unknown").Split('+', 2);
        VersionLabel.Text = $"Version {parts[0]}";
        Revision.Text = parts.Length == 2 ? parts[1] : "Unavailable";
        Identity.Text = $"Developer: {info.CompanyName}\nPublisher: {info.CompanyName}\n{info.LegalCopyright}";
    }

    internal bool IsReady => Portrait.Source is BitmapSource { PixelWidth: 256, PixelHeight: 256 } &&
        Identity.Text.Contains("Katerina Chernevskaya", StringComparison.Ordinal) &&
        Array.TrueForAll(Notices, name => File.Exists(Path.Combine(AppContext.BaseDirectory, name)));

    private void CloseWindow(object sender, RoutedEventArgs args) => Close();
    private void OpenProject(object sender, RoutedEventArgs args) =>
        ShowText("GitHub project · Copy link", "https://github.com/Katerina-Chernevskaya/ELVIN", 150);

    private void OpenNotices(object sender, RoutedEventArgs args)
    {
        try
        {
            var texts = Array.ConvertAll(Notices, name => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name)));
            ShowText("Licenses and notices", string.Join("\n\n", texts), 480);
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException)
        {
            MessageBox.Show(this, "Cannot read the installed licenses and notices.", Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ShowText(string title, string text, int height)
    {
        var viewer = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12) };
        var dialog = new Window { Owner = this, Title = title, Width = 560, Height = height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Content = viewer };
        dialog.ShowDialog();
    }
}
