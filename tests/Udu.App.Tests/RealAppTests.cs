using System.Diagnostics;
using System.IO;
using System.Windows.Automation;
using Udu.Core;

namespace Udu.App.Tests;

/// <summary>Starts the real program and uses it the way a screen reader does.</summary>
[Collection(nameof(WindowThread))]
public sealed class RealAppTests
{
    [Fact]
    public async Task A_saved_scan_is_checked_with_one_button()
    {
        var file = Path.Combine(Path.GetTempPath(), $"udu-{Guid.NewGuid():N}.json");
        var pc = new ComputerInfo { BoardMaker = "ASRock", BoardModel = "Z690 Extreme", WindowsVersion = "10.0.26100.0", Architecture = "X64" };
        await File.WriteAllTextAsync(file, ScanFile.Write(Samples.Scan with { Computer = pc }));
        try
        {
            await CheckAsync(["--from", file], async window =>
            {
                await WaitAsync(() => Find(window, "Open www.asrock.com for Realtek PCIe GbE Family Controller"));
                await WaitAsync(() => Find(window, "No driver installed (1)"));
            });
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public Task This_pc_is_checked_with_one_button() => CheckAsync([], window =>
        WaitAsync(() => window.FindFirst(TreeScope.Descendants, Id("ShowAll"))));

    private static async Task CheckAsync(string[] arguments, Func<AutomationElement, Task> verify)
    {
        using var app = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "Udu.App.exe"), arguments))!;
        try
        {
            var window = await WaitAsync(() => AutomationElement.RootElement.FindFirst(
                TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, app.Id)));
            var button = await WaitAsync(() => window.FindFirst(TreeScope.Descendants, Id("Check")));
            ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            await WaitAsync(() => window.FindFirst(TreeScope.Descendants, Id("Status")) is { } status
                && status.Current.Name.Contains("checked", StringComparison.Ordinal) ? status : null);

            await verify(window);
            Assert.False(app.HasExited);
        }
        finally
        {
            if (!app.HasExited)
            {
                app.Kill();
            }
        }
    }

    private static PropertyCondition Id(string id) => new(AutomationElement.AutomationIdProperty, id);

    private static AutomationElement? Find(AutomationElement window, string name) =>
        window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name));

    private static async Task<AutomationElement> WaitAsync(Func<AutomationElement?> find)
    {
        var limit = Stopwatch.StartNew();
        while (limit.Elapsed < TimeSpan.FromMinutes(2))
        {
            if (find() is { } found)
            {
                return found;
            }

            await Task.Delay(200);
        }

        throw new TimeoutException("The app did not show what was expected.");
    }
}
