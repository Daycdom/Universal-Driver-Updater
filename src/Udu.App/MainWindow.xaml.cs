using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;

namespace Udu.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel model)
    {
        InitializeComponent();
        DataContext = model;
        Scale(WindowsTextSize());
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        Loaded += (_, _) => CheckButton.Focus();
    }

    /// <summary>Makes everything larger. Unlike other apps, WPF ones do not follow the Windows setting by themselves.</summary>
    internal void Scale(double factor) => Body.LayoutTransform = new ScaleTransform(factor, factor);

    protected override void OnClosed(EventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        (DataContext as MainViewModel)?.Downloads?.Stop();
        base.OnClosed(e);
    }

    /// <summary>"Text size" in the Windows accessibility settings, from 1 to 2.25.</summary>
    private static double WindowsTextSize()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Accessibility");
        return key?.GetValue("TextScaleFactor") is int percent ? Math.Clamp(percent, 100, 225) / 100.0 : 1;
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) =>
        Dispatcher.BeginInvoke(() => Scale(WindowsTextSize()));

    private void AnnounceStatus(object? sender, DataTransferEventArgs e) =>
        UIElementAutomationPeer.FromElement((UIElement)e.TargetObject)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);

    private void ShowMoreLinks(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: PartView part } button)
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
            foreach (var link in part.MoreLinks)
            {
                // As a TextBlock, because a menu would read an underscore in the text as a shortcut key.
                var item = new MenuItem { Header = new TextBlock { Text = link.Text }, DataContext = link, ToolTip = link.Address };
                AutomationProperties.SetName(item, link.FullText);
                item.Click += OpenLink;
                menu.Items.Add(item);
            }

            menu.IsOpen = true;
        }
    }

    private void OpenLink(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: LinkView link })
        {
            return;
        }

        try
        {
            // The type of the link guarantees an https address, so this can only open the browser.
            Process.Start(new ProcessStartInfo(link.Address) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception problem) when (problem is Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(
                this,
                string.Create(CultureInfo.CurrentCulture, $"Windows could not open your browser. The address is:\n\n{link.Address}"),
                Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
