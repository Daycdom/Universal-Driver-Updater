using System.ComponentModel;
using System.IO;
using System.Net.Http;
using Udu.Core;

namespace Udu.App.Tests;

public sealed class DownloadViewTests
{
    [Fact]
    public async Task Install_downloads_first_and_then_opens_the_makers_installer()
    {
        var installers = new FakeInstallers();
        var (model, download) = await ViewAsync(installers);
        Assert.Equal($"From downloads.dell.com, {102:N0} MB", download.Source);

        await download.RunAsync(install: true);

        Assert.Equal(["download", "open"], installers.Done);
        Assert.Equal("The installer has closed. Check your PC again to see the result.", download.Status);
        Assert.False(download.IsDownloading);
        Assert.True(model.CheckCommand.CanExecute(null));
    }

    [Fact]
    public async Task Download_only_never_opens_the_installer()
    {
        var installers = new FakeInstallers();
        var (_, download) = await ViewAsync(installers);

        await download.RunAsync(install: false);

        Assert.Equal(["download", "show"], installers.Done);
        Assert.Equal("Downloaded. The file is complete and signed by Dell.", download.Status);
    }

    [Fact]
    public async Task Nothing_is_opened_after_a_failure()
    {
        Dictionary<string, Exception> problems = new()
        {
            ["The file was deleted, because it may not be safe. The file has no valid digital signature."] =
                new UnsafeDownloadException("The file has no valid digital signature."),
            ["The download was blocked, because it led away from Dell's own sites."] = new UnofficialLinkException(),
            ["The download did not finish: No connection."] = new HttpRequestException("No connection."),
            ["The download did not finish: The disk is full."] = new IOException("The disk is full."),
        };
        foreach (var (text, problem) in problems)
        {
            var installers = new FakeInstallers { Problem = problem };
            var (_, download) = await ViewAsync(installers);

            await download.RunAsync(install: true);

            Assert.Equal(["download"], installers.Done);
            Assert.Equal(text, download.Status);
        }
    }

    [Fact]
    public async Task Says_so_when_the_installer_does_not_start()
    {
        var refused = await ViewAsync(new FakeInstallers { IsAllowed = false });
        await refused.Download.RunAsync(install: true);
        Assert.StartsWith("Nothing was installed, because the installer was not allowed to start.", refused.Download.Status, StringComparison.Ordinal);

        var failed = await ViewAsync(new FakeInstallers { OpenProblem = new Win32Exception("Not a program.") });
        await failed.Download.RunAsync(install: true);
        Assert.StartsWith("Windows could not open the file: Not a program.", failed.Download.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Only_one_runs_at_a_time_and_it_can_be_stopped()
    {
        var installers = new FakeInstallers { Wait = true };
        var (model, download) = await ViewAsync(installers);
        var other = model.Groups.SelectMany(group => group.Parts).Select(part => part.Download).OfType<DownloadView>().Last();
        Assert.NotSame(download, other);

        var running = download.RunAsync(install: true);
        Assert.True(download.IsDownloading);
        Assert.False(other.InstallCommand.CanExecute(null));
        Assert.False(model.CheckCommand.CanExecute(null));
        await other.RunAsync(install: true);
        await model.CheckAsync();

        // Showing more parts must not lose the running download.
        model.ShowAll = true;
        Assert.Contains(model.Groups.SelectMany(group => group.Parts), part => part.Download == download);

        await installers.Started.Task.WaitAsync(TimeSpan.FromSeconds(30));
        download.StopCommand.Execute(null);
        await running;
        Assert.Equal("Stopped. The unfinished file was deleted.", download.Status);
        Assert.Equal(["download"], installers.Done);
        Assert.True(other.InstallCommand.CanExecute(null));
    }

    [Fact]
    public async Task Results_for_another_pc_cannot_be_installed_on_this_one()
    {
        var model = Samples.Model();

        await model.CheckAsync();

        Assert.All(model.Groups.SelectMany(group => group.Parts), part => Assert.Null(part.Download));
    }

    private static async Task<(MainViewModel Model, DownloadView Download)> ViewAsync(IInstallers installers)
    {
        var model = Samples.Model(installers: installers);
        await model.CheckAsync();
        return (model, model.Groups.SelectMany(group => group.Parts).Select(part => part.Download).OfType<DownloadView>().First());
    }

    internal sealed class FakeInstallers : IInstallers
    {
        public List<string> Done { get; } = [];

        /// <summary>Set once a download runs, which is a moment after its button was pressed.</summary>
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Exception? Problem { get; init; }

        public Exception? OpenProblem { get; init; }

        public bool IsAllowed { get; init; } = true;

        public bool Wait { get; init; }

        public async Task<CheckedInstaller> DownloadAsync(InstallerFile file, IProgress<double> progress, CancellationToken cancellation)
        {
            Done.Add("download");
            Started.TrySetResult();
            if (Wait)
            {
                await Task.Delay(Timeout.Infinite, cancellation);
            }

            return Problem is null ? new CheckedInstaller(@"C:\driver.exe", new MemoryStream()) : throw Problem;
        }

        public void Show(CheckedInstaller installer) => Done.Add("show");

        public Task<bool> OpenAsync(CheckedInstaller installer)
        {
            Done.Add("open");
            return OpenProblem is null ? Task.FromResult(IsAllowed) : throw OpenProblem;
        }
    }
}
