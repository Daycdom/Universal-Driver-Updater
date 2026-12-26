using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Udu.App.Tests;

[Collection(nameof(WindowThread))]
public class MainWindowTests(WindowThread thread)
{
    [Fact]
    public Task Window_keeps_responding_during_a_slow_scan() => thread.RunAsync(async () =>
    {
        var model = Samples.Model(() =>
        {
            Thread.Sleep(1500);
            return Samples.Scan;
        });
        var window = Show(model);
        var longest = TimeSpan.Zero;
        var last = DateTime.UtcNow;
        var timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) =>
        {
            longest = TimeSpan.FromTicks(Math.Max(longest.Ticks, (DateTime.UtcNow - last).Ticks));
            last = DateTime.UtcNow;
        };
        timer.Start();

        await model.CheckAsync();

        timer.Stop();
        window.Close();
        Assert.True(longest < TimeSpan.FromMilliseconds(700), $"The window did not respond for {longest}.");
    });

    [Fact]
    public Task Everything_can_be_reached_with_the_keyboard() => thread.RunAsync(async () =>
    {
        var model = Samples.Model(installers: new DownloadViewTests.FakeInstallers());
        var window = Show(model);
        await model.CheckAsync();
        await WindowThread.IdleAsync();

        // A part with a download has two more buttons, and the menu with more links has one.
        var links = model.Groups.SelectMany(group => group.Parts).Sum(part => part.Links.Count + (part.Download is null ? 0 : 2) + (part.HasMoreLinks ? 1 : 0));
        var reached = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var names = new List<string>();
        window.CheckButton.Focus();
        for (var i = 0; i < links + 10 && Keyboard.FocusedElement is UIElement element && reached.Add(element); i++)
        {
            names.Add(AutomationProperties.GetName(element));
            element.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
        }

        window.Close();
        Assert.Equal(links, names.Count(name => name.Contains(" for ", StringComparison.Ordinal)));
        Assert.Contains(reached, element => element is CheckBox);
    });

    [Fact]
    public Task Screen_readers_find_all_text_and_a_name_for_each_control() => thread.RunAsync(async () =>
    {
        var model = Samples.Model(installers: new DownloadViewTests.FakeInstallers());
        model.ShowAll = true;
        var window = Show(model);
        await model.CheckAsync();
        await WindowThread.IdleAsync();

        var peers = All(UIElementAutomationPeer.CreatePeerForElement(window)).Where(peer => peer.IsControlElement()).ToList();
        window.Close();

        var texts = peers.Where(peer => peer.GetAutomationControlType() == AutomationControlType.Text).ToList();
        foreach (var part in model.Groups.SelectMany(group => group.Parts))
        {
            Assert.Contains(texts, peer => peer.GetName() == part.Name && peer.GetHeadingLevel() == AutomationHeadingLevel.Level3);
            Assert.Contains(texts, peer => peer.GetName() == part.Text);
        }

        Assert.All(model.Groups, group => Assert.Contains(
            texts, peer => peer.GetName() == group.Heading && peer.GetHeadingLevel() == AutomationHeadingLevel.Level2));
        Assert.Contains(texts, peer => peer.GetName() == model.Status && peer.GetLiveSetting() == AutomationLiveSetting.Polite);
        Assert.All(
            peers.Where(peer => peer.GetAutomationControlType() is AutomationControlType.Button or AutomationControlType.CheckBox
                && !peer.IsOffscreen()),
            peer => Assert.False(string.IsNullOrWhiteSpace(peer.GetName())));
    });

    [Fact]
    public Task More_links_open_in_a_menu() => thread.RunAsync(async () =>
    {
        var model = Samples.Model();
        var window = Show(model);
        await model.CheckAsync();
        await WindowThread.IdleAsync();
        var part = model.Groups.SelectMany(group => group.Parts).First(part => part.MoreLinks.Count > 1);
        var button = Descendants(window.Results).OfType<Button>()
            .Single(button => button.DataContext == part && AutomationProperties.GetName(button) == part.MoreLinksName);

        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        await WindowThread.IdleAsync();

        var menu = Assert.Single(PresentationSource.CurrentSources.OfType<HwndSource>()
            .SelectMany(source => source.RootVisual is null ? [] : Descendants(source.RootVisual)).OfType<ContextMenu>());
        var names = menu.Items.OfType<MenuItem>().Select(AutomationProperties.GetName).ToList();
        menu.IsOpen = false;
        window.Close();
        Assert.Equal(part.MoreLinks.Select(link => link.FullText), names);
    });

    [Theory]
    [InlineData("light", 900, 1)]
    [InlineData("dark", 900, 1)]
    [InlineData("large-text", 900, 2.25)]
    [InlineData("narrow", 400, 1)]
    public Task Nothing_is_cut_off(string name, double width, double scale) => thread.RunAsync(async () =>
    {
        var model = Samples.Model(installers: new DownloadViewTests.FakeInstallers());
        model.ShowAll = true;
        var window = new MainWindow(model) { Width = width, Height = 1000 };
#pragma warning disable WPF0001 // Choosing a theme in code is still marked as experimental.
        window.ThemeMode = name == "dark" ? ThemeMode.Dark : ThemeMode.Light;
#pragma warning restore WPF0001
        window.Scale(scale);
        window.Show();
        await model.CheckAsync();
        var download = model.Groups.SelectMany(group => group.Parts).Select(part => part.Download).OfType<DownloadView>().First();
        await download.RunAsync(install: true);
        await WindowThread.IdleAsync();

        Save(window, name);
        var cut = Descendants(window.Body).OfType<FrameworkElement>()
            .Where(element => element is TextBlock or Button && element.IsVisible)
            .Where(element => element.TransformToAncestor(window.Body)
                .TransformBounds(new Rect(element.RenderSize)).Right > window.Body.ActualWidth + 1)
            .Select(element => element is TextBlock text ? text.Text : element.ToString())
            .ToList();
        window.Close();
        Assert.Empty(cut);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Main_button_is_easy_to_read(bool dark) => thread.RunAsync(async () =>
    {
        var window = new MainWindow(Samples.Model(installers: new DownloadViewTests.FakeInstallers()));
#pragma warning disable WPF0001 // Choosing a theme in code is still marked as experimental.
        window.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;
#pragma warning restore WPF0001
        window.Show();
        await WindowThread.IdleAsync();

        // AccessText hides the underscore that marks the shortcut key. With any other element the user would see it.
        var text = Descendants(window.CheckButton).OfType<AccessText>().SingleOrDefault();
        Assert.NotNull(text);
        var behind = Descendants(window.CheckButton).OfType<Border>().Select(border => border.Background).OfType<SolidColorBrush>()
            .Aggregate(dark ? Color.FromRgb(32, 32, 32) : Color.FromRgb(243, 243, 243), (color, brush) => Over(brush, color));
        var contrast = Contrast(Over((SolidColorBrush)TextElement.GetForeground(text), behind), behind);
        window.Close();

        Assert.True(contrast >= 4.5, $"The contrast is only {contrast:0.0}:1.");
    });

    private static Color Over(SolidColorBrush brush, Color below)
    {
        var share = brush.Color.A / 255.0 * brush.Opacity;
        byte Mix(byte top, byte bottom) => (byte)Math.Round((top * share) + (bottom * (1 - share)));
        return Color.FromRgb(Mix(brush.Color.R, below.R), Mix(brush.Color.G, below.G), Mix(brush.Color.B, below.B));
    }

    // The contrast ratio of the Web Content Accessibility Guidelines, which ask for at least 4.5.
    private static double Contrast(Color one, Color two)
    {
        double[] light = [Light(one), Light(two)];
        return (light.Max() + 0.05) / (light.Min() + 0.05);

        static double Light(Color color) =>
            (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

        static double Linear(byte value)
        {
            var share = value / 255.0;
            return share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
        }
    }

    private static MainWindow Show(MainViewModel model)
    {
        var window = new MainWindow(model);
        window.Show();
        window.Activate();
        return window;
    }

    private static IEnumerable<AutomationPeer> All(AutomationPeer peer) =>
        (peer.GetChildren() ?? []).SelectMany(All).Prepend(peer);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(i => VisualTreeHelper.GetChild(parent, i))
            .SelectMany(child => Descendants(child).Prepend(child));

    // The build keeps these pictures, so that a person can look at them.
    private static void Save(MainWindow window, string name)
    {
        var folder = Environment.GetEnvironmentVariable("UDU_SCREENSHOTS");
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }

        // The size on the screen, which text scaling makes larger than the layout.
        var size = window.Body.TransformToAncestor(window).TransformBounds(new Rect(window.Body.RenderSize)).Size;
        var picture = new DrawingVisual();
        using (var drawing = picture.RenderOpen())
        {
            drawing.DrawRectangle(name == "dark" ? new SolidColorBrush(Color.FromRgb(32, 32, 32)) : Brushes.WhiteSmoke, null, new Rect(size));
            drawing.DrawRectangle(new VisualBrush(window.Body) { Stretch = Stretch.Fill }, null, new Rect(size));
        }

        var bitmap = new RenderTargetBitmap((int)(size.Width * 2), (int)(size.Height * 2), 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(folder);
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
